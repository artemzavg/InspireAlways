using InspireAlways.Account.Application;
using InspireAlways.Account.Domain;
using Npgsql;
using System.Security.Cryptography;

namespace InspireAlways.Account.Infrastructure.Persistence;

public sealed class PostgresAccountRepository(NpgsqlDataSource dataSource) : IAccountRepository
{
    private const int MaximumVerificationAttempts = 5;
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromMinutes(1);

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS accounts (
                id uuid PRIMARY KEY,
                email text NOT NULL,
                email_normalized text NOT NULL UNIQUE,
                handle text NOT NULL,
                handle_normalized text NOT NULL UNIQUE,
                display_name varchar(80) NOT NULL,
                locale varchar(16) NOT NULL,
                time_zone varchar(64) NOT NULL,
                status smallint NOT NULL,
                email_verified boolean NOT NULL DEFAULT false,
                created_at timestamptz NOT NULL,
                updated_at timestamptz NOT NULL
            );

            CREATE TABLE IF NOT EXISTS email_verification_codes (
                id uuid PRIMARY KEY,
                account_id uuid NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
                code_hash bytea NOT NULL,
                expires_at timestamptz NOT NULL,
                attempt_count integer NOT NULL DEFAULT 0,
                consumed_at timestamptz NULL,
                created_at timestamptz NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_email_verification_codes_account_created
                ON email_verification_codes (account_id, created_at DESC);
            """;

        await using var command = dataSource.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<bool> EmailOrHandleExistsAsync(
        string normalizedEmail,
        string normalizedHandle,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM accounts
                WHERE email_normalized = @email OR handle_normalized = @handle
            );
            """;

        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("email", normalizedEmail);
        command.Parameters.AddWithValue("handle", normalizedHandle);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken) ?? false);
    }

    public async Task CreateAsync(
        AccountProfile account,
        byte[] verificationCodeHash,
        DateTimeOffset verificationExpiresAt,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            const string insertAccount = """
                INSERT INTO accounts (
                    id, email, email_normalized, handle, handle_normalized, display_name,
                    locale, time_zone, status, email_verified, created_at, updated_at)
                VALUES (
                    @id, @email, @email, @handle, @handle, @display_name,
                    @locale, @time_zone, @status, @email_verified, @created_at, @updated_at);
                """;

            await using (var command = new NpgsqlCommand(insertAccount, connection, transaction))
            {
                AddAccountParameters(command, account);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            const string insertVerification = """
                INSERT INTO email_verification_codes (
                    id, account_id, code_hash, expires_at, attempt_count, consumed_at, created_at)
                VALUES (@id, @account_id, @code_hash, @expires_at, 0, NULL, @created_at);
                """;

            await using (var command = new NpgsqlCommand(insertVerification, connection, transaction))
            {
                command.Parameters.AddWithValue("id", Guid.NewGuid());
                command.Parameters.AddWithValue("account_id", account.Id);
                command.Parameters.AddWithValue("code_hash", verificationCodeHash);
                command.Parameters.AddWithValue("expires_at", verificationExpiresAt.UtcDateTime);
                command.Parameters.AddWithValue("created_at", account.CreatedAt.UtcDateTime);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new AccountUniquenessException("Account email or handle must be unique.");
        }
    }

    public Task<AccountProfile?> FindByIdAsync(Guid accountId, CancellationToken cancellationToken) =>
        FindOneAsync("id = @value", accountId, cancellationToken);

    public Task<AccountProfile?> FindByEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken) =>
        FindOneAsync("email_normalized = @value", normalizedEmail, cancellationToken);

    public async Task<VerificationCodeCheck> CheckVerificationCodeAsync(
        Guid accountId,
        byte[] codeHash,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                a.id, a.email, a.handle, a.display_name, a.locale, a.time_zone,
                a.status, a.email_verified, a.created_at, a.updated_at,
                verification.id, verification.code_hash, verification.expires_at,
                verification.attempt_count
            FROM accounts AS a
            LEFT JOIN LATERAL (
                SELECT id, code_hash, expires_at, attempt_count
                FROM email_verification_codes
                WHERE account_id = a.id AND consumed_at IS NULL
                ORDER BY created_at DESC
                LIMIT 1
            ) AS verification ON true
            WHERE a.id = @account_id
            FOR UPDATE OF a;
            """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("account_id", accountId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            await reader.CloseAsync();
            await transaction.CommitAsync(cancellationToken);
            return new VerificationCodeCheck(VerificationCodeStatus.AccountNotFound);
        }

        var account = ReadAccount(reader);
        if (account.EmailVerified)
        {
            await reader.CloseAsync();
            await transaction.CommitAsync(cancellationToken);
            return new VerificationCodeCheck(VerificationCodeStatus.AlreadyVerified, account);
        }

        if (reader.IsDBNull(10))
        {
            await reader.CloseAsync();
            await transaction.CommitAsync(cancellationToken);
            return new VerificationCodeCheck(VerificationCodeStatus.Invalid);
        }

        var verificationId = reader.GetGuid(10);
        var persistedHash = reader.GetFieldValue<byte[]>(11);
        var expiresAt = AsUtcOffset(reader.GetDateTime(12));
        var attemptCount = reader.GetInt32(13);
        await reader.CloseAsync();

        if (attemptCount >= MaximumVerificationAttempts)
        {
            await transaction.CommitAsync(cancellationToken);
            return new VerificationCodeCheck(VerificationCodeStatus.TooManyAttempts);
        }

        if (expiresAt <= now)
        {
            await transaction.CommitAsync(cancellationToken);
            return new VerificationCodeCheck(VerificationCodeStatus.Expired);
        }

        if (!CryptographicOperations.FixedTimeEquals(persistedHash, codeHash))
        {
            const string increment = """
                UPDATE email_verification_codes
                SET attempt_count = attempt_count + 1
                WHERE id = @id;
                """;
            await using var incrementCommand = new NpgsqlCommand(increment, connection, transaction);
            incrementCommand.Parameters.AddWithValue("id", verificationId);
            await incrementCommand.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new VerificationCodeCheck(VerificationCodeStatus.Invalid);
        }

        await transaction.CommitAsync(cancellationToken);
        return new VerificationCodeCheck(VerificationCodeStatus.Valid, account, verificationId);
    }

    public async Task<AccountProfile> MarkEmailVerifiedAsync(
        Guid accountId,
        Guid verificationId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE email_verification_codes
            SET consumed_at = @now
            WHERE id = @verification_id AND account_id = @account_id AND consumed_at IS NULL;

            UPDATE accounts
            SET email_verified = true, updated_at = @now
            WHERE id = @account_id;
            """;

        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("verification_id", verificationId);
        command.Parameters.AddWithValue("account_id", accountId);
        command.Parameters.AddWithValue("now", now.UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return await FindByIdAsync(accountId, cancellationToken) ?? throw new AccountNotFoundException();
    }

    public async Task<ReplaceVerificationResult> ReplaceVerificationCodeAsync(
        Guid accountId,
        byte[] codeHash,
        DateTimeOffset expiresAt,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string selectSql = """
            SELECT
                a.id, a.email, a.handle, a.display_name, a.locale, a.time_zone,
                a.status, a.email_verified, a.created_at, a.updated_at,
                latest.created_at
            FROM accounts AS a
            LEFT JOIN LATERAL (
                SELECT created_at
                FROM email_verification_codes
                WHERE account_id = a.id
                ORDER BY created_at DESC
                LIMIT 1
            ) AS latest ON true
            WHERE a.id = @account_id
            FOR UPDATE OF a;
            """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var select = new NpgsqlCommand(selectSql, connection, transaction);
        select.Parameters.AddWithValue("account_id", accountId);
        await using var reader = await select.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            await reader.CloseAsync();
            await transaction.CommitAsync(cancellationToken);
            return new ReplaceVerificationResult(ReplaceVerificationStatus.AccountNotFound);
        }

        var account = ReadAccount(reader);
        var latestCreatedAt = reader.IsDBNull(10)
            ? (DateTimeOffset?)null
            : AsUtcOffset(reader.GetDateTime(10));
        await reader.CloseAsync();

        if (account.EmailVerified)
        {
            await transaction.CommitAsync(cancellationToken);
            return new ReplaceVerificationResult(ReplaceVerificationStatus.AlreadyVerified, account);
        }

        if (latestCreatedAt is not null && latestCreatedAt > now.Subtract(ResendCooldown))
        {
            await transaction.CommitAsync(cancellationToken);
            return new ReplaceVerificationResult(ReplaceVerificationStatus.TooSoon, account);
        }

        const string replaceSql = """
            UPDATE email_verification_codes
            SET consumed_at = @now
            WHERE account_id = @account_id AND consumed_at IS NULL;

            INSERT INTO email_verification_codes (
                id, account_id, code_hash, expires_at, attempt_count, consumed_at, created_at)
            VALUES (@id, @account_id, @code_hash, @expires_at, 0, NULL, @now);
            """;
        await using var replace = new NpgsqlCommand(replaceSql, connection, transaction);
        replace.Parameters.AddWithValue("id", Guid.NewGuid());
        replace.Parameters.AddWithValue("account_id", accountId);
        replace.Parameters.AddWithValue("code_hash", codeHash);
        replace.Parameters.AddWithValue("expires_at", expiresAt.UtcDateTime);
        replace.Parameters.AddWithValue("now", now.UtcDateTime);
        await replace.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ReplaceVerificationResult(ReplaceVerificationStatus.Replaced, account);
    }

    private async Task<AccountProfile?> FindOneAsync(
        string predicate,
        object value,
        CancellationToken cancellationToken)
    {
        var sql = $$"""
            SELECT
                id, email, handle, display_name, locale, time_zone,
                status, email_verified, created_at, updated_at
            FROM accounts
            WHERE {{predicate}}
            LIMIT 1;
            """;

        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("value", value);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadAccount(reader) : null;
    }

    private static AccountProfile ReadAccount(NpgsqlDataReader reader) => new(
        reader.GetGuid(0),
        reader.GetString(1),
        reader.GetString(2),
        reader.GetString(3),
        reader.GetString(4),
        reader.GetString(5),
        (AccountStatus)reader.GetInt16(6),
        reader.GetBoolean(7),
        AsUtcOffset(reader.GetDateTime(8)),
        AsUtcOffset(reader.GetDateTime(9)));

    private static DateTimeOffset AsUtcOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static void AddAccountParameters(NpgsqlCommand command, AccountProfile account)
    {
        command.Parameters.AddWithValue("id", account.Id);
        command.Parameters.AddWithValue("email", account.Email);
        command.Parameters.AddWithValue("handle", account.Handle);
        command.Parameters.AddWithValue("display_name", account.DisplayName);
        command.Parameters.AddWithValue("locale", account.Locale);
        command.Parameters.AddWithValue("time_zone", account.TimeZone);
        command.Parameters.AddWithValue("status", (short)account.Status);
        command.Parameters.AddWithValue("email_verified", account.EmailVerified);
        command.Parameters.AddWithValue("created_at", account.CreatedAt.UtcDateTime);
        command.Parameters.AddWithValue("updated_at", account.UpdatedAt.UtcDateTime);
    }
}
