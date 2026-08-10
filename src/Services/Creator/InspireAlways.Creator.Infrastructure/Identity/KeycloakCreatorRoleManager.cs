using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using InspireAlways.Creator.Application;

namespace InspireAlways.Creator.Infrastructure.Identity;

public sealed class KeycloakCreatorRoleManager(HttpClient httpClient, KeycloakOptions options)
    : ICreatorRoleManager
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task AssignCreatorRoleAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var rolePath = $"roles/{Uri.EscapeDataString(options.CreatorRoleName)}";
        using var roleResponse = await SendAdminAsync(HttpMethod.Get, rolePath, null, cancellationToken);
        if (roleResponse.StatusCode == HttpStatusCode.NotFound)
        {
            throw new CreatorIdentityProviderException(
                $"Keycloak role '{options.CreatorRoleName}' does not exist.");
        }

        if (!roleResponse.IsSuccessStatusCode)
        {
            throw await CreateProviderExceptionAsync(
                "Could not read the creator role from Keycloak.",
                roleResponse,
                cancellationToken);
        }

        var role = await roleResponse.Content.ReadFromJsonAsync<RoleRepresentation>(
            JsonOptions,
            cancellationToken)
            ?? throw new CreatorIdentityProviderException("Keycloak returned an invalid role response.");

        var mappingPath = $"users/{accountId:D}/role-mappings/realm";
        using var mappingResponse = await SendAdminAsync(
            HttpMethod.Post,
            mappingPath,
            JsonContent.Create(new[] { role }, options: JsonOptions),
            cancellationToken);
        if (mappingResponse.StatusCode == HttpStatusCode.NotFound)
        {
            throw new CreatorIdentityProviderException("The specified Keycloak profile does not exist.");
        }

        if (mappingResponse.StatusCode != HttpStatusCode.NoContent)
        {
            throw await CreateProviderExceptionAsync(
                "Could not assign the creator role in Keycloak.",
                mappingResponse,
                cancellationToken);
        }
    }

    private async Task<HttpResponseMessage> SendAdminAsync(
        HttpMethod method,
        string relativePath,
        HttpContent? content,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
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
            throw new CreatorIdentityProviderException("Keycloak is unavailable.", exception);
        }
    }

    private async Task<string> GetServiceTokenAsync(CancellationToken cancellationToken)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = options.ClientId,
            ["client_secret"] = options.ClientSecret,
        });

        HttpResponseMessage response;
        try
        {
            response = await httpClient.PostAsync(
                $"realms/{Uri.EscapeDataString(options.Realm)}/protocol/openid-connect/token",
                content,
                cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new CreatorIdentityProviderException("Keycloak is unavailable.", exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw await CreateProviderExceptionAsync(
                    "Could not authenticate the Creator Service in Keycloak.",
                    response,
                    cancellationToken);
            }

            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(
                JsonOptions,
                cancellationToken);
            return !string.IsNullOrWhiteSpace(token?.AccessToken)
                ? token.AccessToken
                : throw new CreatorIdentityProviderException("Keycloak returned an invalid token response.");
        }
    }

    private static async Task<CreatorIdentityProviderException> CreateProviderExceptionAsync(
        string message,
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        var safeDetail = responseText.Length > 300 ? responseText[..300] : responseText;
        return new CreatorIdentityProviderException(
            $"{message} Status {(int)response.StatusCode}: {safeDetail}");
    }

    private sealed record RoleRepresentation(string Id, string Name);

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken);
}
