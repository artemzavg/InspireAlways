using InspireAlways.Account.Application;

namespace InspireAlways.Account.Api;

public static class EndpointErrors
{
    public static async Task<IResult> ExecuteAsync(Func<Task<IResult>> action)
    {
        try
        {
            return await action();
        }
        catch (AccountConflictException exception)
        {
            return Problem(409, "account_conflict", "Не удалось создать аккаунт", exception.Message);
        }
        catch (AccountNotFoundException)
        {
            return Problem(404, "account_not_found", "Аккаунт не найден", "Проверьте идентификатор аккаунта.");
        }
        catch (Exception exception) when (exception is InvalidCredentialsException or IdentityAuthenticationException)
        {
            return Problem(401, "invalid_credentials", "Не удалось войти", "Неверный email или пароль.");
        }
        catch (EmailNotVerifiedException exception)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Подтвердите email",
                detail: "До входа в аккаунт необходимо подтвердить email.",
                type: "urn:inspire-always:error:email_not_verified",
                extensions: new Dictionary<string, object?> { ["accountId"] = exception.AccountId });
        }
        catch (AccountUnavailableException)
        {
            return Problem(403, "account_unavailable", "Аккаунт недоступен", "Вход для этого аккаунта ограничен.");
        }
        catch (InvalidVerificationCodeException)
        {
            return Problem(400, "invalid_verification_code", "Неверный код", "Проверьте код подтверждения.");
        }
        catch (VerificationCodeExpiredException)
        {
            return Problem(410, "verification_code_expired", "Код устарел", "Запросите новый код подтверждения.");
        }
        catch (VerificationRateLimitedException)
        {
            return Problem(429, "verification_rate_limited", "Слишком много попыток", "Подождите перед повторной попыткой или запросите новый код.");
        }
        catch (IdentityProviderException)
        {
            return Problem(503, "identity_provider_unavailable", "Сервис входа временно недоступен", "Попробуйте ещё раз позднее.");
        }
    }

    private static IResult Problem(int status, string code, string title, string detail) =>
        Results.Problem(
            statusCode: status,
            title: title,
            detail: detail,
            type: $"urn:inspire-always:error:{code}");
}
