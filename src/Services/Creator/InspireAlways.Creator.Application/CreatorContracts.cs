using InspireAlways.Creator.Domain;

namespace InspireAlways.Creator.Application;

public sealed record CreatorDashboard(
    CreatorProfile Profile,
    IReadOnlyList<SubscriptionTier> Tiers);

public sealed record CreateSubscriptionTierCommand(
    string Name,
    string? Description,
    long MonthlyPriceMinor,
    string Currency);

public sealed record TierOffer(
    Guid CreatorId,
    SubscriptionTier Tier);

public interface ICreatorRepository
{
    Task InitializeAsync(CancellationToken cancellationToken);

    Task<CreatorProfile> StartActivationAsync(
        Guid accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<CreatorProfile> CompleteActivationAsync(
        Guid accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<CreatorDashboard?> FindDashboardAsync(
        Guid accountId,
        CancellationToken cancellationToken);

    Task<CreatorDashboard?> FindPublicProfileAsync(
        Guid creatorId,
        CancellationToken cancellationToken);

    Task<SubscriptionTier> CreateTierAsync(
        SubscriptionTier tier,
        CancellationToken cancellationToken);

    Task<TierOffer?> FindPublishedOfferAsync(
        Guid tierId,
        CancellationToken cancellationToken);

    Task RecordActiveMembershipAsync(
        Guid creatorId,
        Guid tierId,
        Guid membershipId,
        DateTimeOffset now,
        CancellationToken cancellationToken);
}

public interface ICreatorRoleManager
{
    Task AssignCreatorRoleAsync(Guid accountId, CancellationToken cancellationToken);
}

public sealed class CreatorNotFoundException : Exception
{
}

public sealed class TierNotFoundException : Exception
{
}

public sealed class CreatorValidationException(IReadOnlyDictionary<string, string[]> errors)
    : Exception("Creator request validation failed.")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}

public sealed class CreatorPersistenceException(string message, Exception? innerException = null)
    : Exception(message, innerException);

public sealed class CreatorIdentityProviderException(string message, Exception? innerException = null)
    : Exception(message, innerException);
