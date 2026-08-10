namespace InspireAlways.Membership.Domain;

public sealed record Membership(
    Guid Id,
    Guid SubscriberId,
    Guid CreatorId,
    Guid TierId,
    string TierName,
    long MonthlyPriceMinor,
    string Currency,
    MembershipStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ActivatedAt);

public enum MembershipStatus : short
{
    PendingPayment = 0,
    Active = 1,
}
