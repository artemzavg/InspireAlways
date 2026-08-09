namespace InspireAlways.Account.Domain;

public sealed record AccountProfile(
    Guid Id,
    string Email,
    string Handle,
    string DisplayName,
    string Locale,
    string TimeZone,
    AccountStatus Status,
    bool EmailVerified,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public enum AccountStatus
{
    Active = 0,
    Suspended = 1,
    DeletionRequested = 2,
    Deleted = 3,
}
