using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InspireAlways.Membership.Application;
using InspireAlways.Membership.Infrastructure.Identity;

namespace InspireAlways.Membership.Infrastructure.Creator;

public sealed class CreatorCatalogOptions
{
    public string BaseUrl { get; init; } = "http://localhost:5102";
}

public sealed class CreatorCatalogClient(
    HttpClient httpClient,
    IServiceTokenProvider serviceTokens)
    : ICreatorCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<CreatorTierOffer> GetOfferAsync(
        Guid tierId,
        CancellationToken cancellationToken)
    {
        using var request = await CreateRequestAsync(
            HttpMethod.Get,
            $"internal/v1/tiers/{tierId:D}/offer",
            cancellationToken);
        using var response = await SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new MembershipTierNotFoundException();
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new MembershipIntegrationException(
                $"Creator Service rejected the offer request with status {(int)response.StatusCode}.");
        }

        var offer = await response.Content.ReadFromJsonAsync<TierOfferResponse>(
            JsonOptions,
            cancellationToken)
            ?? throw new MembershipIntegrationException("Creator Service returned an invalid offer.");
        return new CreatorTierOffer(
            offer.CreatorId,
            offer.Tier.Id,
            offer.Tier.Name,
            offer.Tier.MonthlyPriceMinor,
            offer.Tier.Currency);
    }

    public async Task RecordActiveMembershipAsync(
        Guid creatorId,
        Guid tierId,
        Guid membershipId,
        CancellationToken cancellationToken)
    {
        using var request = await CreateRequestAsync(
            HttpMethod.Post,
            $"internal/v1/creators/{creatorId:D}/active-memberships",
            cancellationToken);
        request.Content = JsonContent.Create(new { membershipId, tierId });
        using var response = await SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new MembershipIntegrationException(
                $"Creator Service rejected the subscriber projection with status {(int)response.StatusCode}.");
        }
    }

    private async Task<HttpRequestMessage> CreateRequestAsync(
        HttpMethod method,
        string path,
        CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer",
            await serviceTokens.GetAccessTokenAsync(cancellationToken));
        return request;
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await httpClient.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new MembershipIntegrationException("Creator Service is unavailable.", exception);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new MembershipIntegrationException("Creator Service timed out.", exception);
        }
    }

    private sealed record TierOfferResponse(Guid CreatorId, SubscriptionTierResponse Tier);

    private sealed record SubscriptionTierResponse(
        Guid Id,
        string Name,
        long MonthlyPriceMinor,
        string Currency);
}
