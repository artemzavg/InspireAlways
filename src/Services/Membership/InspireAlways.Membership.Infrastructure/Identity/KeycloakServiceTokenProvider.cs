using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using InspireAlways.Membership.Application;

namespace InspireAlways.Membership.Infrastructure.Identity;

public sealed class KeycloakServiceAccountOptions
{
    public string Authority { get; init; } = "http://localhost:8080/realms/inspire-always";

    public string ClientId { get; init; } = "membership-service";

    public string ClientSecret { get; init; } = string.Empty;
}

public interface IServiceTokenProvider
{
    Task<string> GetAccessTokenAsync(CancellationToken cancellationToken);
}

public sealed class KeycloakServiceTokenProvider(
    HttpClient httpClient,
    KeycloakServiceAccountOptions options,
    TimeProvider timeProvider) : IServiceTokenProvider
{
    private readonly SemaphoreSlim refreshLock = new(1, 1);
    private CachedToken? cachedToken;

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        var token = GetValidToken();
        if (token is not null)
        {
            return token;
        }

        await refreshLock.WaitAsync(cancellationToken);
        try
        {
            token = GetValidToken();
            if (token is not null)
            {
                return token;
            }

            return await RequestTokenAsync(cancellationToken);
        }
        finally
        {
            refreshLock.Release();
        }
    }

    private string? GetValidToken()
    {
        var snapshot = cachedToken;
        return snapshot is not null && timeProvider.GetUtcNow() < snapshot.ValidUntil
            ? snapshot.Value
            : null;
    }

    private async Task<string> RequestTokenAsync(CancellationToken cancellationToken)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = options.ClientId,
            ["client_secret"] = options.ClientSecret,
        });

        try
        {
            using var response = await httpClient.PostAsync(
                "protocol/openid-connect/token",
                content,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new MembershipIntegrationException(
                    $"Keycloak rejected the service token request with status {(int)response.StatusCode}.");
            }

            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(
                cancellationToken: cancellationToken);
            if (token is null || string.IsNullOrWhiteSpace(token.AccessToken) || token.ExpiresIn <= 0)
            {
                throw new MembershipIntegrationException("Keycloak returned an invalid service token.");
            }

            cachedToken = new CachedToken(
                token.AccessToken,
                timeProvider.GetUtcNow().AddSeconds(Math.Max(1, token.ExpiresIn - 30)));
            return token.AccessToken;
        }
        catch (HttpRequestException exception)
        {
            throw new MembershipIntegrationException("Keycloak is unavailable.", exception);
        }
        catch (JsonException exception)
        {
            throw new MembershipIntegrationException("Keycloak returned an invalid service token.", exception);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new MembershipIntegrationException("Keycloak service token request timed out.", exception);
        }
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);

    private sealed record CachedToken(string Value, DateTimeOffset ValidUntil);
}
