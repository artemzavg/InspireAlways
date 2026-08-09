using InspireAlways.Account.Domain;

namespace InspireAlways.Account.Application;

public sealed record RegisterAccountCommand(
    string Email,
    string Handle,
    string DisplayName,
    string Password,
    string Locale,
    string TimeZone);

public sealed record RegisterAccountResult(
    Guid AccountId,
    DateTimeOffset VerificationExpiresAt);

public sealed record VerifyEmailCommand(Guid AccountId, string Code);

public sealed record LoginCommand(string Email, string Password);

public sealed record IdentityTokenSet(
    string AccessToken,
    string RefreshToken,
    int ExpiresIn,
    int RefreshExpiresIn,
    string TokenType);

public sealed record LoginResult(AccountProfile Account, IdentityTokenSet Tokens);

public interface IIdentityProvider
{
    Task<Guid> CreateUserAsync(
        string email,
        string handle,
        string displayName,
        string password,
        CancellationToken cancellationToken);

    Task DeleteUserAsync(Guid userId, CancellationToken cancellationToken);

    Task MarkEmailVerifiedAsync(Guid userId, CancellationToken cancellationToken);

    Task<IdentityTokenSet> AuthenticateAsync(
        string email,
        string password,
        CancellationToken cancellationToken);

    Task<IdentityTokenSet> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken);

    Task RevokeRefreshTokenAsync(
        string refreshToken,
        CancellationToken cancellationToken);
}

public interface IVerificationMessageSender
{
    Task SendAsync(
        AccountProfile account,
        string code,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken);
}

public interface IAccountRepository
{
    Task InitializeAsync(CancellationToken cancellationToken);

    Task<bool> EmailOrHandleExistsAsync(
        string normalizedEmail,
        string normalizedHandle,
        CancellationToken cancellationToken);

    Task CreateAsync(
        AccountProfile account,
        byte[] verificationCodeHash,
        DateTimeOffset verificationExpiresAt,
        CancellationToken cancellationToken);

    Task<AccountProfile?> FindByIdAsync(Guid accountId, CancellationToken cancellationToken);

    Task<AccountProfile?> FindByEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken);

    Task<VerificationCodeCheck> CheckVerificationCodeAsync(
        Guid accountId,
        byte[] codeHash,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<AccountProfile> MarkEmailVerifiedAsync(
        Guid accountId,
        Guid verificationId,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<ReplaceVerificationResult> ReplaceVerificationCodeAsync(
        Guid accountId,
        byte[] codeHash,
        DateTimeOffset expiresAt,
        DateTimeOffset now,
        CancellationToken cancellationToken);
}

public sealed record VerificationCodeCheck(
    VerificationCodeStatus Status,
    AccountProfile? Account = null,
    Guid? VerificationId = null);

public enum VerificationCodeStatus
{
    Valid,
    AccountNotFound,
    AlreadyVerified,
    Invalid,
    Expired,
    TooManyAttempts,
}

public sealed record ReplaceVerificationResult(
    ReplaceVerificationStatus Status,
    AccountProfile? Account = null);

public enum ReplaceVerificationStatus
{
    Replaced,
    AccountNotFound,
    AlreadyVerified,
    TooSoon,
}

public sealed class AccountUniquenessException(string message) : Exception(message);

public sealed class IdentityConflictException(string message) : Exception(message);

public sealed class IdentityAuthenticationException : Exception
{
}

public sealed class IdentityProviderException(string message, Exception? innerException = null)
    : Exception(message, innerException);

public sealed class AccountConflictException(string message) : Exception(message);

public sealed class AccountNotFoundException : Exception
{
}

public sealed class InvalidCredentialsException : Exception
{
}

public sealed class EmailNotVerifiedException(Guid accountId) : Exception
{
    public Guid AccountId { get; } = accountId;
}

public sealed class AccountUnavailableException : Exception
{
}

public sealed class InvalidVerificationCodeException : Exception
{
}

public sealed class VerificationCodeExpiredException : Exception
{
}

public sealed class VerificationRateLimitedException : Exception
{
}
