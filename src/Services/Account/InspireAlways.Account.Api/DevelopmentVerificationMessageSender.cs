using InspireAlways.Account.Application;
using InspireAlways.Account.Domain;

namespace InspireAlways.Account.Api;

public sealed class DevelopmentVerificationMessageSender(
    ILogger<DevelopmentVerificationMessageSender> logger,
    IConfiguration configuration) : IVerificationMessageSender
{
    public Task SendAsync(
        AccountProfile account,
        string code,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken)
    {
        var webBaseUrl = (configuration["Web:BaseUrl"] ?? "http://localhost:3001").TrimEnd('/');
        var link = $"{webBaseUrl}/verify-email?accountId={account.Id:D}&code={code}";
        logger.LogWarning(
            "LOCAL EMAIL VERIFICATION for account {AccountId}: code {VerificationCode}; link {VerificationLink}; expires at {ExpiresAt}",
            account.Id,
            code,
            link,
            expiresAt);
        return Task.CompletedTask;
    }
}
