using Microsoft.AspNetCore.Mvc;
using NexusCRM.API.Security;
using NexusCRM.Application.Audit;
using NexusCRM.Application.Automation;
using NexusCRM.Application.Common;
using NexusCRM.Application.Reports;
using NexusCRM.Domain.Identity;

namespace NexusCRM.API.Controllers;

[InOrganization]
public class DashboardController(DashboardService dashboard) : ApiController
{
    /// <summary>Figures may be up to 30 seconds old; pass refresh=true to recompute them.</summary>
    [HttpGet]
    public Task<DashboardDto> Get([FromQuery] DateRangeQuery query, bool refresh, CancellationToken ct) =>
        dashboard.GetAsync(query, refresh, ct);
}

[HasPermission(Permission.ViewReports)]
public class ReportsController(ReportService reports) : ApiController
{
    /// <summary>Reports: leads, leadConversion, revenue, deals, sales, pipeline, activities, tasks.</summary>
    [HttpGet("{kind}")]
    public Task<ReportResult> Get(ReportKind kind, [FromQuery] ReportQuery query, CancellationToken ct) => reports.GetAsync(kind, query, ct);

    [HttpGet("{kind}/export"), HasPermission(Permission.ExportCustomerData)]
    [Produces("text/csv")]
    public async Task<FileContentResult> Export(ReportKind kind, [FromQuery] ReportQuery query, CancellationToken ct) =>
        Download(await reports.ExportAsync(kind, query, ct));
}

[HasPermission(Permission.ManageWorkflows)]
public class WorkflowsController(WorkflowService workflows) : ApiController
{
    [HttpGet]
    public Task<IReadOnlyList<WorkflowDto>> List(CancellationToken ct) => workflows.ListAsync(ct);

    /// <summary>The triggers, and which fields conditions can use with each.</summary>
    [HttpGet("triggers")]
    public IReadOnlyList<TriggerDto> Triggers() => WorkflowService.Triggers;

    [HttpPost]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(SaveWorkflowRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, new CreatedId(await workflows.CreateAsync(request, ct)));

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, SaveWorkflowRequest request, CancellationToken ct)
    {
        await workflows.UpdateAsync(id, request, ct);
        return NoContent();
    }

    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetActive(Guid id, SetWorkflowActiveRequest request, CancellationToken ct)
    {
        await workflows.SetActiveAsync(id, request.IsActive, ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await workflows.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/executions")]
    public Task<PagedResult<WorkflowExecutionDto>> Executions(Guid id, [FromQuery] ExecutionListQuery query, CancellationToken ct) =>
        workflows.ExecutionsAsync(id, query, ct);
}

[Route("api/v{version:apiVersion}/audit-logs")]
[HasPermission(Permission.ViewAuditLog)]
public class AuditLogsController(AuditService audit) : ApiController
{
    [HttpGet]
    public Task<PagedResult<AuditEntryDto>> List([FromQuery] AuditListQuery query, CancellationToken ct) => audit.ListAsync(query, ct);
}
