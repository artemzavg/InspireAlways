using InspireAlways.Account.Application;
using InspireAlways.Account.Domain;

namespace InspireAlways.Account.Api;

public sealed record RegisterRequest(
    string Email,
    string Handle,
    string DisplayName,
    string Password,
    string? Locale,
    string? TimeZone);

public sealed record RegisterResponse(Guid AccountId, DateTimeOffset VerificationExpiresAt);

public sealed record VerifyEmailRequest(Guid AccountId, string Code);

public sealed record ResendVerificationRequest(Guid AccountId);

public sealed record ResendVerificationResponse(DateTimeOffset VerificationExpiresAt);

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record LoginResponse(AccountResponse Account, IdentityTokenSet Tokens);

public sealed record AccountResponse(
    Guid Id,
    string Email,
    string Handle,
    string DisplayName,
    string Locale,
    string TimeZone,
    string Status,
    bool EmailVerified,
    DateTimeOffset CreatedAt)
{
    public static AccountResponse From(AccountProfile account) => new(
        account.Id,
        account.Email,
        account.Handle,
        account.DisplayName,
        account.Locale,
        account.TimeZone,
        account.Status.ToString().ToLowerInvariant(),
        account.EmailVerified,
        account.CreatedAt);
}

public sealed record PublicAccountResponse(
    Guid Id,
    string Handle,
    string DisplayName,
    DateTimeOffset CreatedAt)
{
    public static PublicAccountResponse From(AccountProfile account) => new(
        account.Id,
        account.Handle,
        account.DisplayName,
        account.CreatedAt);
}
