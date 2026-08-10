using InspireAlways.Creator.Domain;

namespace InspireAlways.Creator.Application;

public sealed class CreatorUseCases(
    ICreatorRepository creators,
    ICreatorRoleManager roleManager,
    TimeProvider timeProvider)
{
    public async Task<CreatorProfile> ActivateAsync(
        Guid accountId,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var profile = await creators.StartActivationAsync(accountId, now, cancellationToken);

        // Both operations are deliberately idempotent. If the process stops after Keycloak is
        // updated but before PostgreSQL is marked active, repeating this command heals the state.
        await roleManager.AssignCreatorRoleAsync(accountId, cancellationToken);

        return profile.Status == CreatorStatus.Active
            ? profile
            : await creators.CompleteActivationAsync(accountId, timeProvider.GetUtcNow(), cancellationToken);
    }

    public async Task<CreatorDashboard> GetDashboardAsync(
        Guid accountId,
        CancellationToken cancellationToken)
    {
        var dashboard = await creators.FindDashboardAsync(accountId, cancellationToken);
        if (dashboard is null || dashboard.Profile.Status != CreatorStatus.Active)
        {
            throw new CreatorNotFoundException();
        }

        return dashboard;
    }
}
