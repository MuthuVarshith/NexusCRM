using System.Linq.Expressions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;

namespace NexusCRM.Application.Customers;

public record CompanyDto(
    Guid Id, string Name, string? Website, string? Industry, int? EmployeeCount, decimal? AnnualRevenue, string? Phone,
    string? Email, AddressDto Address, PersonDto? Owner, string? Description, int ContactCount,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, uint Version);

public class CompanyListQuery : ListQuery
{
    public string? Industry { get; set; }
    public Guid? OwnerId { get; set; }
    public int? MinEmployees { get; set; }
    public decimal? MinRevenue { get; set; }
}

public record SaveCompanyRequest(
    string Name, string? Website, string? Industry, int? EmployeeCount, decimal? AnnualRevenue, string? Phone,
    string? Email, AddressDto? Address, Guid? OwnerId, string? Description, uint Version);

public class SaveCompanyValidator : AbstractValidator<SaveCompanyRequest>
{
    public SaveCompanyValidator()
    {
        RuleFor(x => x.Name).RequiredText();
        RuleFor(x => x.Website).OptionalUrl();
        RuleFor(x => x.Industry).OptionalText(100);
        RuleFor(x => x.EmployeeCount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.AnnualRevenue).InclusiveBetween(0, 100_000_000_000_000m);
        RuleFor(x => x.Phone).OptionalPhone();
        RuleFor(x => x.Email).OptionalEmail();
        RuleFor(x => x.Address!).SetValidator(new AddressValidator()).When(x => x.Address is not null);
        RuleFor(x => x.Description).OptionalText(4000);
    }
}

public class CompanyService(IAppDbContext db, RecordAccess access, WorkContext work, TimeProvider clock)
{
    private const int MaxExportRows = 50_000;

    private static readonly SortMap<Company> Sorts = new("name")
    {
        ["name"] = c => c.Name,
        ["createdAt"] = c => c.CreatedAt,
        ["industry"] = c => c.Industry,
        ["employeeCount"] = c => c.EmployeeCount,
        ["annualRevenue"] = c => c.AnnualRevenue
    };

    private static readonly Expression<Func<Company, CompanyDto>> ToDto = c => new CompanyDto(
        c.Id, c.Name, c.Website, c.Industry, c.EmployeeCount, c.AnnualRevenue, c.Phone, c.Email,
        new AddressDto(c.Address.Street, c.Address.City, c.Address.State, c.Address.PostalCode, c.Address.Country),
        c.Owner == null ? null : new PersonDto(c.Owner.UserId, c.Owner.User.FirstName + " " + c.Owner.User.LastName),
        c.Description, c.Contacts.Count, c.CreatedAt, c.UpdatedAt, c.Version);

    public Task<PagedResult<CompanyDto>> ListAsync(CompanyListQuery query, CancellationToken ct) =>
        Sorts.Apply(Filter(query), query.Sort).ThenBy(c => c.Id).Select(ToDto).ToPagedAsync(query, ct);

    public async Task<CompanyDto> GetAsync(Guid id, CancellationToken ct) =>
        await access.Companies().AsNoTracking().Where(c => c.Id == id).Select(ToDto).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("Company");

    public async Task<CompanyDto> CreateAsync(SaveCompanyRequest request, CancellationToken ct)
    {
        var company = new Company { Name = "" };
        await ApplyAsync(company, request, ct);
        company.OwnerId ??= work.RequiredUserId;
        db.Companies.Add(company);
        await db.SaveChangesAsync(ct);
        return await GetAsync(company.Id, ct);
    }

    public async Task<CompanyDto> UpdateAsync(Guid id, SaveCompanyRequest request, CancellationToken ct)
    {
        var company = await access.Companies().FindOrThrowAsync(id, "Company", ct);
        company.EnsureVersion(request.Version);
        await ApplyAsync(company, request, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task ArchiveAsync(Guid id, CancellationToken ct)
    {
        var company = await access.Companies().FindOrThrowAsync(id, "Company", ct);
        // Checked across all deals, including ones this member cannot see.
        if (await db.Deals.AnyAsync(d => d.CompanyId == id && d.Status == DealStatus.Open, ct))
            throw new DomainException("This company has open deals. Close or move them before archiving it.");
        company.DeletedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    public async Task<FileContent> ExportAsync(CompanyListQuery query, CancellationToken ct)
    {
        var companies = await Sorts.Apply(Filter(query), query.Sort).ThenBy(c => c.Id)
            .Take(MaxExportRows).Select(ToDto).ToListAsync(ct);
        return Csv.Write("companies.csv",
            ["Name", "Website", "Industry", "Employees", "Annual revenue", "Phone", "Email", "City", "Country", "Owner", "Created"],
            companies.Select(c => new object?[]
            {
                c.Name, c.Website, c.Industry, c.EmployeeCount, c.AnnualRevenue, c.Phone, c.Email, c.Address.City,
                c.Address.Country, c.Owner?.Name, c.CreatedAt
            }));
    }

    private IQueryable<Company> Filter(CompanyListQuery q)
    {
        var industry = Text.Clean(q.Industry);
        return access.Companies().AsNoTracking()
            .MatchingSearch(q.Search)
            .WhereIf(industry is not null, c => c.Industry == industry)
            .WhereIf(q.OwnerId is not null, c => c.OwnerId == q.OwnerId)
            .WhereIf(q.MinEmployees is not null, c => c.EmployeeCount >= q.MinEmployees)
            .WhereIf(q.MinRevenue is not null, c => c.AnnualRevenue >= q.MinRevenue);
    }

    private async Task ApplyAsync(Company company, SaveCompanyRequest request, CancellationToken ct)
    {
        if (request.OwnerId is { } owner && owner != company.OwnerId) await access.EnsureActiveMemberAsync(owner, ct);
        company.Name = request.Name.Trim();
        company.Website = Text.Clean(request.Website);
        company.Industry = Text.Clean(request.Industry);
        company.EmployeeCount = request.EmployeeCount;
        company.AnnualRevenue = request.AnnualRevenue;
        company.Phone = Text.Clean(request.Phone);
        company.Email = Text.CleanEmail(request.Email);
        company.Address = request.Address?.ToAddress() ?? new Address();
        company.OwnerId = request.OwnerId;
        company.Description = Text.Clean(request.Description);
    }
}
