using InspireAlways.Creator.Domain;

namespace InspireAlways.Creator.Application;

public sealed record CreatorDashboard(
    CreatorProfile Profile,
    IReadOnlyList<SubscriptionTier> Tiers);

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
}

public interface ICreatorRoleManager
{
    Task AssignCreatorRoleAsync(Guid accountId, CancellationToken cancellationToken);
}

public sealed class CreatorNotFoundException : Exception
{
}

public sealed class CreatorPersistenceException(string message, Exception? innerException = null)
    : Exception(message, innerException);

public sealed class CreatorIdentityProviderException(string message, Exception? innerException = null)
    : Exception(message, innerException);
