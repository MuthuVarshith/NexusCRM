using FluentValidation;

namespace NexusCRM.Application.Common;

public static class ValidationRules
{
    public static IRuleBuilderOptions<T, string> RequiredText<T>(this IRuleBuilder<T, string> rule, int max = 200) =>
        rule.NotEmpty().MaximumLength(max);

    public static IRuleBuilderOptions<T, string?> OptionalText<T>(this IRuleBuilder<T, string?> rule, int max = 200) =>
        rule.MaximumLength(max);

    public static IRuleBuilderOptions<T, string?> OptionalEmail<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(254)
            .Must(v => string.IsNullOrWhiteSpace(v) || IsEmail(v.Trim()))
            .WithMessage("Enter a valid email address.");

    public static IRuleBuilderOptions<T, string?> OptionalPhone<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(40)
            .Matches(@"^[0-9+()\-.\s/xext]*$").WithMessage("Enter a valid phone number.");

    /// <summary>Only http(s), because the value is rendered as a link.</summary>
    public static IRuleBuilderOptions<T, string?> OptionalUrl<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(300)
            .Must(v => string.IsNullOrWhiteSpace(v)
                || (Uri.TryCreate(v, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"))
            .WithMessage("Enter a full web address, starting with https://.");

    public static IRuleBuilderOptions<T, string> CurrencyCode<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Matches("^[A-Za-z]{3}$").WithMessage("Use a three-letter currency code, such as USD.");

    public static bool IsEmail(string value)
    {
        var at = value.IndexOf('@');
        return at > 0 && at == value.LastIndexOf('@') && value.IndexOf('.', at) > at + 1
            && !value.EndsWith('.') && !value.Any(char.IsWhiteSpace);
    }
}
