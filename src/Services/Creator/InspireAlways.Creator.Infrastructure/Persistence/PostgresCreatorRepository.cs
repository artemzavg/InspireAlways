using InspireAlways.Creator.Application;
using InspireAlways.Creator.Domain;
using Npgsql;

namespace InspireAlways.Creator.Infrastructure.Persistence;

public sealed class PostgresCreatorRepository(NpgsqlDataSource dataSource) : ICreatorRepository
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS creator_profiles (
                account_id uuid PRIMARY KEY,
                status smallint NOT NULL,
                total_subscribers bigint NOT NULL DEFAULT 0,
                active_subscribers bigint NOT NULL DEFAULT 0,
                published_posts bigint NOT NULL DEFAULT 0,
                created_at timestamptz NOT NULL,
                activated_at timestamptz NULL,
                updated_at timestamptz NOT NULL,
                CONSTRAINT ck_creator_profiles_counters_nonnegative CHECK (
                    total_subscribers >= 0 AND active_subscribers >= 0 AND published_posts >= 0)
            );

            CREATE TABLE IF NOT EXISTS subscription_tiers (
                id uuid PRIMARY KEY,
                creator_id uuid NOT NULL REFERENCES creator_profiles(account_id) ON DELETE CASCADE,
                name varchar(80) NOT NULL,
                description varchar(500) NULL,
                monthly_price_minor bigint NOT NULL,
                currency char(3) NOT NULL,
                subscriber_count bigint NOT NULL DEFAULT 0,
                status smallint NOT NULL,
                created_at timestamptz NOT NULL,
                updated_at timestamptz NOT NULL,
                CONSTRAINT ck_subscription_tiers_price_nonnegative CHECK (monthly_price_minor >= 0),
                CONSTRAINT ck_subscription_tiers_subscribers_nonnegative CHECK (subscriber_count >= 0)
            );

            ALTER TABLE subscription_tiers
                DROP CONSTRAINT IF EXISTS ck_subscription_tiers_price_positive;

            DO $$
            BEGIN
                IF NOT EXISTS (
                    SELECT 1 FROM pg_constraint
                    WHERE conname = 'ck_subscription_tiers_price_nonnegative'
                        AND conrelid = 'subscription_tiers'::regclass)
                THEN
                    ALTER TABLE subscription_tiers
                        ADD CONSTRAINT ck_subscription_tiers_price_nonnegative
                        CHECK (monthly_price_minor >= 0);
                END IF;
            END $$;

            CREATE TABLE IF NOT EXISTS processed_membership_activations (
                membership_id uuid PRIMARY KEY,
                creator_id uuid NOT NULL REFERENCES creator_profiles(account_id) ON DELETE CASCADE,
                tier_id uuid NOT NULL REFERENCES subscription_tiers(id) ON DELETE CASCADE,
                processed_at timestamptz NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_subscription_tiers_creator_status
                ON subscription_tiers (creator_id, status, created_at);
            """;

        try
        {
            await using var command = dataSource.CreateCommand(sql);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (NpgsqlException exception)
        {
            throw new CreatorPersistenceException("Could not initialize the Creator database.", exception);
        }
    }

    public async Task<CreatorProfile> StartActivationAsync(
        Guid accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string insertSql = """
            INSERT INTO creator_profiles (
                account_id, status, total_subscribers, active_subscribers, published_posts,
                created_at, activated_at, updated_at)
            VALUES (@account_id, @status, 0, 0, 0, @now, NULL, @now)
            ON CONFLICT (account_id) DO NOTHING;
            """;

        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await using (var insert = new NpgsqlCommand(insertSql, connection))
            {
                insert.Parameters.AddWithValue("account_id", accountId);
                insert.Parameters.AddWithValue("status", (short)CreatorStatus.Activating);
                insert.Parameters.AddWithValue("now", now.UtcDateTime);
                await insert.ExecuteNonQueryAsync(cancellationToken);
            }

            return await FindProfileAsync(connection, accountId, cancellationToken)
                ?? throw new CreatorPersistenceException("Could not start creator activation.");
        }
        catch (NpgsqlException exception)
        {
            throw new CreatorPersistenceException("Could not start creator activation.", exception);
        }
    }

    public async Task<CreatorProfile> CompleteActivationAsync(
        Guid accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE creator_profiles
            SET status = @status,
                activated_at = COALESCE(activated_at, @now),
                updated_at = @now
            WHERE account_id = @account_id
            RETURNING
                account_id, status, total_subscribers, active_subscribers, published_posts,
                created_at, activated_at, updated_at;
            """;

        try
        {
            await using var command = dataSource.CreateCommand(sql);
            command.Parameters.AddWithValue("account_id", accountId);
            command.Parameters.AddWithValue("status", (short)CreatorStatus.Active);
            command.Parameters.AddWithValue("now", now.UtcDateTime);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            return await reader.ReadAsync(cancellationToken)
                ? ReadProfile(reader)
                : throw new CreatorPersistenceException("Creator activation was not started.");
        }
        catch (NpgsqlException exception)
        {
            throw new CreatorPersistenceException("Could not complete creator activation.", exception);
        }
    }

    public async Task<CreatorDashboard?> FindDashboardAsync(
        Guid accountId,
        CancellationToken cancellationToken) =>
        await FindDashboardAsync(accountId, publishedOnly: false, cancellationToken);

    public async Task<CreatorDashboard?> FindPublicProfileAsync(
        Guid creatorId,
        CancellationToken cancellationToken)
    {
        var dashboard = await FindDashboardAsync(creatorId, publishedOnly: true, cancellationToken);
        return dashboard?.Profile.Status == CreatorStatus.Active ? dashboard : null;
    }

    public async Task<SubscriptionTier> CreateTierAsync(
        SubscriptionTier tier,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO subscription_tiers (
                id, creator_id, name, description, monthly_price_minor, currency,
                subscriber_count, status, created_at, updated_at)
            VALUES (
                @id, @creator_id, @name, @description, @monthly_price_minor, @currency,
                @subscriber_count, @status, @created_at, @updated_at)
            RETURNING
                id, creator_id, name, description, monthly_price_minor, currency,
                subscriber_count, status, created_at, updated_at;
            """;

        try
        {
            await using var command = dataSource.CreateCommand(sql);
            command.Parameters.AddWithValue("id", tier.Id);
            command.Parameters.AddWithValue("creator_id", tier.CreatorId);
            command.Parameters.AddWithValue("name", tier.Name);
            command.Parameters.AddWithValue("description", (object?)tier.Description ?? DBNull.Value);
            command.Parameters.AddWithValue("monthly_price_minor", tier.MonthlyPriceMinor);
            command.Parameters.AddWithValue("currency", tier.Currency);
            command.Parameters.AddWithValue("subscriber_count", tier.SubscriberCount);
            command.Parameters.AddWithValue("status", (short)tier.Status);
            command.Parameters.AddWithValue("created_at", tier.CreatedAt.UtcDateTime);
            command.Parameters.AddWithValue("updated_at", tier.UpdatedAt.UtcDateTime);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            return await reader.ReadAsync(cancellationToken)
                ? ReadTier(reader)
                : throw new CreatorPersistenceException("Could not create the subscription tier.");
        }
        catch (NpgsqlException exception)
        {
            throw new CreatorPersistenceException("Could not create the subscription tier.", exception);
        }
    }

    public async Task<TierOffer?> FindPublishedOfferAsync(
        Guid tierId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                tier.id, tier.creator_id, tier.name, tier.description,
                tier.monthly_price_minor, tier.currency, tier.subscriber_count,
                tier.status, tier.created_at, tier.updated_at
            FROM subscription_tiers AS tier
            INNER JOIN creator_profiles AS creator ON creator.account_id = tier.creator_id
            WHERE tier.id = @tier_id
                AND tier.status = @tier_status
                AND creator.status = @creator_status
            LIMIT 1;
            """;

        try
        {
            await using var command = dataSource.CreateCommand(sql);
            command.Parameters.AddWithValue("tier_id", tierId);
            command.Parameters.AddWithValue("tier_status", (short)SubscriptionTierStatus.Published);
            command.Parameters.AddWithValue("creator_status", (short)CreatorStatus.Active);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            var tier = ReadTier(reader);
            return new TierOffer(tier.CreatorId, tier);
        }
        catch (NpgsqlException exception)
        {
            throw new CreatorPersistenceException("Could not load the subscription offer.", exception);
        }
    }

    public async Task RecordActiveMembershipAsync(
        Guid creatorId,
        Guid tierId,
        Guid membershipId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string insertSql = """
            INSERT INTO processed_membership_activations (
                membership_id, creator_id, tier_id, processed_at)
            VALUES (@membership_id, @creator_id, @tier_id, @now)
            ON CONFLICT (membership_id) DO NOTHING;
            """;
        const string updateCreatorSql = """
            UPDATE creator_profiles
            SET total_subscribers = total_subscribers + 1,
                active_subscribers = active_subscribers + 1,
                updated_at = @now
            WHERE account_id = @creator_id;
            """;
        const string updateTierSql = """
            UPDATE subscription_tiers
            SET subscriber_count = subscriber_count + 1,
                updated_at = @now
            WHERE id = @tier_id AND creator_id = @creator_id;
            """;

        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            await using (var insert = new NpgsqlCommand(insertSql, connection, transaction))
            {
                insert.Parameters.AddWithValue("membership_id", membershipId);
                insert.Parameters.AddWithValue("creator_id", creatorId);
                insert.Parameters.AddWithValue("tier_id", tierId);
                insert.Parameters.AddWithValue("now", now.UtcDateTime);
                if (await insert.ExecuteNonQueryAsync(cancellationToken) == 0)
                {
                    await transaction.CommitAsync(cancellationToken);
                    return;
                }
            }

            await using (var updateCreator = new NpgsqlCommand(updateCreatorSql, connection, transaction))
            {
                updateCreator.Parameters.AddWithValue("creator_id", creatorId);
                updateCreator.Parameters.AddWithValue("now", now.UtcDateTime);
                if (await updateCreator.ExecuteNonQueryAsync(cancellationToken) != 1)
                {
                    throw new CreatorPersistenceException("Creator profile for the membership was not found.");
                }
            }

            await using (var updateTier = new NpgsqlCommand(updateTierSql, connection, transaction))
            {
                updateTier.Parameters.AddWithValue("tier_id", tierId);
                updateTier.Parameters.AddWithValue("creator_id", creatorId);
                updateTier.Parameters.AddWithValue("now", now.UtcDateTime);
                if (await updateTier.ExecuteNonQueryAsync(cancellationToken) != 1)
                {
                    throw new CreatorPersistenceException("Subscription tier for the membership was not found.");
                }
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch (NpgsqlException exception)
        {
            throw new CreatorPersistenceException("Could not update creator subscriber statistics.", exception);
        }
    }

    private async Task<CreatorDashboard?> FindDashboardAsync(
        Guid accountId,
        bool publishedOnly,
        CancellationToken cancellationToken)
    {
        var tiersSql = """
            SELECT
                id, creator_id, name, description, monthly_price_minor, currency,
                subscriber_count, status, created_at, updated_at
            FROM subscription_tiers
            WHERE creator_id = @account_id
            """ + (publishedOnly ? " AND status = @published_status" : string.Empty) + " ORDER BY created_at, id;";

        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            var profile = await FindProfileAsync(connection, accountId, cancellationToken);
            if (profile is null)
            {
                return null;
            }

            var tiers = new List<SubscriptionTier>();
            await using var command = new NpgsqlCommand(tiersSql, connection);
            command.Parameters.AddWithValue("account_id", accountId);
            if (publishedOnly)
            {
                command.Parameters.AddWithValue("published_status", (short)SubscriptionTierStatus.Published);
            }
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                tiers.Add(ReadTier(reader));
            }

            return new CreatorDashboard(profile, tiers);
        }
        catch (NpgsqlException exception)
        {
            throw new CreatorPersistenceException("Could not load the creator dashboard.", exception);
        }
    }

    private static async Task<CreatorProfile?> FindProfileAsync(
        NpgsqlConnection connection,
        Guid accountId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                account_id, status, total_subscribers, active_subscribers, published_posts,
                created_at, activated_at, updated_at
            FROM creator_profiles
            WHERE account_id = @account_id
            LIMIT 1;
            """;

        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("account_id", accountId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadProfile(reader) : null;
    }

    private static CreatorProfile ReadProfile(NpgsqlDataReader reader) => new(
        reader.GetGuid(0),
        (CreatorStatus)reader.GetInt16(1),
        reader.GetInt64(2),
        reader.GetInt64(3),
        reader.GetInt64(4),
        AsUtcOffset(reader.GetDateTime(5)),
        reader.IsDBNull(6) ? null : AsUtcOffset(reader.GetDateTime(6)),
        AsUtcOffset(reader.GetDateTime(7)));

    private static SubscriptionTier ReadTier(NpgsqlDataReader reader) => new(
        reader.GetGuid(0),
        reader.GetGuid(1),
        reader.GetString(2),
        reader.IsDBNull(3) ? null : reader.GetString(3),
        reader.GetInt64(4),
        reader.GetString(5).Trim(),
        reader.GetInt64(6),
        (SubscriptionTierStatus)reader.GetInt16(7),
        AsUtcOffset(reader.GetDateTime(8)),
        AsUtcOffset(reader.GetDateTime(9)));

    private static DateTimeOffset AsUtcOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
