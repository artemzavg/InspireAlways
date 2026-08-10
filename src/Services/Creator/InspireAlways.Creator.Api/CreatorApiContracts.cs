using InspireAlways.Creator.Application;
using InspireAlways.Creator.Domain;

namespace InspireAlways.Creator.Api;

public sealed record CreateSubscriptionTierRequest(
    string Name,
    string? Description,
    long MonthlyPriceMinor,
    string Currency);

public sealed record ActiveMembershipProjectionRequest(
    Guid MembershipId,
    Guid TierId);

public sealed record CreatorActivationResponse(
    Guid AccountId,
    string Status,
    DateTimeOffset? ActivatedAt)
{
    public static CreatorActivationResponse From(CreatorProfile profile) => new(
        profile.AccountId,
        ToApiValue(profile.Status),
        profile.ActivatedAt);

    private static string ToApiValue(CreatorStatus status) => status switch
    {
        CreatorStatus.Activating => "activating",
        CreatorStatus.Active => "active",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };
}

public sealed record CreatorDashboardResponse(
    Guid CreatorId,
    string Status,
    DateTimeOffset ActivatedAt,
    CreatorStatisticsResponse Statistics,
    IReadOnlyList<SubscriptionTierResponse> Tiers)
{
    public static CreatorDashboardResponse From(CreatorDashboard dashboard) => new(
        dashboard.Profile.AccountId,
        "active",
        dashboard.Profile.ActivatedAt!.Value,
        new CreatorStatisticsResponse(
            dashboard.Profile.TotalSubscribers,
            dashboard.Profile.ActiveSubscribers,
            dashboard.Profile.PublishedPosts,
            dashboard.Tiers.Count),
        dashboard.Tiers.Select(SubscriptionTierResponse.From).ToArray());
}

public sealed record CreatorStatisticsResponse(
    long TotalSubscribers,
    long ActiveSubscribers,
    long PublishedPosts,
    int TierCount);

public sealed record PublicCreatorResponse(
    Guid CreatorId,
    CreatorStatisticsResponse Statistics,
    IReadOnlyList<SubscriptionTierResponse> Tiers)
{
    public static PublicCreatorResponse From(CreatorDashboard dashboard) => new(
        dashboard.Profile.AccountId,
        new CreatorStatisticsResponse(
            dashboard.Profile.TotalSubscribers,
            dashboard.Profile.ActiveSubscribers,
            dashboard.Profile.PublishedPosts,
            dashboard.Tiers.Count),
        dashboard.Tiers.Select(SubscriptionTierResponse.From).ToArray());
}

public sealed record TierOfferResponse(
    Guid CreatorId,
    SubscriptionTierResponse Tier)
{
    public static TierOfferResponse From(TierOffer offer) => new(
        offer.CreatorId,
        SubscriptionTierResponse.From(offer.Tier));
}

public sealed record SubscriptionTierResponse(
    Guid Id,
    string Name,
    string? Description,
    long MonthlyPriceMinor,
    string Currency,
    long SubscriberCount,
    string Status)
{
    public static SubscriptionTierResponse From(SubscriptionTier tier) => new(
        tier.Id,
        tier.Name,
        tier.Description,
        tier.MonthlyPriceMinor,
        tier.Currency,
        tier.SubscriberCount,
        tier.Status switch
        {
            SubscriptionTierStatus.Draft => "draft",
            SubscriptionTierStatus.Published => "published",
            SubscriptionTierStatus.Archived => "archived",
            _ => throw new ArgumentOutOfRangeException(nameof(tier), tier.Status, null),
        });
}
