using Microsoft.AspNetCore.Mvc;
using NexusCRM.API.Security;
using NexusCRM.Application.Audit;
using NexusCRM.Application.Common;
using NexusCRM.Application.Customers;
using NexusCRM.Application.Leads;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Identity;

namespace NexusCRM.API.Controllers;

[HasPermission(Permission.ViewCustomers)]
public class ContactsController(ContactService contacts, AuditService audit) : ApiController
{
    [HttpGet]
    public Task<PagedResult<ContactDto>> List([FromQuery] ContactListQuery query, CancellationToken ct) => contacts.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<ContactDto> Get(Guid id, CancellationToken ct) => contacts.GetAsync(id, ct);

    [HttpPost, HasPermission(Permission.CreateCustomer)]
    [ProducesResponseType<ContactDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(SaveContactRequest request, CancellationToken ct)
    {
        var contact = await contacts.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = contact.Id }, contact);
    }

    [HttpPut("{id:guid}"), HasPermission(Permission.UpdateCustomer)]
    public Task<ContactDto> Update(Guid id, SaveContactRequest request, CancellationToken ct) => contacts.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}"), HasPermission(Permission.DeleteCustomer)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await contacts.ArchiveAsync(id, ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/history")]
    public async Task<IReadOnlyList<AuditEntryDto>> History(Guid id, CancellationToken ct)
    {
        await contacts.GetAsync(id, ct);
        return await audit.HistoryAsync(nameof(RecordType.Contact), id, ct);
    }

    [HttpGet("duplicates")]
    public Task<IReadOnlyList<DuplicateMatch>> Duplicates(string? email, string? phone, Guid? excludeId, CancellationToken ct) =>
        contacts.FindDuplicatesAsync(email, phone, excludeId, ct);

    [HttpGet("tags")]
    public Task<IReadOnlyList<string>> Tags(CancellationToken ct) => contacts.ListTagsAsync(ct);

    [HttpGet("export"), HasPermission(Permission.ExportCustomerData)]
    [Produces("text/csv")]
    public async Task<FileContentResult> Export([FromQuery] ContactListQuery query, CancellationToken ct) =>
        Download(await contacts.ExportAsync(query, ct));
}

[HasPermission(Permission.ViewCustomers)]
public class CompaniesController(CompanyService companies, AuditService audit) : ApiController
{
    [HttpGet]
    public Task<PagedResult<CompanyDto>> List([FromQuery] CompanyListQuery query, CancellationToken ct) => companies.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<CompanyDto> Get(Guid id, CancellationToken ct) => companies.GetAsync(id, ct);

    [HttpPost, HasPermission(Permission.CreateCustomer)]
    [ProducesResponseType<CompanyDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(SaveCompanyRequest request, CancellationToken ct)
    {
        var company = await companies.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = company.Id }, company);
    }

    [HttpPut("{id:guid}"), HasPermission(Permission.UpdateCustomer)]
    public Task<CompanyDto> Update(Guid id, SaveCompanyRequest request, CancellationToken ct) => companies.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}"), HasPermission(Permission.DeleteCustomer)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await companies.ArchiveAsync(id, ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/history")]
    public async Task<IReadOnlyList<AuditEntryDto>> History(Guid id, CancellationToken ct)
    {
        await companies.GetAsync(id, ct);
        return await audit.HistoryAsync(nameof(RecordType.Company), id, ct);
    }

    [HttpGet("export"), HasPermission(Permission.ExportCustomerData)]
    [Produces("text/csv")]
    public async Task<FileContentResult> Export([FromQuery] CompanyListQuery query, CancellationToken ct) =>
        Download(await companies.ExportAsync(query, ct));
}
