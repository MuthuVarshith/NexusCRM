using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Application.Activities;

/// <summary>What a timeline can show: logged activities and notes, in one list.</summary>
public enum TimelineType { Call, Meeting, Email, Interaction, Note }

public record RecordLinkDto(RecordType Type, Guid Id, string Name);

public record TimelineItemDto(
    Guid Id, TimelineType Type, string? Subject, string? Details, DateTimeOffset OccurredAt, int? DurationMinutes,
    PersonDto CreatedBy, IReadOnlyList<RecordLinkDto> Links, bool CanEdit);

public class TimelineQuery : ListQuery
{
    public TimelineType? Type { get; set; }
    public Guid? LeadId { get; set; }
    public Guid? ContactId { get; set; }
    public Guid? CompanyId { get; set; }
    public Guid? DealId { get; set; }
    public Guid? CreatedById { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
}

public record SaveActivityRequest(
    ActivityType Type, string Subject, string? Details, DateTimeOffset OccurredAt, int? DurationMinutes,
    Guid? LeadId, Guid? ContactId, Guid? CompanyId, Guid? DealId);

public record SaveNoteRequest(string Body, Guid? LeadId, Guid? ContactId, Guid? CompanyId, Guid? DealId);

public class SaveActivityValidator : AbstractValidator<SaveActivityRequest>
{
    public SaveActivityValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Subject).RequiredText();
        RuleFor(x => x.Details).OptionalText(10_000);
        RuleFor(x => x.OccurredAt).NotEmpty();
        RuleFor(x => x.DurationMinutes).InclusiveBetween(0, 24 * 60);
        RuleFor(x => x).Must(x => (x.LeadId ?? x.ContactId ?? x.CompanyId ?? x.DealId) is not null)
            .WithName("record").WithMessage("Choose the lead, contact, company or deal this is about.");
    }
}

public class SaveNoteValidator : AbstractValidator<SaveNoteRequest>
{
    public SaveNoteValidator()
    {
        RuleFor(x => x.Body).RequiredText(10_000);
        RuleFor(x => x).Must(x => (x.LeadId ?? x.ContactId ?? x.CompanyId ?? x.DealId) is not null)
            .WithName("record").WithMessage("Choose the lead, contact, company or deal this is about.");
    }
}

public class ActivityService(IAppDbContext db, RecordAccess access, WorkContext work, TimeProvider clock)
{
    /// <summary>Flat row shared by both sources, so the database can merge, sort and page them together.</summary>
    private sealed class Row
    {
        public Guid Id { get; init; }
        public ActivityType? Kind { get; init; }
        public string? Subject { get; init; }
        public string? Details { get; init; }
        public DateTimeOffset OccurredAt { get; init; }
        public int? DurationMinutes { get; init; }
        public Guid CreatedById { get; init; }
        public string CreatedByName { get; init; } = "";
        public Guid? LeadId { get; init; }
        public string? LeadName { get; init; }
        public Guid? ContactId { get; init; }
        public string? ContactName { get; init; }
        public Guid? CompanyId { get; init; }
        public string? CompanyName { get; init; }
        public Guid? DealId { get; init; }
        public string? DealName { get; init; }
    }

