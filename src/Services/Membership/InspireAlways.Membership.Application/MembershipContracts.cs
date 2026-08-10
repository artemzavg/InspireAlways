using InspireAlways.Membership.Domain;
using MembershipRecord = InspireAlways.Membership.Domain.Membership;

namespace InspireAlways.Membership.Application;

public sealed record CreatorTierOffer(
    Guid CreatorId,
    Guid TierId,
    string TierName,
    long MonthlyPriceMinor,
    string Currency);

public sealed record StartMembershipResult(
    MembershipRecord Membership,
    bool Created,
    bool CheckoutRequired,
    string? CheckoutUrl);

public interface IMembershipRepository
{
    Task InitializeAsync(CancellationToken cancellationToken);

    Task<(MembershipRecord Membership, bool Created)> CreateOrGetAsync(
        MembershipRecord membership,
        CancellationToken cancellationToken);
}

public interface ICreatorCatalog
{
    Task<CreatorTierOffer> GetOfferAsync(Guid tierId, CancellationToken cancellationToken);

    Task RecordActiveMembershipAsync(
        Guid creatorId,
        Guid tierId,
        Guid membershipId,
        CancellationToken cancellationToken);
}

public sealed class MembershipTierNotFoundException : Exception
{
}

public sealed class SelfMembershipException : Exception
{
}

public sealed class ExistingMembershipException : Exception
{
}

public sealed class MembershipPersistenceException(string message, Exception? innerException = null)
    : Exception(message, innerException);

public sealed class MembershipIntegrationException(string message, Exception? innerException = null)
    : Exception(message, innerException);
