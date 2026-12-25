namespace NexusCRM.Application.Common;

public class NotFoundException(string what) : Exception($"{what} was not found.");

public class ForbiddenException(string message = "You don't have permission to do this.") : Exception(message);

public class ConflictException(string message, string code = "conflict", object? details = null) : Exception(message)
{
    /// <summary>Stable identifier the client can branch on.</summary>
    public string Code { get; } = code;
    public object? Details { get; } = details;
}
