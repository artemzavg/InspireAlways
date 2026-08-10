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

    public async Task<CreatorDashboard> GetPublicProfileAsync(
        Guid creatorId,
        CancellationToken cancellationToken)
    {
        var dashboard = await creators.FindPublicProfileAsync(creatorId, cancellationToken);
        if (dashboard is null)
        {
            throw new CreatorNotFoundException();
        }

        return dashboard;
    }

    public async Task<SubscriptionTier> CreateTierAsync(
        Guid accountId,
        CreateSubscriptionTierCommand command,
        CancellationToken cancellationToken)
    {
        ValidateTier(command);

        var dashboard = await creators.FindDashboardAsync(accountId, cancellationToken);
        if (dashboard is null || dashboard.Profile.Status != CreatorStatus.Active)
        {
            throw new CreatorNotFoundException();
        }

        var now = timeProvider.GetUtcNow();
        var tier = new SubscriptionTier(
            Guid.NewGuid(),
            accountId,
            command.Name.Trim(),
            string.IsNullOrWhiteSpace(command.Description) ? null : command.Description.Trim(),
            command.MonthlyPriceMinor,
            command.Currency.Trim().ToUpperInvariant(),
            0,
            SubscriptionTierStatus.Published,
            now,
            now);

        return await creators.CreateTierAsync(tier, cancellationToken);
    }

    public async Task<TierOffer> GetPublishedOfferAsync(
        Guid tierId,
        CancellationToken cancellationToken) =>
        await creators.FindPublishedOfferAsync(tierId, cancellationToken)
        ?? throw new TierNotFoundException();

    public Task RecordActiveMembershipAsync(
        Guid creatorId,
        Guid tierId,
        Guid membershipId,
        CancellationToken cancellationToken) =>
        creators.RecordActiveMembershipAsync(
            creatorId,
            tierId,
            membershipId,
            timeProvider.GetUtcNow(),
            cancellationToken);

    private static void ValidateTier(CreateSubscriptionTierCommand command)
    {
        var errors = new Dictionary<string, string[]>();
        var name = command.Name?.Trim() ?? string.Empty;
        if (name.Length is < 1 or > 80)
        {
            errors["name"] = ["Название должно содержать от 1 до 80 символов."];
        }

        if (command.Description?.Trim().Length > 500)
        {
            errors["description"] = ["Описание не должно превышать 500 символов."];
        }

        if (command.MonthlyPriceMinor is < 0 or > 100_000_000)
        {
            errors["monthlyPriceMinor"] = ["Стоимость должна быть от 0 до 1 000 000 в основной валютной единице."];
        }

        var currency = command.Currency?.Trim() ?? string.Empty;
        if (currency.Length != 3 || !currency.All(char.IsAsciiLetter))
        {
            errors["currency"] = ["Укажите трёхбуквенный код валюты."];
        }

        if (errors.Count > 0)
        {
            throw new CreatorValidationException(errors);
        }
    }
}
