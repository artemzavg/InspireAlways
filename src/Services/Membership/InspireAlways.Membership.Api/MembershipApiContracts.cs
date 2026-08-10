using InspireAlways.Membership.Application;
using InspireAlways.Membership.Domain;

namespace InspireAlways.Membership.Api;

public sealed record StartMembershipRequest(Guid TierId);

public sealed record MembershipResponse(
    Guid Id,
    Guid SubscriberId,
    Guid CreatorId,
    Guid TierId,
    string TierName,
    long MonthlyPriceMinor,
    string Currency,
    string Status,
    bool CheckoutRequired,
    string? CheckoutUrl,
    DateTimeOffset CreatedAt)
{
    public static MembershipResponse From(StartMembershipResult result) => new(
        result.Membership.Id,
        result.Membership.SubscriberId,
        result.Membership.CreatorId,
        result.Membership.TierId,
        result.Membership.TierName,
        result.Membership.MonthlyPriceMinor,
        result.Membership.Currency,
        result.Membership.Status switch
        {
            MembershipStatus.PendingPayment => "pendingPayment",
            MembershipStatus.Active => "active",
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Membership.Status, null),
        },
        result.CheckoutRequired,
        result.CheckoutUrl,
        result.Membership.CreatedAt);
}
