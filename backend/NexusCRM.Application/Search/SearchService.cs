using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Common;

namespace NexusCRM.Application.Search;

public record SearchHit(RecordType Type, Guid Id, string Name, string? Detail);

public class SearchService(RecordAccess access)
{
    private const int HitsPerType = 5;

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(string? term, CancellationToken ct)
    {
        if (term is null || term.Trim().Length < 2) return [];

        // One after the other on purpose: a DbContext runs one query at a time.
        var hits = new List<SearchHit>();
        hits.AddRange(await access.Contacts().AsNoTracking().MatchingSearch(term).OrderBy(c => c.LastName).Take(HitsPerType)
            .Select(c => new SearchHit(RecordType.Contact, c.Id, c.FirstName + " " + c.LastName, c.Email)).ToListAsync(ct));
        hits.AddRange(await access.Companies().AsNoTracking().MatchingSearch(term).OrderBy(c => c.Name).Take(HitsPerType)
            .Select(c => new SearchHit(RecordType.Company, c.Id, c.Name, c.Industry)).ToListAsync(ct));
        hits.AddRange(await access.Deals().AsNoTracking().MatchingSearch(term).OrderByDescending(d => d.UpdatedAt).Take(HitsPerType)
            .Select(d => new SearchHit(RecordType.Deal, d.Id, d.Name, d.Stage.Name)).ToListAsync(ct));
        hits.AddRange(await access.Leads().AsNoTracking().MatchingSearch(term).OrderByDescending(l => l.UpdatedAt).Take(HitsPerType)
            .Select(l => new SearchHit(RecordType.Lead, l.Id, l.FirstName + " " + l.LastName, l.CompanyName)).ToListAsync(ct));
        return hits;
    }
}
