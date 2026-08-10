namespace InspireAlways.Creator.Infrastructure.Identity;

public sealed class KeycloakOptions
{
    public string BaseUrl { get; init; } = "http://localhost:8080";

    public string Realm { get; init; } = "inspire-always";

    public string Authority { get; init; } = "http://localhost:8080/realms/inspire-always";

    public string ClientId { get; init; } = "creator-service";

    public string ClientSecret { get; init; } = string.Empty;

    public string CreatorRoleName { get; init; } = "creator";

    public string MembershipServiceClientId { get; init; } = "membership-service";
}
