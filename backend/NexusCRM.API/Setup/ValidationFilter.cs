using FluentValidation;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace NexusCRM.API.Setup;

/// <summary>
/// Validates every request body before the action runs. A body type without a validator is an error rather than a
/// silent gap; a test checks the same for all endpoints.
/// </summary>
public class ValidationFilter(IServiceProvider services) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var parameter in context.ActionDescriptor.Parameters.OfType<ControllerParameterDescriptor>())
        {
            if (parameter.BindingInfo?.BindingSource != BindingSource.Body) continue;
            if (!context.ActionArguments.TryGetValue(parameter.Name, out var body) || body is null) continue;

            var validator = (IValidator)services.GetRequiredService(typeof(IValidator<>).MakeGenericType(parameter.ParameterType));
            var result = await validator.ValidateAsync(new ValidationContext<object>(body), context.HttpContext.RequestAborted);
            if (!result.IsValid) throw new ValidationException(result.Errors);
        }
        await next();
    }
}
