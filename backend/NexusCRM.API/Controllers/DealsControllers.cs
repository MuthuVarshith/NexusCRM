using Microsoft.AspNetCore.Mvc;
using NexusCRM.API.Security;
using NexusCRM.Application.Audit;
using NexusCRM.Application.Common;
using NexusCRM.Application.Deals;
using NexusCRM.Application.Pipelines;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Identity;

namespace NexusCRM.API.Controllers;

[HasPermission(Permission.ViewOwnDeals, Permission.ViewAllDeals)]
public class DealsController(DealService deals, AuditService audit) : ApiController
{
    [HttpGet]
    public Task<PagedResult<DealDto>> List([FromQuery] DealListQuery query, CancellationToken ct) => deals.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<DealDto> Get(Guid id, CancellationToken ct) => deals.GetAsync(id, ct);

    [HttpPost, HasPermission(Permission.CreateDeal)]
    [ProducesResponseType<DealDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(SaveDealRequest request, CancellationToken ct)
    {
        var deal = await deals.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = deal.Id }, deal);
    }

    [HttpPut("{id:guid}"), HasPermission(Permission.UpdateDeal)]
    public Task<DealDto> Update(Guid id, SaveDealRequest request, CancellationToken ct) => deals.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}"), HasPermission(Permission.DeleteDeal)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await deals.ArchiveAsync(id, ct);
        return NoContent();
    }

    /// <summary>Moves the deal to a stage and position on the board.</summary>
    [HttpPut("{id:guid}/stage"), HasPermission(Permission.UpdateDeal)]
    public Task<DealDto> Move(Guid id, MoveDealRequest request, CancellationToken ct) => deals.MoveAsync(id, request, ct);

    [HttpPut("{id:guid}/outcome"), HasPermission(Permission.UpdateDeal)]
    public Task<DealDto> Close(Guid id, CloseDealRequest request, CancellationToken ct) => deals.CloseAsync(id, request, ct);

    [HttpPut("{id:guid}/owner"), HasPermission(Permission.AssignDeal)]
    public Task<DealDto> Assign(Guid id, AssignRequest request, CancellationToken ct) => deals.AssignAsync(id, request, ct);

    [HttpGet("{id:guid}/stages")]
    public Task<IReadOnlyList<StageHistoryDto>> StageHistory(Guid id, CancellationToken ct) => deals.StageHistoryAsync(id, ct);

    [HttpGet("{id:guid}/history")]
    public async Task<IReadOnlyList<AuditEntryDto>> History(Guid id, CancellationToken ct)
    {
        await deals.GetAsync(id, ct);
        return await audit.HistoryAsync(nameof(RecordType.Deal), id, ct);
    }

    [HttpGet("export"), HasPermission(Permission.ExportCustomerData)]
    [Produces("text/csv")]
    public async Task<FileContentResult> Export([FromQuery] DealListQuery query, CancellationToken ct) =>
        Download(await deals.ExportAsync(query, ct));
}

[HasPermission(Permission.ViewOwnDeals, Permission.ViewAllDeals)]
public class PipelinesController(PipelineService pipelines) : ApiController
{
    [HttpGet]
    public Task<IReadOnlyList<PipelineDto>> List(CancellationToken ct) => pipelines.ListAsync(ct);

    [HttpGet("{id:guid}")]
    public Task<PipelineDto> Get(Guid id, CancellationToken ct) => pipelines.GetAsync(id, ct);

    [HttpGet("{id:guid}/board")]
    public Task<BoardDto> Board(Guid id, Guid? ownerId, CancellationToken ct) => pipelines.GetBoardAsync(id, ownerId, ct);

    [HttpPost, HasPermission(Permission.ManagePipelines)]
    [ProducesResponseType<PipelineDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(SavePipelineRequest request, CancellationToken ct)
    {
        var pipeline = await pipelines.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = pipeline.Id }, pipeline);
    }

    [HttpPut("{id:guid}"), HasPermission(Permission.ManagePipelines)]
    public Task<PipelineDto> Update(Guid id, SavePipelineRequest request, CancellationToken ct) => pipelines.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}"), HasPermission(Permission.ManagePipelines)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await pipelines.DeleteAsync(id, ct);
        return NoContent();
    }
}
