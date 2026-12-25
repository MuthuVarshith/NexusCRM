using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Auth;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Common;
using Npgsql;

namespace NexusCRM.API.Middleware;

/// <summary>
/// Maps every exception to a ProblemDetails response. Only messages written for users are passed on; anything
/// unexpected is logged in full and answered with a general message and the correlation id.
/// </summary>
public class ApiExceptionHandler(IProblemDetailsService problems, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        var problem = Describe(exception);
        if (problem.Status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);

        context.Response.StatusCode = problem.Status!.Value;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem });
    }

    private static ProblemDetails Describe(Exception exception) => exception switch
    {
        ValidationException e => new ValidationProblemDetails(e.Errors
            .GroupBy(f => CamelCase(f.PropertyName)).ToDictionary(g => g.Key, g => g.Select(f => f.ErrorMessage).ToArray()))
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Check the highlighted fields."
        },
        BadHttpRequestException e => Problem(e.StatusCode, "The request could not be read."),
        AuthenticationFailedException e => Problem(StatusCodes.Status401Unauthorized, e.Message),
        ForbiddenException e => Problem(StatusCodes.Status403Forbidden, e.Message),
        NotFoundException e => Problem(StatusCodes.Status404NotFound, e.Message),
        ConflictException e => Problem(StatusCodes.Status409Conflict, e.Message, e.Code, e.Details),
        DomainException e => Problem(StatusCodes.Status422UnprocessableEntity, e.Message),
        DbUpdateConcurrencyException => Problem(StatusCodes.Status409Conflict,
            "Someone else changed this record while you were editing. Reload to see the latest version.", "stale"),
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
            Problem(StatusCodes.Status409Conflict, "A record with the same details already exists.", "duplicate"),
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } =>
            Problem(StatusCodes.Status409Conflict, "A linked record no longer exists.", "missing-link"),
        _ => Problem(StatusCodes.Status500InternalServerError, "Something went wrong on our side. Try again in a moment.")
    };

    private static ProblemDetails Problem(int status, string title, string? code = null, object? details = null)
    {
        var problem = new ProblemDetails { Status = status, Title = title };
        if (code is not null) problem.Extensions["code"] = code;
        if (details is not null) problem.Extensions["details"] = details;
        return problem;
    }

    internal static string CamelCase(string path) =>
        string.Join('.', path.Split('.').Select(p => p.Length == 0 ? p : char.ToLowerInvariant(p[0]) + p[1..]));
}
