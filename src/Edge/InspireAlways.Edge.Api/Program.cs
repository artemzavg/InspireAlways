using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddConsole();
    builder.Logging.AddDebug();
}

var accountBaseUrl = builder.Configuration["AccountService:BaseUrl"] ?? "http://localhost:5101";
var creatorBaseUrl = builder.Configuration["CreatorService:BaseUrl"] ?? "http://localhost:5102";
var membershipBaseUrl = builder.Configuration["MembershipService:BaseUrl"] ?? "http://localhost:5103";
var webOrigins = builder.Configuration.GetSection("Web:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:3001", "http://localhost:5173"];

builder.Services.AddHttpClient("account", client =>
{
    client.BaseAddress = new Uri($"{accountBaseUrl.TrimEnd('/')}/");
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddHttpClient("creator", client =>
{
    client.BaseAddress = new Uri($"{creatorBaseUrl.TrimEnd('/')}/");
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddHttpClient("membership", client =>
{
    client.BaseAddress = new Uri($"{membershipBaseUrl.TrimEnd('/')}/");
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddCors(options => options.AddPolicy("web", policy => policy
    .WithOrigins(webOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseCors("web");

app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

app.MapPost("/bff/v1/auth/register", async (HttpContext context, IHttpClientFactory clients) =>
    await ForwardBodyAsync(context, clients.CreateClient("account"), "api/v1/auth/register"));

app.MapPost("/bff/v1/auth/verify-email", async (HttpContext context, IHttpClientFactory clients) =>
    await ForwardBodyAsync(context, clients.CreateClient("account"), "api/v1/auth/verify-email"));

app.MapPost("/bff/v1/auth/email-verification/resend", async (HttpContext context, IHttpClientFactory clients) =>
    await ForwardBodyAsync(context, clients.CreateClient("account"), "api/v1/auth/email-verification/resend"));

app.MapPost("/bff/v1/auth/login", async (HttpContext context, IHttpClientFactory clients) =>
{
    var client = clients.CreateClient("account");
    using var request = CreateBodyRequest(context, HttpMethod.Post, "api/v1/auth/login");
    using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, context.RequestAborted);
    if (!response.IsSuccessStatusCode)
    {
        await CopyResponseAsync(context, response);
        return;
    }

    var login = await response.Content.ReadFromJsonAsync<BackendLoginResponse>(cancellationToken: context.RequestAborted);
    if (login is null)
    {
        await WriteProblemAsync(context, 502, "Account Service вернул некорректный ответ.");
        return;
    }

    SetSessionCookies(context, login.Tokens);
    await Results.Ok(new { login.Account }).ExecuteAsync(context);
});

app.MapPost("/bff/v1/auth/logout", async (HttpContext context, IHttpClientFactory clients) =>
{
    var refreshToken = context.Request.Cookies[SessionCookies.Refresh];
    DeleteSessionCookies(context);

    if (!string.IsNullOrWhiteSpace(refreshToken))
    {
        using var response = await clients.CreateClient("account").PostAsJsonAsync(
            "api/v1/auth/logout",
            new { refreshToken },
            context.RequestAborted);
    }

    context.Response.StatusCode = StatusCodes.Status204NoContent;
});

app.MapGet("/bff/v1/account", async (HttpContext context, IHttpClientFactory clients) =>
    await ForwardAuthorizedAsync(
        context,
        clients.CreateClient("account"),
        clients.CreateClient("account"),
        HttpMethod.Get,
        "api/v1/accounts/me"));

app.MapGet("/bff/v1/session", async (HttpContext context, IHttpClientFactory clients) =>
    await ForwardAuthorizedAsync(
        context,
        clients.CreateClient("account"),
        clients.CreateClient("account"),
        HttpMethod.Get,
        "api/v1/accounts/me"));

app.MapPost("/bff/v1/creators/me/activate", async (HttpContext context, IHttpClientFactory clients) =>
    await ForwardAuthorizedAsync(
        context,
        clients.CreateClient("creator"),
        clients.CreateClient("account"),
        HttpMethod.Post,
        "api/v1/creators/me/activate",
        refreshSessionAfterSuccess: true));

app.MapGet("/bff/v1/creators/me", async (HttpContext context, IHttpClientFactory clients) =>
    await ForwardAuthorizedAsync(
        context,
        clients.CreateClient("creator"),
        clients.CreateClient("account"),
        HttpMethod.Get,
        "api/v1/creators/me"));

app.MapPost("/bff/v1/creators/me/tiers", async (HttpContext context, IHttpClientFactory clients) =>
    await ForwardAuthorizedAsync(
        context,
        clients.CreateClient("creator"),
        clients.CreateClient("account"),
        HttpMethod.Post,
        "api/v1/creators/me/tiers",
        includeRequestBody: true));

app.MapGet("/bff/v1/creators/{creatorId:guid}", async (
    Guid creatorId,
    HttpContext context,
    IHttpClientFactory clients) =>
{
    var accountClient = clients.CreateClient("account");
    var creatorClient = clients.CreateClient("creator");
    var accountTask = accountClient.GetAsync(
        $"api/v1/accounts/{creatorId:D}/public",
        HttpCompletionOption.ResponseHeadersRead,
        context.RequestAborted);
    var creatorTask = creatorClient.GetAsync(
        $"api/v1/creators/{creatorId:D}",
        HttpCompletionOption.ResponseHeadersRead,
        context.RequestAborted);

    await Task.WhenAll(accountTask, creatorTask);
    using var accountResponse = await accountTask;
    using var creatorResponse = await creatorTask;
    if (!creatorResponse.IsSuccessStatusCode)
    {
        await CopyResponseAsync(context, creatorResponse);
        return;
    }

    if (!accountResponse.IsSuccessStatusCode)
    {
        await CopyResponseAsync(context, accountResponse);
        return;
    }

    var account = await accountResponse.Content.ReadFromJsonAsync<BackendPublicAccount>(
        cancellationToken: context.RequestAborted);
    var creator = await creatorResponse.Content.ReadFromJsonAsync<BackendPublicCreator>(
        cancellationToken: context.RequestAborted);
    if (account is null || creator is null)
    {
        await WriteProblemAsync(context, 502, "Сервисы профиля вернули некорректный ответ.");
        return;
    }

    await Results.Ok(new
    {
        creatorId = creator.CreatorId,
        account.DisplayName,
        account.Handle,
        account.CreatedAt,
        creator.Statistics,
        creator.Tiers,
    }).ExecuteAsync(context);
});

app.MapPost("/bff/v1/memberships", async (HttpContext context, IHttpClientFactory clients) =>
    await ForwardAuthorizedAsync(
        context,
        clients.CreateClient("membership"),
        clients.CreateClient("account"),
        HttpMethod.Post,
        "api/v1/memberships",
        includeRequestBody: true));

await app.RunAsync();

static async Task ForwardBodyAsync(HttpContext context, HttpClient client, string path)
{
    using var request = CreateBodyRequest(context, HttpMethod.Post, path);
    using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, context.RequestAborted);
    await CopyResponseAsync(context, response);
}

static HttpRequestMessage CreateBodyRequest(HttpContext context, HttpMethod method, string path)
{
    var request = new HttpRequestMessage(method, path)
    {
        Content = new StreamContent(context.Request.Body),
    };

    if (!string.IsNullOrWhiteSpace(context.Request.ContentType))
    {
        request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(context.Request.ContentType);
    }

    return request;
}

static async Task ForwardAuthorizedAsync(
    HttpContext context,
    HttpClient targetClient,
    HttpClient accountClient,
    HttpMethod method,
    string path,
    bool refreshSessionAfterSuccess = false,
    bool includeRequestBody = false)
{
    byte[]? requestBody = null;
    if (includeRequestBody)
    {
        await using var buffer = new MemoryStream();
        await context.Request.Body.CopyToAsync(buffer, context.RequestAborted);
        requestBody = buffer.ToArray();
    }

    var accessToken = context.Request.Cookies[SessionCookies.Access];
    if (string.IsNullOrWhiteSpace(accessToken))
    {
        accessToken = await TryRefreshAsync(context, accountClient);
    }

    if (string.IsNullOrWhiteSpace(accessToken))
    {
        await WriteProblemAsync(context, 401, "Войдите в аккаунт.");
        return;
    }

    using var response = await SendAuthorizedAsync(
        targetClient,
        method,
        path,
        accessToken,
        requestBody,
        context.Request.ContentType,
        context.RequestAborted);
    if (response.StatusCode == HttpStatusCode.Unauthorized)
    {
        accessToken = await TryRefreshAsync(context, accountClient);
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            DeleteSessionCookies(context);
            await WriteProblemAsync(context, 401, "Сессия завершена. Войдите снова.");
            return;
        }

        using var retry = await SendAuthorizedAsync(
            targetClient,
            method,
            path,
            accessToken,
            requestBody,
            context.Request.ContentType,
            context.RequestAborted);
        if (refreshSessionAfterSuccess && retry.IsSuccessStatusCode)
        {
            if (await TryRefreshAsync(context, accountClient) is null)
            {
                DeleteAccessCookie(context);
            }
        }

        await CopyResponseAsync(context, retry);
        return;
    }

    if (refreshSessionAfterSuccess && response.IsSuccessStatusCode)
    {
        // The creator role is added after the access token was issued. Refresh immediately so
        // subsequent role-protected requests use the new Keycloak authorization state.
        if (await TryRefreshAsync(context, accountClient) is null)
        {
            // Do not keep serving a valid but stale token without the newly assigned role. The
            // refresh cookie remains, so the next BFF request can retry session renewal.
            DeleteAccessCookie(context);
        }
    }

    await CopyResponseAsync(context, response);
}

static async Task<HttpResponseMessage> SendAuthorizedAsync(
    HttpClient client,
    HttpMethod method,
    string path,
    string accessToken,
    byte[]? requestBody,
    string? contentType,
    CancellationToken cancellationToken)
{
    using var request = new HttpRequestMessage(method, path);
    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
    if (requestBody is not null)
    {
        request.Content = new ByteArrayContent(requestBody);
        if (!string.IsNullOrWhiteSpace(contentType))
        {
            request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        }
    }

    return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
}

static async Task<string?> TryRefreshAsync(HttpContext context, HttpClient client)
{
    var refreshToken = context.Request.Cookies[SessionCookies.Refresh];
    if (string.IsNullOrWhiteSpace(refreshToken))
    {
        return null;
    }

    using var response = await client.PostAsJsonAsync(
        "api/v1/auth/refresh",
        new { refreshToken },
        context.RequestAborted);
    if (!response.IsSuccessStatusCode)
    {
        return null;
    }

    var tokens = await response.Content.ReadFromJsonAsync<BackendTokens>(cancellationToken: context.RequestAborted);
    if (tokens is null || string.IsNullOrWhiteSpace(tokens.AccessToken))
    {
        return null;
    }

    SetSessionCookies(context, tokens);
    return tokens.AccessToken;
}

static void SetSessionCookies(HttpContext context, BackendTokens tokens)
{
    var secure = !context.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment();
    var common = new CookieOptions
    {
        HttpOnly = true,
        Secure = secure,
        SameSite = SameSiteMode.Lax,
        Path = "/bff/v1",
        IsEssential = true,
    };

    context.Response.Cookies.Append(
        SessionCookies.Access,
        tokens.AccessToken,
        CloneCookie(common, TimeSpan.FromSeconds(Math.Max(1, tokens.ExpiresIn))));
    context.Response.Cookies.Append(
        SessionCookies.Refresh,
        tokens.RefreshToken,
        CloneCookie(common, TimeSpan.FromSeconds(Math.Max(1, tokens.RefreshExpiresIn))));
}

static CookieOptions CloneCookie(CookieOptions source, TimeSpan maxAge) => new()
{
    HttpOnly = source.HttpOnly,
    Secure = source.Secure,
    SameSite = source.SameSite,
    Path = source.Path,
    IsEssential = source.IsEssential,
    MaxAge = maxAge,
};

static void DeleteSessionCookies(HttpContext context)
{
    var options = new CookieOptions { Path = "/bff/v1" };
    context.Response.Cookies.Delete(SessionCookies.Access, options);
    context.Response.Cookies.Delete(SessionCookies.Refresh, options);
}

static void DeleteAccessCookie(HttpContext context) =>
    context.Response.Cookies.Delete(
        SessionCookies.Access,
        new CookieOptions { Path = "/bff/v1" });

static async Task CopyResponseAsync(HttpContext context, HttpResponseMessage source)
{
    context.Response.StatusCode = (int)source.StatusCode;
    if (source.Content.Headers.ContentType is not null)
    {
        context.Response.ContentType = source.Content.Headers.ContentType.ToString();
    }

    await source.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
}

static Task WriteProblemAsync(HttpContext context, int status, string detail) =>
    Results.Problem(
        statusCode: status,
        title: status == 401 ? "Требуется вход" : "Ошибка BFF",
        detail: detail).ExecuteAsync(context);

public partial class Program
{
}

internal static class SessionCookies
{
    public const string Access = "ia_access";
    public const string Refresh = "ia_refresh";
}

internal sealed record BackendLoginResponse(JsonElement Account, BackendTokens Tokens);

internal sealed record BackendPublicAccount(
    Guid Id,
    string Handle,
    string DisplayName,
    DateTimeOffset CreatedAt);

internal sealed record BackendPublicCreator(
    Guid CreatorId,
    JsonElement Statistics,
    JsonElement Tiers);

internal sealed record BackendTokens(
    string AccessToken,
    string RefreshToken,
    int ExpiresIn,
    int RefreshExpiresIn,
    string TokenType);
