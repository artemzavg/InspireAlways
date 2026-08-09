using System.Net.Mail;
using System.Text.RegularExpressions;

namespace InspireAlways.Account.Api;

public static partial class RequestValidation
{
    public static Dictionary<string, string[]>? Validate(RegisterRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        var email = request.Email?.Trim() ?? string.Empty;
        var handle = request.Handle?.Trim().TrimStart('@') ?? string.Empty;
        var displayName = request.DisplayName?.Trim() ?? string.Empty;
        var password = request.Password ?? string.Empty;

        if (!MailAddress.TryCreate(email, out var address)
            || !string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase)
            || email.Length > 254)
        {
            errors["email"] = ["Введите корректный email."];
        }

        if (!HandlePattern().IsMatch(handle))
        {
            errors["handle"] = ["Имя пользователя должно содержать 3–30 латинских букв, цифр, точек или подчёркиваний."];
        }

        if (displayName.Length is < 2 or > 80)
        {
            errors["displayName"] = ["Имя должно содержать от 2 до 80 символов."];
        }

        if (password.Length is < 10 or > 128
            || !password.Any(char.IsUpper)
            || !password.Any(char.IsLower)
            || !password.Any(char.IsDigit))
        {
            errors["password"] = ["Пароль должен содержать 10–128 символов, строчную и заглавную буквы и цифру."];
        }

        if (request.Locale is { Length: > 0 } locale && !LocalePattern().IsMatch(locale))
        {
            errors["locale"] = ["Локаль должна иметь формат ru или ru-RU."];
        }

        if (request.TimeZone is { Length: > 64 })
        {
            errors["timeZone"] = ["Название часового пояса слишком длинное."];
        }

        return errors.Count == 0 ? null : errors;
    }

    public static Dictionary<string, string[]>? Validate(VerifyEmailRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.AccountId == Guid.Empty)
        {
            errors["accountId"] = ["Укажите идентификатор аккаунта."];
        }

        if (!VerificationCodePattern().IsMatch(request.Code ?? string.Empty))
        {
            errors["code"] = ["Код должен состоять из шести цифр."];
        }

        return errors.Count == 0 ? null : errors;
    }

    public static Dictionary<string, string[]>? Validate(LoginRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        var email = request.Email?.Trim() ?? string.Empty;
        if (!MailAddress.TryCreate(email, out var address)
            || !string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase)
            || email.Length > 254)
        {
            errors["email"] = ["Введите корректный email."];
        }

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length > 128)
        {
            errors["password"] = ["Введите пароль."];
        }

        return errors.Count == 0 ? null : errors;
    }

    [GeneratedRegex("^[a-zA-Z0-9._]{3,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex HandlePattern();

    [GeneratedRegex("^[a-z]{2}(?:-[A-Z]{2})?$", RegexOptions.CultureInvariant)]
    private static partial Regex LocalePattern();

    [GeneratedRegex("^[0-9]{6}$", RegexOptions.CultureInvariant)]
    private static partial Regex VerificationCodePattern();
}
