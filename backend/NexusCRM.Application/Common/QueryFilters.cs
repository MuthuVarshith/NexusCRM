namespace NexusCRM.Application.Common;

/// <summary>Names of the EF Core query filters, so one can be lifted without lifting the other.</summary>
public static class QueryFilters
{
    /// <summary>Never lift this one outside sign-in and organization lookup, which run before an organization is known.</summary>
    public const string Tenant = "Tenant";
    public const string SoftDelete = "SoftDelete";
}
