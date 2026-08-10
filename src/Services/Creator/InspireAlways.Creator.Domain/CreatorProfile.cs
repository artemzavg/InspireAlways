namespace InspireAlways.Creator.Domain;

public sealed record CreatorProfile(
    Guid AccountId,
    CreatorStatus Status,
    long TotalSubscribers,
    long ActiveSubscribers,
    long PublishedPosts,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ActivatedAt,
    DateTimeOffset UpdatedAt);

public enum CreatorStatus : short
{
    Activating = 0,
    Active = 1,
}

public sealed record SubscriptionTier(
    Guid Id,
    Guid CreatorId,
    string Name,
    string? Description,
    long MonthlyPriceMinor,
    string Currency,
    long SubscriberCount,
    SubscriptionTierStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public enum SubscriptionTierStatus : short
{
    Draft = 0,
    Published = 1,
    Archived = 2,
}
