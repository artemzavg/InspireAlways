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
var webOrigins = builder.Configuration.GetSection("Web:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:3001", "http://localhost:5173"];

builder.Services.AddHttpClient("account", client =>
{
    client.BaseAddress = new Uri($"{accountBaseUrl.TrimEnd('/')}/");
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
    await ForwardAccountAsync(context, clients.CreateClient("account")));

app.MapGet("/bff/v1/session", async (HttpContext context, IHttpClientFactory clients) =>
    await ForwardAccountAsync(context, clients.CreateClient("account")));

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

static async Task ForwardAccountAsync(HttpContext context, HttpClient client)
{
    var accessToken = context.Request.Cookies[SessionCookies.Access];
    if (string.IsNullOrWhiteSpace(accessToken))
    {
        accessToken = await TryRefreshAsync(context, client);
    }

    if (string.IsNullOrWhiteSpace(accessToken))
    {
        await WriteProblemAsync(context, 401, "Войдите в аккаунт.");
        return;
    }

    using var response = await GetAccountAsync(client, accessToken, context.RequestAborted);
    if (response.StatusCode == HttpStatusCode.Unauthorized)
    {
        accessToken = await TryRefreshAsync(context, client);
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            DeleteSessionCookies(context);
            await WriteProblemAsync(context, 401, "Сессия завершена. Войдите снова.");
            return;
        }

        using var retry = await GetAccountAsync(client, accessToken, context.RequestAborted);
        await CopyResponseAsync(context, retry);
        return;
    }

    await CopyResponseAsync(context, response);
}

static async Task<HttpResponseMessage> GetAccountAsync(
    HttpClient client,
    string accessToken,
    CancellationToken cancellationToken)
{
    var request = new HttpRequestMessage(HttpMethod.Get, "api/v1/accounts/me");
    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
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

internal sealed record BackendTokens(
    string AccessToken,
    string RefreshToken,
    int ExpiresIn,
    int RefreshExpiresIn,
    string TokenType);
