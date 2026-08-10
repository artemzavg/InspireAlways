using System.Security.Claims;
using InspireAlways.Account.Api;
using InspireAlways.Account.Application;
using InspireAlways.Account.Infrastructure.Identity;
using InspireAlways.Account.Infrastructure.Persistence;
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

var connectionString = builder.Configuration.GetConnectionString("AccountDb")
    ?? throw new InvalidOperationException("ConnectionStrings:AccountDb is required.");
var keycloak = builder.Configuration.GetSection("Keycloak").Get<KeycloakOptions>()
    ?? throw new InvalidOperationException("The Keycloak configuration is required.");
var authority = builder.Configuration["Keycloak:Authority"]
    ?? $"{keycloak.BaseUrl.TrimEnd('/')}/realms/{keycloak.Realm}";

builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));
builder.Services.AddScoped<IAccountRepository, PostgresAccountRepository>();
builder.Services.AddScoped<AccountUseCases>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(keycloak);
builder.Services.AddSingleton<IVerificationMessageSender, DevelopmentVerificationMessageSender>();
builder.Services
    .AddHttpClient("keycloak", client =>
    {
        client.BaseAddress = new Uri($"{keycloak.BaseUrl.TrimEnd('/')}/");
        client.Timeout = TimeSpan.FromSeconds(10);
    });
builder.Services.AddScoped<IIdentityProvider>(services => new KeycloakIdentityProvider(
    services.GetRequiredService<IHttpClientFactory>().CreateClient("keycloak"),
    keycloak));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = authority;
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            NameClaimType = "preferred_username",
            RoleClaimType = "roles",
            ValidateAudience = false,
            ValidateIssuer = true,
            ValidIssuer = authority,
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

app.MapPost("/api/v1/auth/register", async (
    RegisterRequest request,
    AccountUseCases useCases,
    CancellationToken cancellationToken) =>
{
    var validation = RequestValidation.Validate(request);
    if (validation is not null)
    {
        return Results.ValidationProblem(validation);
    }

    return await EndpointErrors.ExecuteAsync(async () =>
    {
        var result = await useCases.RegisterAsync(
            new RegisterAccountCommand(
                request.Email,
                request.Handle,
                request.DisplayName,
                request.Password,
                request.Locale ?? "ru-RU",
                request.TimeZone ?? "Europe/Moscow"),
            cancellationToken);
        return Results.Created(
            $"/api/v1/accounts/{result.AccountId:D}",
            new RegisterResponse(result.AccountId, result.VerificationExpiresAt));
    });
}).AllowAnonymous();

app.MapPost("/api/v1/auth/verify-email", async (
    VerifyEmailRequest request,
    AccountUseCases useCases,
    CancellationToken cancellationToken) =>
{
    var validation = RequestValidation.Validate(request);
    if (validation is not null)
    {
        return Results.ValidationProblem(validation);
    }

    return await EndpointErrors.ExecuteAsync(async () =>
    {
        var account = await useCases.VerifyEmailAsync(
            new VerifyEmailCommand(request.AccountId, request.Code),
            cancellationToken);
        return Results.Ok(AccountResponse.From(account));
    });
}).AllowAnonymous();

app.MapPost("/api/v1/auth/email-verification/resend", async (
    ResendVerificationRequest request,
    AccountUseCases useCases,
    CancellationToken cancellationToken) =>
{
    if (request.AccountId == Guid.Empty)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["accountId"] = ["Укажите идентификатор аккаунта."],
        });
    }

    return await EndpointErrors.ExecuteAsync(async () =>
    {
        var expiresAt = await useCases.ResendVerificationAsync(request.AccountId, cancellationToken);
        return Results.Accepted(value: new ResendVerificationResponse(expiresAt));
    });
}).AllowAnonymous();

app.MapPost("/api/v1/auth/login", async (
    LoginRequest request,
    AccountUseCases useCases,
    CancellationToken cancellationToken) =>
{
    var validation = RequestValidation.Validate(request);
    if (validation is not null)
    {
        return Results.ValidationProblem(validation);
    }

    return await EndpointErrors.ExecuteAsync(async () =>
    {
        var result = await useCases.LoginAsync(
            new LoginCommand(request.Email, request.Password),
            cancellationToken);
        return Results.Ok(new LoginResponse(AccountResponse.From(result.Account), result.Tokens));
    });
}).AllowAnonymous();

app.MapPost("/api/v1/auth/refresh", async (
    RefreshRequest request,
    AccountUseCases useCases,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.RefreshToken))
    {
        return Results.Unauthorized();
    }

    return await EndpointErrors.ExecuteAsync(async () =>
    {
        var tokens = await useCases.RefreshAsync(request.RefreshToken, cancellationToken);
        return Results.Ok(tokens);
    });
}).AllowAnonymous();

app.MapPost("/api/v1/auth/logout", async (
    RefreshRequest request,
    AccountUseCases useCases,
    CancellationToken cancellationToken) =>
{
    if (!string.IsNullOrWhiteSpace(request.RefreshToken))
    {
        return await EndpointErrors.ExecuteAsync(async () =>
        {
            await useCases.LogoutAsync(request.RefreshToken, cancellationToken);
            return Results.NoContent();
        });
    }

    return Results.NoContent();
}).AllowAnonymous();

app.MapGet("/api/v1/accounts/me", async (
    ClaimsPrincipal principal,
    AccountUseCases useCases,
    CancellationToken cancellationToken) =>
{
    if (!Guid.TryParse(principal.FindFirstValue("sub"), out var accountId))
    {
        return Results.Unauthorized();
    }

    return await EndpointErrors.ExecuteAsync(async () =>
    {
        var account = await useCases.GetAccountAsync(accountId, cancellationToken);
        return Results.Ok(AccountResponse.From(account));
    });
}).RequireAuthorization();

app.MapGet("/api/v1/accounts/{accountId:guid}/public", async (
    Guid accountId,
    AccountUseCases useCases,
    CancellationToken cancellationToken) =>
    await EndpointErrors.ExecuteAsync(async () =>
    {
        var account = await useCases.GetAccountAsync(accountId, cancellationToken);
        return account.Status == InspireAlways.Account.Domain.AccountStatus.Active
            ? Results.Ok(PublicAccountResponse.From(account))
            : Results.NotFound();
    })).AllowAnonymous();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider
        .GetRequiredService<IAccountRepository>()
        .InitializeAsync(CancellationToken.None);
}

await app.RunAsync();

public partial class Program
{
}
