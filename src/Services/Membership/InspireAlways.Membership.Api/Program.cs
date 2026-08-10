using System.Security.Claims;
using InspireAlways.Membership.Api;
using InspireAlways.Membership.Application;
using InspireAlways.Membership.Infrastructure.Creator;
using InspireAlways.Membership.Infrastructure.Identity;
using InspireAlways.Membership.Infrastructure.Persistence;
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

var connectionString = builder.Configuration.GetConnectionString("MembershipDb")
    ?? throw new InvalidOperationException("ConnectionStrings:MembershipDb is required.");
var keycloak = builder.Configuration.GetSection("Keycloak").Get<KeycloakServiceAccountOptions>()
    ?? throw new InvalidOperationException("Keycloak configuration is required.");
var creatorCatalog = builder.Configuration.GetSection("CreatorService").Get<CreatorCatalogOptions>()
    ?? throw new InvalidOperationException("CreatorService configuration is required.");
if (!Uri.TryCreate(creatorCatalog.BaseUrl, UriKind.Absolute, out _))
{
    throw new InvalidOperationException("CreatorService:BaseUrl must be an absolute URL.");
}

if (!Uri.TryCreate(keycloak.Authority, UriKind.Absolute, out _))
{
    throw new InvalidOperationException("Keycloak:Authority must be an absolute URL.");
}

if (string.IsNullOrWhiteSpace(keycloak.ClientId) || string.IsNullOrWhiteSpace(keycloak.ClientSecret))
{
    throw new InvalidOperationException("Keycloak service client credentials are required.");
}

builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));
builder.Services.AddScoped<IMembershipRepository, PostgresMembershipRepository>();
builder.Services.AddScoped<MembershipUseCases>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(creatorCatalog);
builder.Services.AddSingleton(keycloak);
builder.Services.AddHttpClient("creator", client =>
{
    client.BaseAddress = new Uri($"{creatorCatalog.BaseUrl.TrimEnd('/')}/");
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddHttpClient("keycloak-service-account", client =>
{
    client.BaseAddress = new Uri($"{keycloak.Authority.TrimEnd('/')}/");
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddSingleton<IServiceTokenProvider>(services => new KeycloakServiceTokenProvider(
    services.GetRequiredService<IHttpClientFactory>().CreateClient("keycloak-service-account"),
    keycloak,
    services.GetRequiredService<TimeProvider>()));
builder.Services.AddScoped<ICreatorCatalog>(services => new CreatorCatalogClient(
    services.GetRequiredService<IHttpClientFactory>().CreateClient("creator"),
    services.GetRequiredService<IServiceTokenProvider>()));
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
            ValidateAudience = false,
            ValidateIssuer = true,
            ValidIssuer = keycloak.Authority,
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

app.MapPost("/api/v1/memberships", async (
    StartMembershipRequest request,
    ClaimsPrincipal principal,
    MembershipUseCases useCases,
    CancellationToken cancellationToken) =>
{
    if (!Guid.TryParse(principal.FindFirstValue("sub"), out var subscriberId))
    {
        return Results.Unauthorized();
    }

    if (request.TierId == Guid.Empty)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["tierId"] = ["Укажите уровень подписки."],
        });
    }

    return await EndpointErrors.ExecuteAsync(async () =>
    {
        var result = await useCases.StartAsync(subscriberId, request.TierId, cancellationToken);
        var response = MembershipResponse.From(result);
        return result.Created
            ? Results.Created($"/api/v1/memberships/{response.Id:D}", response)
            : Results.Ok(response);
    });
}).RequireAuthorization();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider
        .GetRequiredService<IMembershipRepository>()
        .InitializeAsync(CancellationToken.None);
}

await app.RunAsync();

public partial class Program
{
}