    public async Task<PagedResult<TimelineItemDto>> ListAsync(TimelineQuery query, CancellationToken ct)
    {
        await EnsureRecordVisibleAsync(query, ct);

        var rows = query.Type switch
        {
            TimelineType.Note => NoteRows(query),
            null => ActivityRows(query).Concat(NoteRows(query)),
            _ => ActivityRows(query)
        };
        var page = await rows.OrderByDescending(r => r.OccurredAt).ThenByDescending(r => r.Id).ToPagedAsync(query, ct);
        return new(page.Items.Select(ToDto).ToList(), page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<Guid> CreateActivityAsync(SaveActivityRequest request, CancellationToken ct)
    {
        var activity = new Activity { Subject = "", CreatedById = work.RequiredUserId };
        await ApplyAsync(activity, request, ct);
        db.Activities.Add(activity);
        await db.SaveChangesAsync(ct);
        return activity.Id;
    }

    public async Task UpdateActivityAsync(Guid id, SaveActivityRequest request, CancellationToken ct)
    {
        var activity = await access.Activities().FindOrThrowAsync(id, "Activity", ct);
        EnsureAuthor(activity.CreatedById);
        await ApplyAsync(activity, request, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteActivityAsync(Guid id, CancellationToken ct)
    {
        var activity = await access.Activities().FindOrThrowAsync(id, "Activity", ct);
        EnsureAuthor(activity.CreatedById);
        activity.DeletedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    public async Task<Guid> CreateNoteAsync(SaveNoteRequest request, CancellationToken ct)
    {
        var note = new Note { Body = request.Body.Trim(), CreatedById = work.RequiredUserId };
        SetLinks(note, request.LeadId, request.ContactId, request.CompanyId, request.DealId);
        await access.EnsureLinksVisibleAsync(note, ct);
        db.Notes.Add(note);
        await db.SaveChangesAsync(ct);
        return note.Id;
    }

    public async Task UpdateNoteAsync(Guid id, SaveNoteRequest request, CancellationToken ct)
    {
        var note = await access.Notes().FindOrThrowAsync(id, "Note", ct);
        EnsureAuthor(note.CreatedById);
        note.Body = request.Body.Trim();
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteNoteAsync(Guid id, CancellationToken ct)
    {
        var note = await access.Notes().FindOrThrowAsync(id, "Note", ct);
        EnsureAuthor(note.CreatedById);
        note.DeletedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    private IQueryable<Row> ActivityRows(TimelineQuery q)
    {
        var type = q.Type is null or TimelineType.Note ? (ActivityType?)null : (ActivityType)(int)q.Type;
        return access.Activities().AsNoTracking()
            .MatchingSearch(q.Search)
            .WhereIf(type is not null, a => a.Type == type)
            .WhereIf(q.LeadId is not null, a => a.LeadId == q.LeadId)
            .WhereIf(q.ContactId is not null, a => a.ContactId == q.ContactId)
            // A company's timeline includes what happened with its people.
            .WhereIf(q.CompanyId is not null, a => a.CompanyId == q.CompanyId || a.Contact!.CompanyId == q.CompanyId)
            .WhereIf(q.DealId is not null, a => a.DealId == q.DealId)
            .WhereIf(q.CreatedById is not null, a => a.CreatedById == q.CreatedById)
            .WhereIf(q.From is not null, a => a.OccurredAt >= q.From)
            .WhereIf(q.To is not null, a => a.OccurredAt < q.To)
            .Select(a => new Row
            {
                Id = a.Id,
                Kind = a.Type,
                Subject = a.Subject,
                Details = a.Details,
                OccurredAt = a.OccurredAt,
                DurationMinutes = a.DurationMinutes,
                CreatedById = a.CreatedById,
                CreatedByName = a.CreatedBy.User.FirstName + " " + a.CreatedBy.User.LastName,
                LeadId = a.LeadId,
                LeadName = a.Lead!.FirstName + " " + a.Lead.LastName,
                ContactId = a.ContactId,
                ContactName = a.Contact!.FirstName + " " + a.Contact.LastName,
                CompanyId = a.CompanyId,
                CompanyName = a.Company!.Name,
                DealId = a.DealId,
                DealName = a.Deal!.Name
            });
    }

    private IQueryable<Row> NoteRows(TimelineQuery q) => access.Notes().AsNoTracking()
        .MatchingSearch(q.Search)
        .WhereIf(q.LeadId is not null, n => n.LeadId == q.LeadId)
        .WhereIf(q.ContactId is not null, n => n.ContactId == q.ContactId)
        .WhereIf(q.CompanyId is not null, n => n.CompanyId == q.CompanyId || n.Contact!.CompanyId == q.CompanyId)
        .WhereIf(q.DealId is not null, n => n.DealId == q.DealId)
        .WhereIf(q.CreatedById is not null, n => n.CreatedById == q.CreatedById)
        .WhereIf(q.From is not null, n => n.CreatedAt >= q.From)
        .WhereIf(q.To is not null, n => n.CreatedAt < q.To)
        .Select(n => new Row
        {
            Id = n.Id,
            Kind = null,
            Subject = null,
            Details = n.Body,
            OccurredAt = n.CreatedAt,
            DurationMinutes = null,
            CreatedById = n.CreatedById,
            CreatedByName = n.CreatedBy.User.FirstName + " " + n.CreatedBy.User.LastName,
            LeadId = n.LeadId,
            LeadName = n.Lead!.FirstName + " " + n.Lead.LastName,
            ContactId = n.ContactId,
            ContactName = n.Contact!.FirstName + " " + n.Contact.LastName,
            CompanyId = n.CompanyId,
            CompanyName = n.Company!.Name,
            DealId = n.DealId,
            DealName = n.Deal!.Name
        });

    private TimelineItemDto ToDto(Row r)
    {
        var links = new List<RecordLinkDto>();
        void Link(RecordType type, Guid? id, string? name)
        {
            // The name is null when the linked record has been archived.
            if (id is not null && !string.IsNullOrWhiteSpace(name)) links.Add(new(type, id.Value, name));
        }
        Link(RecordType.Lead, r.LeadId, r.LeadName);
        Link(RecordType.Contact, r.ContactId, r.ContactName);
        Link(RecordType.Company, r.CompanyId, r.CompanyName);
        Link(RecordType.Deal, r.DealId, r.DealName);

        return new TimelineItemDto(
            r.Id, r.Kind is { } kind ? (TimelineType)kind : TimelineType.Note, r.Subject, r.Details, r.OccurredAt,
            r.DurationMinutes, new PersonDto(r.CreatedById, r.CreatedByName), links, IsAuthorOrAdmin(r.CreatedById));
    }

    private async Task EnsureRecordVisibleAsync(TimelineQuery q, CancellationToken ct)
    {
        var links = new Note { Body = "" };
        SetLinks(links, q.LeadId, q.ContactId, q.CompanyId, q.DealId);
        await access.EnsureLinksVisibleAsync(links, ct);
    }

    private async Task ApplyAsync(Activity activity, SaveActivityRequest request, CancellationToken ct)
    {
        activity.Type = request.Type;
        activity.Subject = request.Subject.Trim();
        activity.Details = Text.Clean(request.Details);
        activity.OccurredAt = request.OccurredAt;
        activity.DurationMinutes = request.DurationMinutes;
        SetLinks(activity, request.LeadId, request.ContactId, request.CompanyId, request.DealId);
        await access.EnsureLinksVisibleAsync(activity, ct);
    }

    private static void SetLinks(ILinkedRecord target, Guid? leadId, Guid? contactId, Guid? companyId, Guid? dealId)
    {
        target.LeadId = leadId;
        target.ContactId = contactId;
        target.CompanyId = companyId;
        target.DealId = dealId;
    }

    private bool IsAuthorOrAdmin(Guid authorId) => authorId == work.UserId || work.Can(Permission.ManageOrganization);

    private void EnsureAuthor(Guid authorId)
    {
        if (!IsAuthorOrAdmin(authorId)) throw new ForbiddenException("Only the author can change this.");
    }
}
