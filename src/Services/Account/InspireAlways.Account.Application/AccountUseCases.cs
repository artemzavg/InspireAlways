using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using InspireAlways.Account.Domain;

namespace InspireAlways.Account.Application;

public sealed class AccountUseCases(
    IAccountRepository accounts,
    IIdentityProvider identityProvider,
    IVerificationMessageSender verificationSender,
    TimeProvider timeProvider)
{
    private static readonly TimeSpan VerificationLifetime = TimeSpan.FromMinutes(15);

    public async Task<RegisterAccountResult> RegisterAsync(
        RegisterAccountCommand command,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = NormalizeEmail(command.Email);
        var normalizedHandle = NormalizeHandle(command.Handle);

        if (await accounts.EmailOrHandleExistsAsync(normalizedEmail, normalizedHandle, cancellationToken))
        {
            throw new AccountConflictException("Аккаунт с таким email или именем пользователя уже существует.");
        }

        Guid identityId;
        try
        {
            identityId = await identityProvider.CreateUserAsync(
                normalizedEmail,
                normalizedHandle,
                command.DisplayName.Trim(),
                command.Password,
                cancellationToken);
        }
        catch (IdentityConflictException)
        {
            throw new AccountConflictException("Аккаунт с таким email или именем пользователя уже существует.");
        }

        var now = timeProvider.GetUtcNow();
        var code = CreateVerificationCode();
        var expiresAt = now.Add(VerificationLifetime);
        var account = new AccountProfile(
            identityId,
            normalizedEmail,
            normalizedHandle,
            command.DisplayName.Trim(),
            NormalizeLocale(command.Locale),
            NormalizeTimeZone(command.TimeZone),
            AccountStatus.Active,
            false,
            now,
            now);

        try
        {
            await accounts.CreateAsync(account, HashCode(code), expiresAt, cancellationToken);
        }
        catch (AccountUniquenessException)
        {
            await TryDeleteIdentityAsync(identityId, cancellationToken);
            throw new AccountConflictException("Аккаунт с таким email или именем пользователя уже существует.");
        }
        catch
        {
            await TryDeleteIdentityAsync(identityId, cancellationToken);
            throw;
        }

        await verificationSender.SendAsync(account, code, expiresAt, cancellationToken);
        return new RegisterAccountResult(identityId, expiresAt);
    }

    public async Task<AccountProfile> VerifyEmailAsync(
        VerifyEmailCommand command,
        CancellationToken cancellationToken)
    {
        var check = await accounts.CheckVerificationCodeAsync(
            command.AccountId,
            HashCode(command.Code),
            timeProvider.GetUtcNow(),
            cancellationToken);

        switch (check.Status)
        {
            case VerificationCodeStatus.AccountNotFound:
                throw new AccountNotFoundException();
            case VerificationCodeStatus.AlreadyVerified:
                return check.Account!;
            case VerificationCodeStatus.Invalid:
                throw new InvalidVerificationCodeException();
            case VerificationCodeStatus.Expired:
                throw new VerificationCodeExpiredException();
            case VerificationCodeStatus.TooManyAttempts:
                throw new VerificationRateLimitedException();
            case VerificationCodeStatus.Valid:
                break;
            default:
                throw new InvalidOperationException("Unknown verification status.");
        }

        await identityProvider.MarkEmailVerifiedAsync(command.AccountId, cancellationToken);
        return await accounts.MarkEmailVerifiedAsync(
            command.AccountId,
            check.VerificationId!.Value,
            timeProvider.GetUtcNow(),
            cancellationToken);
    }

    public async Task<DateTimeOffset> ResendVerificationAsync(
        Guid accountId,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var code = CreateVerificationCode();
        var expiresAt = now.Add(VerificationLifetime);
        var result = await accounts.ReplaceVerificationCodeAsync(
            accountId,
            HashCode(code),
            expiresAt,
            now,
            cancellationToken);

        switch (result.Status)
        {
            case ReplaceVerificationStatus.AccountNotFound:
                throw new AccountNotFoundException();
            case ReplaceVerificationStatus.AlreadyVerified:
                throw new AccountConflictException("Email уже подтверждён.");
            case ReplaceVerificationStatus.TooSoon:
                throw new VerificationRateLimitedException();
            case ReplaceVerificationStatus.Replaced:
                break;
            default:
                throw new InvalidOperationException("Unknown verification replacement status.");
        }

        await verificationSender.SendAsync(result.Account!, code, expiresAt, cancellationToken);
        return expiresAt;
    }

    public async Task<LoginResult> LoginAsync(LoginCommand command, CancellationToken cancellationToken)
    {
        var account = await accounts.FindByEmailAsync(NormalizeEmail(command.Email), cancellationToken);
        if (account is null)
        {
            throw new InvalidCredentialsException();
        }

        if (!account.EmailVerified)
        {
            throw new EmailNotVerifiedException(account.Id);
        }

        if (account.Status != AccountStatus.Active)
        {
            throw new AccountUnavailableException();
        }

        try
        {
            var tokens = await identityProvider.AuthenticateAsync(account.Email, command.Password, cancellationToken);
            return new LoginResult(account, tokens);
        }
        catch (IdentityAuthenticationException)
        {
            throw new InvalidCredentialsException();
        }
    }

    public Task<IdentityTokenSet> RefreshAsync(string refreshToken, CancellationToken cancellationToken) =>
        identityProvider.RefreshAsync(refreshToken, cancellationToken);

    public Task LogoutAsync(string refreshToken, CancellationToken cancellationToken) =>
        identityProvider.RevokeRefreshTokenAsync(refreshToken, cancellationToken);

    public async Task<AccountProfile> GetAccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        await accounts.FindByIdAsync(accountId, cancellationToken) ?? throw new AccountNotFoundException();

    private async Task TryDeleteIdentityAsync(Guid identityId, CancellationToken cancellationToken)
    {
        try
        {
            await identityProvider.DeleteUserAsync(identityId, cancellationToken);
        }
        catch
        {
            // The original persistence error remains the primary failure. A reconciliation job can
            // remove an orphaned Keycloak user if this best-effort compensation also fails.
        }
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static string NormalizeHandle(string handle) => handle.Trim().TrimStart('@').ToLowerInvariant();

    private static string NormalizeLocale(string locale) =>
        string.IsNullOrWhiteSpace(locale) ? "ru-RU" : locale.Trim();

    private static string NormalizeTimeZone(string timeZone) =>
        string.IsNullOrWhiteSpace(timeZone) ? "Europe/Moscow" : timeZone.Trim();

    private static string CreateVerificationCode() =>
        RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);

    private static byte[] HashCode(string code) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(code.Trim()));
}
