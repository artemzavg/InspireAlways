using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using InspireAlways.Account.Application;

namespace InspireAlways.Account.Infrastructure.Identity;

public sealed class KeycloakIdentityProvider(HttpClient httpClient, KeycloakOptions options) : IIdentityProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<Guid> CreateUserAsync(
        string email,
        string handle,
        string displayName,
        string password,
        CancellationToken cancellationToken)
    {
        var (firstName, lastName) = SplitDisplayName(displayName);
        var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"admin/realms/{Uri.EscapeDataString(options.Realm)}/users")
        {
            Content = JsonContent.Create(new
            {
                username = handle,
                email,
                firstName,
                lastName,
                enabled = true,
                emailVerified = false,
                attributes = new Dictionary<string, string[]> { ["displayName"] = [displayName] },
                credentials = new[] { new { type = "password", value = password, temporary = false } },
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            await GetServiceTokenAsync(cancellationToken));

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new IdentityProviderException("Keycloak is unavailable.", exception);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                throw new IdentityConflictException("Keycloak user already exists.");
            }

            if (response.StatusCode != HttpStatusCode.Created)
            {
                throw await CreateProviderExceptionAsync("Could not create Keycloak user.", response, cancellationToken);
            }

            var idValue = response.Headers.Location?.Segments.LastOrDefault()?.Trim('/');
            if (!Guid.TryParse(idValue, out var userId))
            {
                throw new IdentityProviderException("Keycloak did not return the created user id.");
            }

            return userId;
        }
    }

    public async Task DeleteUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var response = await SendAdminAsync(HttpMethod.Delete, $"users/{userId:D}", null, cancellationToken);
        using (response)
        {
            if (response.StatusCode is not (HttpStatusCode.NoContent or HttpStatusCode.NotFound))
            {
                throw await CreateProviderExceptionAsync("Could not delete Keycloak user.", response, cancellationToken);
            }
        }
    }

    public async Task MarkEmailVerifiedAsync(Guid userId, CancellationToken cancellationToken)
    {
        var response = await SendAdminAsync(
            HttpMethod.Put,
            $"users/{userId:D}",
            JsonContent.Create(new { emailVerified = true }),
            cancellationToken);
        using (response)
        {
            if (response.StatusCode != HttpStatusCode.NoContent)
            {
                throw await CreateProviderExceptionAsync(
                    "Could not mark the Keycloak email as verified.",
                    response,
                    cancellationToken);
            }
        }
    }

    public Task<IdentityTokenSet> AuthenticateAsync(
        string email,
        string password,
        CancellationToken cancellationToken) =>
        RequestTokensAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["username"] = email,
                ["password"] = password,
                ["scope"] = "openid profile email",
            },
            cancellationToken);

    public Task<IdentityTokenSet> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken) =>
        RequestTokensAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = refreshToken,
            },
            cancellationToken);

    public async Task RevokeRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken)
    {
        using var content = CreateClientForm(
            new Dictionary<string, string> { ["refresh_token"] = refreshToken });
        using var response = await httpClient.PostAsync(TokenPath("logout"), content, cancellationToken);
        if (response.StatusCode is not (HttpStatusCode.NoContent or HttpStatusCode.OK))
        {
            throw await CreateProviderExceptionAsync("Could not revoke Keycloak session.", response, cancellationToken);
        }
    }

    private async Task<HttpResponseMessage> SendAdminAsync(
        HttpMethod method,
        string relativePath,
        HttpContent? content,
        CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(
            method,
            $"admin/realms/{Uri.EscapeDataString(options.Realm)}/{relativePath}")
        {
            Content = content,
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            await GetServiceTokenAsync(cancellationToken));

        try
        {
            return await httpClient.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new IdentityProviderException("Keycloak is unavailable.", exception);
        }
    }

    private async Task<string> GetServiceTokenAsync(CancellationToken cancellationToken)
    {
        using var content = CreateClientForm(
            new Dictionary<string, string> { ["grant_type"] = "client_credentials" });
        using var response = await httpClient.PostAsync(TokenPath("token"), content, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await CreateProviderExceptionAsync(
                "Could not authenticate the Account Service in Keycloak.",
                response,
                cancellationToken);
        }

        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(JsonOptions, cancellationToken);
        return token?.AccessToken ?? throw new IdentityProviderException("Keycloak returned an invalid token response.");
    }

    private async Task<IdentityTokenSet> RequestTokensAsync(
        Dictionary<string, string> values,
        CancellationToken cancellationToken)
    {
        using var content = CreateClientForm(values);
        HttpResponseMessage response;
        try
        {
            response = await httpClient.PostAsync(TokenPath("token"), content, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new IdentityProviderException("Keycloak is unavailable.", exception);
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized)
            {
                throw new IdentityAuthenticationException();
            }

            if (!response.IsSuccessStatusCode)
            {
                throw await CreateProviderExceptionAsync("Could not authenticate in Keycloak.", response, cancellationToken);
            }

            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(JsonOptions, cancellationToken)
                ?? throw new IdentityProviderException("Keycloak returned an invalid token response.");
            if (string.IsNullOrWhiteSpace(token.AccessToken) || string.IsNullOrWhiteSpace(token.RefreshToken))
            {
                throw new IdentityProviderException("Keycloak returned an incomplete token response.");
            }

            return new IdentityTokenSet(
                token.AccessToken,
                token.RefreshToken,
                token.ExpiresIn,
                token.RefreshExpiresIn,
                token.TokenType ?? "Bearer");
        }
    }

    private FormUrlEncodedContent CreateClientForm(Dictionary<string, string> values)
    {
        values["client_id"] = options.ClientId;
        values["client_secret"] = options.ClientSecret;
        return new FormUrlEncodedContent(values);
    }

    private string TokenPath(string endpoint) =>
        $"realms/{Uri.EscapeDataString(options.Realm)}/protocol/openid-connect/{endpoint}";

    private static (string FirstName, string LastName) SplitDisplayName(string displayName)
    {
        var parts = displayName.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => ("User", "User"),
            1 => (parts[0], parts[0]),
            _ => (parts[0], parts[1]),
        };
    }

    private static async Task<IdentityProviderException> CreateProviderExceptionAsync(
        string message,
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        var safeDetail = responseText.Length > 300 ? responseText[..300] : responseText;
        return new IdentityProviderException($"{message} Status {(int)response.StatusCode}: {safeDetail}");
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("refresh_token")] string RefreshToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn,
        [property: JsonPropertyName("refresh_expires_in")] int RefreshExpiresIn,
        [property: JsonPropertyName("token_type")] string? TokenType);
}
