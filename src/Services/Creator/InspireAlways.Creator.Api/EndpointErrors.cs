using InspireAlways.Creator.Application;

namespace InspireAlways.Creator.Api;

public static class EndpointErrors
{
    public static async Task<IResult> ExecuteAsync(Func<Task<IResult>> action)
    {
        try
        {
            return await action();
        }
        catch (CreatorNotFoundException)
        {
            return Problem(
                StatusCodes.Status404NotFound,
                "creator_not_found",
                "Профиль автора не найден",
                "Сначала переведите профиль в режим автора.");
        }
        catch (TierNotFoundException)
        {
            return Problem(
                StatusCodes.Status404NotFound,
                "tier_not_found",
                "Уровень подписки не найден",
                "Уровень удалён, архивирован или пока недоступен.");
        }
        catch (CreatorValidationException exception)
        {
            return Results.ValidationProblem(exception.Errors);
        }
        catch (CreatorIdentityProviderException)
        {
            return Problem(
                StatusCodes.Status503ServiceUnavailable,
                "identity_provider_unavailable",
                "Сервис авторизации временно недоступен",
                "Режим автора не был активирован полностью. Повторите попытку позднее.");
        }
        catch (CreatorPersistenceException)
        {
            return Problem(
                StatusCodes.Status503ServiceUnavailable,
                "creator_storage_unavailable",
                "Данные автора временно недоступны",
                "Повторите попытку позднее.");
        }
    }

    private static IResult Problem(int status, string code, string title, string detail) =>
        Results.Problem(
            statusCode: status,
            title: title,
            detail: detail,
            type: $"urn:inspire-always:error:{code}");
}
