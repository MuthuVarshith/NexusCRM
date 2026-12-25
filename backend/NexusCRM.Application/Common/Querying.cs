using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Domain.Common;

namespace NexusCRM.Application.Common;

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public abstract class ListQuery
{
    public const int MaxPageSize = 100;

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? Search { get; set; }

    /// <summary>Field name, with a leading minus for descending: <c>-createdAt</c>.</summary>
    public string? Sort { get; set; }
}

/// <summary>Whitelist of sortable fields. An unknown field falls back to the default instead of reaching the database.</summary>
public class SortMap<T>(string defaultSort) : Dictionary<string, Expression<Func<T, object?>>>(StringComparer.OrdinalIgnoreCase)
{
    public IOrderedQueryable<T> Apply(IQueryable<T> query, string? sort)
    {
        var requested = string.IsNullOrWhiteSpace(sort) ? defaultSort : sort;
        if (!ContainsKey(requested.TrimStart('-'))) requested = defaultSort;
        var key = this[requested.TrimStart('-')];
        return requested.StartsWith('-') ? query.OrderByDescending(key) : query.OrderBy(key);
    }
}

public static class QueryExtensions
{
    public static async Task<PagedResult<T>> ToPagedAsync<T>(
        this IQueryable<T> query, ListQuery paging, CancellationToken ct)
    {
        var page = Math.Max(1, paging.Page);
        var size = Math.Clamp(paging.PageSize, 1, ListQuery.MaxPageSize);
        var total = await query.CountAsync(ct);
        var items = total == 0 ? [] : await query.Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new PagedResult<T>(items, page, size, total);
    }

    public static IQueryable<T> WhereIf<T>(this IQueryable<T> query, bool condition, Expression<Func<T, bool>> predicate) =>
        condition ? query.Where(predicate) : query;

    /// <summary>Case-insensitive match on the record's generated <c>search_text</c> column (trigram-indexed).</summary>
    public static IQueryable<T> MatchingSearch<T>(this IQueryable<T> query, string? search) where T : class
    {
        if (string.IsNullOrWhiteSpace(search)) return query;
        // Without an explicit escape character, Npgsql turns escaping off.
        var pattern = "%" + EscapeLike(search.Trim()) + "%";
        return query.Where(x => EF.Functions.ILike(EF.Property<string>(x, "SearchText"), pattern, @"\"));
    }

    public static async Task<T> FindOrThrowAsync<T>(this IQueryable<T> query, Guid id, string what, CancellationToken ct)
        where T : Entity =>
        await query.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException(what);

    /// <summary>
    /// Makes the update conditional on the version the user was looking at, so a stale form cannot overwrite
    /// somebody else's change.
    /// </summary>
    public static void EnsureVersion(this IVersioned entity, uint expected)
    {
        if (entity.Version != expected)
            throw new ConflictException(
                "Someone else changed this record while you were editing. Reload to see the latest version.", "stale");
    }

    private static string EscapeLike(string value) =>
        value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
}

public static class Text
{
    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static string? CleanEmail(string? value) => Clean(value)?.ToLowerInvariant();
}
