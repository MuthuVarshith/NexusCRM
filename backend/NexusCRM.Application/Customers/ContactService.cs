using System.Linq.Expressions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Application.Leads;
using NexusCRM.Domain.Crm;

namespace NexusCRM.Application.Customers;

public record ContactDto(
    Guid Id, string FirstName, string LastName, string? Email, string? Phone, string? JobTitle, PersonDto? Company,
    AddressDto Address, PersonDto? Owner, IReadOnlyList<string> Tags, DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt, uint Version);

public class ContactListQuery : ListQuery
{
    public Guid? CompanyId { get; set; }
    public Guid? OwnerId { get; set; }
    public string? Tag { get; set; }
    public DateTimeOffset? CreatedFrom { get; set; }
    public DateTimeOffset? CreatedTo { get; set; }
}

public record SaveContactRequest(
    string FirstName, string LastName, string? Email, string? Phone, string? JobTitle, Guid? CompanyId,
    AddressDto? Address, Guid? OwnerId, IReadOnlyList<string>? Tags, bool AllowDuplicate, uint Version);

public class SaveContactValidator : AbstractValidator<SaveContactRequest>
{
    public SaveContactValidator()
    {
        RuleFor(x => x.FirstName).RequiredText(100);
        RuleFor(x => x.LastName).RequiredText(100);
        RuleFor(x => x.Email).OptionalEmail();
        RuleFor(x => x.Phone).OptionalPhone();
        RuleFor(x => x.JobTitle).OptionalText(150);
        RuleFor(x => x.Address!).SetValidator(new AddressValidator()).When(x => x.Address is not null);
        RuleFor(x => x.Tags).Must(t => t is null || t.Count <= 20).WithMessage("Use up to 20 tags.");
        RuleForEach(x => x.Tags).NotEmpty().MaximumLength(50);
    }
}

public class ContactService(IAppDbContext db, RecordAccess access, WorkContext work, TimeProvider clock)
{
    private const int MaxExportRows = 50_000;

    private static readonly SortMap<Contact> Sorts = new("-createdAt")
    {
        ["createdAt"] = c => c.CreatedAt,
        ["updatedAt"] = c => c.UpdatedAt,
        ["name"] = c => c.LastName,
        ["company"] = c => c.Company!.Name
    };

    private static readonly Expression<Func<Contact, ContactDto>> ToDto = c => new ContactDto(
        c.Id, c.FirstName, c.LastName, c.Email, c.Phone, c.JobTitle,
        c.Company == null ? null : new PersonDto(c.Company.Id, c.Company.Name),
        new AddressDto(c.Address.Street, c.Address.City, c.Address.State, c.Address.PostalCode, c.Address.Country),
        c.Owner == null ? null : new PersonDto(c.Owner.UserId, c.Owner.User.FirstName + " " + c.Owner.User.LastName),
        c.Tags.OrderBy(t => t.Tag.Name).Select(t => t.Tag.Name).ToList(), c.CreatedAt, c.UpdatedAt, c.Version);

    public Task<PagedResult<ContactDto>> ListAsync(ContactListQuery query, CancellationToken ct) =>
        Sorts.Apply(Filter(query), query.Sort).ThenBy(c => c.Id).Select(ToDto).ToPagedAsync(query, ct);

    public async Task<ContactDto> GetAsync(Guid id, CancellationToken ct) =>
        await access.Contacts().AsNoTracking().Where(c => c.Id == id).Select(ToDto).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("Contact");

    public async Task<ContactDto> CreateAsync(SaveContactRequest request, CancellationToken ct)
    {
        await EnsureNotDuplicateAsync(request, null, ct);
        var contact = new Contact { FirstName = "", LastName = "" };
        await ApplyAsync(contact, request, ct);
        contact.OwnerId ??= work.RequiredUserId;
        db.Contacts.Add(contact);
        await db.SaveChangesAsync(ct);
        return await GetAsync(contact.Id, ct);
    }

