using System.Net;
using NexusCRM.Application.Common;
using NexusCRM.Application.Customers;
using NexusCRM.Application.Deals;
using NexusCRM.Application.Pipelines;
using NexusCRM.Application.Reports;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Tests.Integration;

public class DealTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    [Fact]
    public async Task Moving_a_deal_updates_probability_history_and_board()
    {
        var client = await Api.NewClient().RegisterAsync();
        var stages = (await client.GetAsync<List<PipelineDto>>("pipelines"))[0].Stages;
        Assert.Equal(["Qualification", "Discovery", "Proposal", "Negotiation", "Closed won", "Closed lost"], stages.Select(s => s.Name));
        var deal = await client.CreateDealAsync("Moving", 1000);

        deal = await client.PutAsync<DealDto>($"deals/{deal.Id}/stage", new MoveDealRequest(stages[2].Id, null, null, deal.Version));
        Assert.Equal(("Proposal", 50, DealStatus.Open), (deal.Stage.Name, deal.Probability, deal.Status));

        var board = await client.GetAsync<BoardDto>($"pipelines/{deal.PipelineId}/board");
        Assert.Equal((1000m, 500m), (board.OpenValue, board.WeightedValue));
        Assert.Equal(deal.Id, board.Columns.Single(c => c.Stage.Name == "Proposal").Deals.Single().Id);

        var history = await client.GetAsync<List<StageHistoryDto>>($"deals/{deal.Id}/stages");
        Assert.Equal([("Qualification", "Proposal"), (null, "Qualification")], history.Select(h => (h.FromStage, h.ToStage)));
    }

    [Fact]
    public async Task Cards_keep_the_order_they_were_dropped_in()
    {
        var client = await Api.NewClient().RegisterAsync();
        var a = await client.CreateDealAsync("A");
        var b = await client.CreateDealAsync("B");
        var c = await client.CreateDealAsync("C");
        Assert.Equal(["C", "B", "A"], await Order());
        // Drop A directly below C, then C at the bottom.
        a = await client.PutAsync<DealDto>($"deals/{a.Id}/stage", new MoveDealRequest(a.Stage.Id, c.Id, null, a.Version));
        Assert.Equal(["C", "A", "B"], await Order());
        await client.PutAsync<DealDto>($"deals/{c.Id}/stage", new MoveDealRequest(c.Stage.Id, b.Id, null, c.Version));
        Assert.Equal(["A", "B", "C"], await Order());
        await client.PutAsync<DealDto>($"deals/{b.Id}/stage", new MoveDealRequest(b.Stage.Id, null, null, b.Version));
        Assert.Equal(["B", "A", "C"], await Order());

        async Task<IEnumerable<string>> Order() =>
            (await client.GetAsync<BoardDto>($"pipelines/{a.PipelineId}/board")).Columns[0].Deals.Select(d => d.Name);
    }

    [Fact]
    public async Task Winning_and_losing_close_the_deal_and_reopening_clears_it()
    {
        var client = await Api.NewClient().RegisterAsync();
        var won = await client.CreateDealAsync("Won", 300);
        won = await client.PutAsync<DealDto>($"deals/{won.Id}/outcome", new CloseDealRequest(true, null, won.Version));
        Assert.Equal((DealStatus.Won, 100), (won.Status, won.Probability));
        Assert.NotNull(won.ClosedAt);

        var lost = await client.CreateDealAsync("Lost", 200);
        lost = await client.PutAsync<DealDto>($"deals/{lost.Id}/outcome", new CloseDealRequest(false, "Too expensive", lost.Version));
        Assert.Equal((DealStatus.Lost, "Too expensive"), (lost.Status, lost.LostReason));

        var totals = (await client.GetAsync<DashboardDto>("dashboard?refresh=true")).Totals;
        Assert.Equal((1, 1, 300m, 50m), (totals.WonDeals, totals.LostDeals, totals.WonValue, totals.WinRate));

        var first = (await client.GetAsync<PipelineDto>($"pipelines/{lost.PipelineId}")).Stages[0];
        lost = await client.PutAsync<DealDto>($"deals/{lost.Id}/stage", new MoveDealRequest(first.Id, null, null, lost.Version));
        Assert.Equal((DealStatus.Open, null, null), (lost.Status, lost.ClosedAt, lost.LostReason));
    }

    [Fact]
    public async Task Foreign_currency_needs_a_rate_and_totals_use_the_organization_currency()
    {
        var client = await Api.NewClient().RegisterAsync();
        var request = new SaveDealRequest("Euro", null, null, 100, "EUR", null, null, null, null, null, null, 0);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.PostAsync("deals", request)).StatusCode);
        var deal = await client.PostAsync<DealDto>("deals", request with { ExchangeRate = 1.1m });
        Assert.Equal((100m, 110m), (deal.Value, deal.BaseValue));
        Assert.Equal(110m, (await client.GetAsync<DashboardDto>("dashboard?refresh=true")).Totals.OpenPipelineValue);
    }

    [Fact]
    public async Task Managers_can_reshape_pipelines_without_losing_history()
    {
        var owner = await Api.NewClient().RegisterAsync();
        var manager = await owner.InviteAsync(TenantRole.SalesManager);
        var pipeline = (await manager.GetAsync<List<PipelineDto>>("pipelines"))[0];
        await owner.CreateDealAsync();

        List<StageInput> Inputs(PipelineDto p) => p.Stages.Select(s => new StageInput(s.Id, s.Name, s.Probability, s.Kind)).ToList();
        var stages = Inputs(pipeline);
        stages.Insert(1, new StageInput(null, "Site visit", 20, StageKind.Open));
        var updated = await manager.PutAsync<PipelineDto>($"pipelines/{pipeline.Id}", new SavePipelineRequest("Renamed", true, stages));
        Assert.Equal("Site visit", updated.Stages[1].Name);

        // Qualification holds a deal; Discovery was never used.
        var withoutUsed = Inputs(updated).Where(s => s.Name != "Qualification").ToList();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await manager.PutAsync($"pipelines/{pipeline.Id}", new SavePipelineRequest("R", true, withoutUsed))).StatusCode);
        var withoutUnused = Inputs(updated).Where(s => s.Name != "Discovery").ToList();
        updated = await manager.PutAsync<PipelineDto>($"pipelines/{pipeline.Id}", new SavePipelineRequest("R", true, withoutUnused));
        Assert.Equal(6, updated.Stages.Count);
        var withoutWon = Inputs(updated).Where(s => s.Kind != StageKind.Won).ToList();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await manager.PutAsync($"pipelines/{pipeline.Id}", new SavePipelineRequest("R", true, withoutWon))).StatusCode);

        var second = await manager.PostAsync<PipelineDto>("pipelines", new SavePipelineRequest("Partners", true,
            [new(null, "New", 10, StageKind.Open), new(null, "Won", 100, StageKind.Won), new(null, "Lost", 0, StageKind.Lost)]));
        Assert.Equal([second.Id], (await manager.GetAsync<List<PipelineDto>>("pipelines")).Where(p => p.IsDefault).Select(p => p.Id));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await manager.DeleteAsync($"pipelines/{pipeline.Id}")).StatusCode);
    }

    [Fact]
    public async Task Contacts_keep_tags_and_companies_with_open_deals_cannot_be_archived()
    {
        var client = await Api.NewClient().RegisterAsync();
        var company = await client.CreateCompanyAsync("Northwind");
        var save = new SaveContactRequest("Tag", "Test", null, null, null, company.Id, new AddressDto("1 Road", "Oslo", null, null, "Norway"), null, ["VIP", "vip ", "renewal"], false, 0);
        var contact = await client.PostAsync<ContactDto>("contacts", save);
        Assert.Equal(["renewal", "vip"], contact.Tags);
        contact = await client.PutAsync<ContactDto>($"contacts/{contact.Id}", save with { Tags = ["renewal", "new"], Version = contact.Version });
        Assert.Equal(["new", "renewal"], contact.Tags);
        Assert.Equal("Oslo", contact.Address.City);
        Assert.Equal(1, (await client.GetAsync<PagedResult<ContactDto>>("contacts?tag=renewal")).TotalCount);
        Assert.Equal(1, (await client.GetAsync<CompanyDto>($"companies/{company.Id}")).ContactCount);

        await client.PostAsync<DealDto>("deals", new SaveDealRequest("Open", company.Id, contact.Id, 1, "USD", null, null, null, null, null, null, 0));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.DeleteAsync($"companies/{company.Id}")).StatusCode);
    }

    [Fact]
    public async Task Every_report_answers_and_exports()
    {
        var client = await Api.NewClient().RegisterAsync();
        await client.CreateLeadAsync();
        var deal = await client.CreateDealAsync("R", 700);
        await client.PutAsync<DealDto>($"deals/{deal.Id}/outcome", new CloseDealRequest(true, null, deal.Version));
        await client.CreateTaskAsync(dueAt: DateTimeOffset.UtcNow);

        foreach (var kind in Enum.GetValues<ReportKind>())
        {
            var report = await client.GetAsync<ReportResult>($"reports/{kind}?range=Quarter");
            Assert.All(report.Rows, row => Assert.Equal(report.Columns.Count, row.Count));
            var csv = await (await client.GetAsync($"reports/{kind}/export?range=Quarter")).Content.ReadAsStringAsync();
            Assert.StartsWith(report.Columns[0].Label, csv.TrimStart('\uFEFF'));
        }
        var revenue = await client.GetAsync<ReportResult>("reports/revenue?range=Today");
        Assert.Equal("700.00", revenue.Totals![2].ToString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.GetAsync("reports/revenue?range=Custom&from=2026-02-01&to=2026-01-01")).StatusCode);
    }
}
