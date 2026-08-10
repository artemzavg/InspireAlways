using InspireAlways.Membership.Application;

namespace InspireAlways.Membership.Api;

public static class EndpointErrors
{
    public static async Task<IResult> ExecuteAsync(Func<Task<IResult>> action)
    {
        try
        {
            return await action();
        }
        catch (MembershipTierNotFoundException)
        {
            return Problem(
                StatusCodes.Status404NotFound,
                "tier_not_found",
                "Уровень подписки недоступен",
                "Автор удалил или скрыл этот уровень подписки.");
        }
        catch (SelfMembershipException)
        {
            return Problem(
                StatusCodes.Status409Conflict,
                "self_membership",
                "Нельзя подписаться на себя",
                "Выберите уровень подписки другого автора.");
        }
        catch (ExistingMembershipException)
        {
            return Problem(
                StatusCodes.Status409Conflict,
                "membership_already_exists",
                "Подписка на автора уже существует",
                "Отмените или измените текущую подписку перед выбором другого уровня.");
        }
        catch (MembershipPersistenceException)
        {
            return Problem(
                StatusCodes.Status503ServiceUnavailable,
                "membership_storage_unavailable",
                "Подписки временно недоступны",
                "Повторите попытку позднее.");
        }
        catch (MembershipIntegrationException)
        {
            return Problem(
                StatusCodes.Status503ServiceUnavailable,
                "creator_catalog_unavailable",
                "Не удалось проверить уровень подписки",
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
