using Microsoft.AspNetCore.Mvc;
using NexusCRM.API.Security;
using NexusCRM.Application.Audit;
using NexusCRM.Application.Common;
using NexusCRM.Application.Leads;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Identity;

namespace NexusCRM.API.Controllers;

[HasPermission(Permission.ViewOwnLeads, Permission.ViewAllLeads)]
public class LeadsController(LeadService leads, LeadConversionService conversion, LeadImportService import, AuditService audit)
    : ApiController
{
    [HttpGet]
    public Task<PagedResult<LeadDto>> List([FromQuery] LeadListQuery query, CancellationToken ct) => leads.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<LeadDto> Get(Guid id, CancellationToken ct) => leads.GetAsync(id, ct);

    /// <summary>Answers 409 with code "duplicate" when the email or phone is already in use; repeat with allowDuplicate to save anyway.</summary>
    [HttpPost, HasPermission(Permission.CreateLead)]
    [ProducesResponseType<LeadDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateLeadRequest request, CancellationToken ct)
    {
        var lead = await leads.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = lead.Id }, lead);
    }

    [HttpPut("{id:guid}"), HasPermission(Permission.UpdateLead)]
    public Task<LeadDto> Update(Guid id, UpdateLeadRequest request, CancellationToken ct) => leads.UpdateAsync(id, request, ct);

    /// <summary>Archives the lead. It disappears from lists but its history is kept.</summary>
    [HttpDelete("{id:guid}"), HasPermission(Permission.DeleteLead)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await leads.ArchiveAsync(id, ct);
        return NoContent();
    }

    [HttpPut("{id:guid}/status"), HasPermission(Permission.UpdateLead)]
    public Task<LeadDto> ChangeStatus(Guid id, ChangeLeadStatusRequest request, CancellationToken ct) =>
        leads.ChangeStatusAsync(id, request, ct);

    [HttpPut("{id:guid}/owner"), HasPermission(Permission.AssignLead)]
    public Task<LeadDto> Assign(Guid id, AssignRequest request, CancellationToken ct) => leads.AssignAsync(id, request, ct);

    [HttpPost("{id:guid}/convert"), HasPermission(Permission.UpdateLead)]
    public Task<ConvertLeadResult> Convert(Guid id, ConvertLeadRequest request, CancellationToken ct) =>
        conversion.ConvertAsync(id, request, ct);

    [HttpGet("{id:guid}/history")]
    public async Task<IReadOnlyList<AuditEntryDto>> History(Guid id, CancellationToken ct)
    {
        await leads.GetAsync(id, ct);
        return await audit.HistoryAsync(nameof(RecordType.Lead), id, ct);
    }

    [HttpPost("bulk"), HasPermission(Permission.UpdateLead)]
    public Task<BulkResult> BulkUpdate(BulkUpdateLeadsRequest request, CancellationToken ct) => leads.BulkUpdateAsync(request, ct);

    [HttpGet("duplicates")]
    public Task<IReadOnlyList<DuplicateMatch>> Duplicates(string? email, string? phone, Guid? excludeId, CancellationToken ct) =>
        leads.FindDuplicatesAsync(email, phone, excludeId, ct);

    [HttpGet("export"), HasPermission(Permission.ExportCustomerData)]
    [Produces("text/csv")]
    public async Task<FileContentResult> Export([FromQuery] LeadListQuery query, CancellationToken ct) =>
        Download(await leads.ExportAsync(query, ct));

    /// <summary>Imports a CSV file with at least "First name" and "Last name" columns.</summary>
    [HttpPost("import"), HasPermission(Permission.ImportLeads)]
    [RequestSizeLimit(LeadImportService.MaxBytes + 10_000)]
    public async Task<ImportResult> Import(IFormFile file, CancellationToken ct)
    {
        await using var content = await CsvUpload.OpenAsync(file, LeadImportService.MaxBytes, ct);
        return await import.ImportAsync(content, ct);
    }
}
