using InspireAlways.Membership.Domain;
using MembershipRecord = InspireAlways.Membership.Domain.Membership;

namespace InspireAlways.Membership.Application;

public sealed class MembershipUseCases(
    IMembershipRepository memberships,
    ICreatorCatalog creatorCatalog,
    TimeProvider timeProvider)
{
    public async Task<StartMembershipResult> StartAsync(
        Guid subscriberId,
        Guid tierId,
        CancellationToken cancellationToken)
    {
        var offer = await creatorCatalog.GetOfferAsync(tierId, cancellationToken);
        if (offer.CreatorId == subscriberId)
        {
            throw new SelfMembershipException();
        }

        var now = timeProvider.GetUtcNow();
        var isFree = offer.MonthlyPriceMinor == 0;
        var requestedMembership = new MembershipRecord(
            Guid.NewGuid(),
            subscriberId,
            offer.CreatorId,
            offer.TierId,
            offer.TierName,
            offer.MonthlyPriceMinor,
            offer.Currency,
            isFree ? MembershipStatus.Active : MembershipStatus.PendingPayment,
            now,
            isFree ? now : null);

        var (membership, created) = await memberships.CreateOrGetAsync(
            requestedMembership,
            cancellationToken);
        if (!created && membership.TierId != offer.TierId)
        {
            throw new ExistingMembershipException();
        }

        if (membership.Status == MembershipStatus.Active)
        {
            // The Creator projection endpoint is idempotent, so retrying here repairs a previous
            // timeout after the membership transaction was committed.
            await creatorCatalog.RecordActiveMembershipAsync(
                membership.CreatorId,
                membership.TierId,
                membership.Id,
                cancellationToken);
        }

        return new StartMembershipResult(
            membership,
            created,
            membership.Status == MembershipStatus.PendingPayment,
            null);
    }
}