    public async Task<ContactDto> UpdateAsync(Guid id, SaveContactRequest request, CancellationToken ct)
    {
        var contact = await access.Contacts().Include(c => c.Tags).FindOrThrowAsync(id, "Contact", ct);
        contact.EnsureVersion(request.Version);
        await EnsureNotDuplicateAsync(request, id, ct);
        await ApplyAsync(contact, request, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task ArchiveAsync(Guid id, CancellationToken ct)
    {
        var contact = await access.Contacts().FindOrThrowAsync(id, "Contact", ct);
        contact.DeletedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<DuplicateMatch>> FindDuplicatesAsync(
        string? email, string? phone, Guid? excludeId, CancellationToken ct)
    {
        var cleanEmail = Text.CleanEmail(email);
        var cleanPhone = Text.Clean(phone);
        if (cleanEmail is null && cleanPhone is null) return [];
        return await access.Contacts().AsNoTracking()
            .Where(c => c.Id != excludeId
                && ((cleanEmail != null && c.Email == cleanEmail) || (cleanPhone != null && c.Phone == cleanPhone)))
            .OrderBy(c => c.CreatedAt).Take(5)
            .Select(c => new DuplicateMatch(c.Id, c.FirstName + " " + c.LastName, c.Email, c.Phone,
                cleanEmail != null && c.Email == cleanEmail ? "email" : "phone"))
            .ToListAsync(ct);
    }

    public async Task<FileContent> ExportAsync(ContactListQuery query, CancellationToken ct)
    {
        var contacts = await Sorts.Apply(Filter(query), query.Sort).ThenBy(c => c.Id)
            .Take(MaxExportRows).Select(ToDto).ToListAsync(ct);
        return Csv.Write("contacts.csv",
            ["First name", "Last name", "Email", "Phone", "Job title", "Company", "City", "Country", "Owner", "Tags", "Created"],
            contacts.Select(c => new object?[]
            {
                c.FirstName, c.LastName, c.Email, c.Phone, c.JobTitle, c.Company?.Name, c.Address.City,
                c.Address.Country, c.Owner?.Name, string.Join("; ", c.Tags), c.CreatedAt
            }));
    }

    public async Task<IReadOnlyList<string>> ListTagsAsync(CancellationToken ct) =>
        await db.Tags.OrderBy(t => t.Name).Select(t => t.Name).ToListAsync(ct);

    private IQueryable<Contact> Filter(ContactListQuery q)
    {
        var tag = Text.Clean(q.Tag);
        return access.Contacts().AsNoTracking()
            .MatchingSearch(q.Search)
            .WhereIf(q.CompanyId is not null, c => c.CompanyId == q.CompanyId)
            .WhereIf(q.OwnerId is not null, c => c.OwnerId == q.OwnerId)
            .WhereIf(tag is not null, c => c.Tags.Any(t => t.Tag.Name == tag))
            .WhereIf(q.CreatedFrom is not null, c => c.CreatedAt >= q.CreatedFrom)
            .WhereIf(q.CreatedTo is not null, c => c.CreatedAt < q.CreatedTo);
    }

    private async Task EnsureNotDuplicateAsync(SaveContactRequest request, Guid? id, CancellationToken ct)
    {
        if (request.AllowDuplicate) return;
        var matches = await FindDuplicatesAsync(request.Email, request.Phone, id, ct);
        if (matches.Count > 0)
            throw new ConflictException("A contact with the same email or phone already exists.", "duplicate", matches);
    }

    private async Task ApplyAsync(Contact contact, SaveContactRequest request, CancellationToken ct)
    {
        if (request.CompanyId != contact.CompanyId) await access.EnsureCustomerVisibleAsync(null, request.CompanyId, ct);
        if (request.OwnerId is { } owner && owner != contact.OwnerId) await access.EnsureActiveMemberAsync(owner, ct);

        contact.FirstName = request.FirstName.Trim();
        contact.LastName = request.LastName.Trim();
        contact.Email = Text.CleanEmail(request.Email);
        contact.Phone = Text.Clean(request.Phone);
        contact.JobTitle = Text.Clean(request.JobTitle);
        contact.CompanyId = request.CompanyId;
        contact.Address = request.Address?.ToAddress() ?? new Address();
        contact.OwnerId = request.OwnerId;
        await SetTagsAsync(contact, request.Tags ?? [], ct);
    }

    private async Task SetTagsAsync(Contact contact, IReadOnlyList<string> names, CancellationToken ct)
    {
        var wanted = names.Select(n => n.Trim().ToLowerInvariant()).Distinct().ToList();
        var tags = await db.Tags.Where(t => wanted.Contains(t.Name)).ToListAsync(ct);
        foreach (var name in wanted.Except(tags.Select(t => t.Name)))
        {
            var tag = new Tag { Name = name };
            db.Tags.Add(tag);
            tags.Add(tag);
        }

        db.ContactTags.RemoveRange(contact.Tags.Where(existing => tags.All(t => t.Id != existing.TagId)));
        contact.Tags.AddRange(tags.Where(t => contact.Tags.All(existing => existing.TagId != t.Id))
            .Select(t => new ContactTag { ContactId = contact.Id, TagId = t.Id, Tag = t }));
    }
}
