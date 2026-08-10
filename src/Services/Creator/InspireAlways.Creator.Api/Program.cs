using System.Security.Claims;
using System.Text.Json;
using InspireAlways.Creator.Api;
using InspireAlways.Creator.Application;
using InspireAlways.Creator.Infrastructure.Identity;
using InspireAlways.Creator.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddConsole();
    builder.Logging.AddDebug();
}

var connectionString = builder.Configuration.GetConnectionString("CreatorDb")
    ?? throw new InvalidOperationException("ConnectionStrings:CreatorDb is required.");
var keycloak = builder.Configuration.GetSection("Keycloak").Get<KeycloakOptions>()
    ?? throw new InvalidOperationException("The Keycloak configuration is required.");
if (string.IsNullOrWhiteSpace(keycloak.MembershipServiceClientId))
{
    throw new InvalidOperationException("Keycloak:MembershipServiceClientId is required.");
}

builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));
builder.Services.AddScoped<ICreatorRepository, PostgresCreatorRepository>();
builder.Services.AddScoped<CreatorUseCases>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(keycloak);
builder.Services
    .AddHttpClient("keycloak", client =>
    {
        client.BaseAddress = new Uri($"{keycloak.BaseUrl.TrimEnd('/')}/");
        client.Timeout = TimeSpan.FromSeconds(10);
    });
builder.Services.AddScoped<ICreatorRoleManager>(services => new KeycloakCreatorRoleManager(
    services.GetRequiredService<IHttpClientFactory>().CreateClient("keycloak"),
    keycloak));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = keycloak.Authority;
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            NameClaimType = "preferred_username",
            RoleClaimType = "roles",
            ValidateAudience = false,
            ValidateIssuer = true,
            ValidIssuer = keycloak.Authority,
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                AddRealmRoles(context.Principal);
                return Task.CompletedTask;
            },
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("creator", policy => policy.RequireRole(keycloak.CreatorRoleName));
    options.AddPolicy("membership-service", policy => policy
        .RequireAuthenticatedUser()
        .RequireClaim("azp", keycloak.MembershipServiceClientId)
        .RequireClaim("aud", keycloak.ClientId));
});
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

app.MapPost("/api/v1/creators/me/activate", async (
    ClaimsPrincipal principal,
    CreatorUseCases useCases,
    CancellationToken cancellationToken) =>
{
    if (!TryGetAccountId(principal, out var accountId))
    {
        return Results.Unauthorized();
    }

    return await EndpointErrors.ExecuteAsync(async () =>
    {
        var profile = await useCases.ActivateAsync(accountId, cancellationToken);
        return Results.Ok(CreatorActivationResponse.From(profile));
    });
}).RequireAuthorization();

app.MapGet("/api/v1/creators/me", async (
    ClaimsPrincipal principal,
    CreatorUseCases useCases,
    CancellationToken cancellationToken) =>
{
    if (!TryGetAccountId(principal, out var accountId))
    {
        return Results.Unauthorized();
    }

    return await EndpointErrors.ExecuteAsync(async () =>
    {
        var dashboard = await useCases.GetDashboardAsync(accountId, cancellationToken);
        return Results.Ok(CreatorDashboardResponse.From(dashboard));
    });
}).RequireAuthorization("creator");

app.MapPost("/api/v1/creators/me/tiers", async (
    CreateSubscriptionTierRequest request,
    ClaimsPrincipal principal,
    CreatorUseCases useCases,
    CancellationToken cancellationToken) =>
{
    if (!TryGetAccountId(principal, out var accountId))
    {
        return Results.Unauthorized();
    }

    return await EndpointErrors.ExecuteAsync(async () =>
    {
        var tier = await useCases.CreateTierAsync(
            accountId,
            new CreateSubscriptionTierCommand(
                request.Name,
                request.Description,
                request.MonthlyPriceMinor,
                request.Currency),
            cancellationToken);
        return Results.Created(
            $"/api/v1/creators/me/tiers/{tier.Id:D}",
            SubscriptionTierResponse.From(tier));
    });
}).RequireAuthorization("creator");

app.MapGet("/api/v1/creators/{creatorId:guid}", async (
    Guid creatorId,
    CreatorUseCases useCases,
    CancellationToken cancellationToken) =>
    await EndpointErrors.ExecuteAsync(async () =>
    {
        var dashboard = await useCases.GetPublicProfileAsync(creatorId, cancellationToken);
        return Results.Ok(PublicCreatorResponse.From(dashboard));
    })).AllowAnonymous();

app.MapGet("/internal/v1/tiers/{tierId:guid}/offer", async (
    Guid tierId,
    CreatorUseCases useCases,
    CancellationToken cancellationToken) =>
    await EndpointErrors.ExecuteAsync(async () =>
    {
        var offer = await useCases.GetPublishedOfferAsync(tierId, cancellationToken);
        return Results.Ok(TierOfferResponse.From(offer));
    })).RequireAuthorization("membership-service");

app.MapPost("/internal/v1/creators/{creatorId:guid}/active-memberships", async (
    Guid creatorId,
    ActiveMembershipProjectionRequest request,
    CreatorUseCases useCases,
    CancellationToken cancellationToken) =>
    await EndpointErrors.ExecuteAsync(async () =>
    {
        await useCases.RecordActiveMembershipAsync(
            creatorId,
            request.TierId,
            request.MembershipId,
            cancellationToken);
        return Results.NoContent();
    })).RequireAuthorization("membership-service");

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider
        .GetRequiredService<ICreatorRepository>()
        .InitializeAsync(CancellationToken.None);
}

await app.RunAsync();

static bool TryGetAccountId(ClaimsPrincipal principal, out Guid accountId) =>
    Guid.TryParse(principal.FindFirstValue("sub"), out accountId);

static void AddRealmRoles(ClaimsPrincipal? principal)
{
    if (principal?.Identity is not ClaimsIdentity identity)
    {
        return;
    }

    var realmAccess = principal.FindFirstValue("realm_access");
    if (string.IsNullOrWhiteSpace(realmAccess))
    {
        return;
    }

    try
    {
        using var document = JsonDocument.Parse(realmAccess);
        if (!document.RootElement.TryGetProperty("roles", out var roles)
            || roles.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var role in roles.EnumerateArray())
        {
            var value = role.GetString();
            if (!string.IsNullOrWhiteSpace(value) && !principal.HasClaim("roles", value))
            {
                identity.AddClaim(new Claim("roles", value));
            }
        }
    }
    catch (JsonException)
    {
        // Token validation succeeded; an invalid optional role projection simply grants no role.
    }
}

public partial class Program
{
}
