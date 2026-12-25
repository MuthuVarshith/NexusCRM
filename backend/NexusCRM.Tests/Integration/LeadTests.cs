using System.Net;
using System.Text;
using NexusCRM.API.Controllers;
using NexusCRM.Application.Activities;
using NexusCRM.Application.Audit;
using NexusCRM.Application.Common;
using NexusCRM.Application.Customers;
using NexusCRM.Application.Deals;
using NexusCRM.Application.Leads;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Tests.Integration;

public class LeadTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    [Fact]
    public async Task A_lead_can_be_created_edited_and_archived_with_history()
    {
        var client = await Api.NewClient().RegisterAsync();
        var lead = await client.CreateLeadAsync("Before", "LENA@Example.Test ");
        Assert.Equal("lena@example.test", lead.Email);

        var updated = await client.PutAsync<LeadDto>($"leads/{lead.Id}", new UpdateLeadRequest(
            "Lena", "After", lead.Email, null, lead.CompanyName, "CTO", LeadSource.Referral, "Software", "Oslo", 80, null, lead.Version));
        Assert.Equal(("After", 80), (updated.LastName, updated.Score));

        var history = await client.GetAsync<List<AuditEntryDto>>($"leads/{lead.Id}/history");
        Assert.Equal(["Updated", "Created"], history.Select(h => h.Action));
        Assert.Contains(history[0].Changes, c => c is { Field: "LastName", From: "Before", To: "After" });

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"leads/{lead.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"leads/{lead.Id}")).StatusCode);
    }

    [Fact]
    public async Task A_stale_form_cannot_overwrite_a_newer_change()
    {
        var client = await Api.NewClient().RegisterAsync();
        var lead = await client.CreateLeadAsync();
        (await client.PutAsync($"leads/{lead.Id}/status", new ChangeLeadStatusRequest(LeadStatus.Contacted, lead.Version))).EnsureSuccessStatusCode();
        var stale = await client.PutAsync($"leads/{lead.Id}/status", new ChangeLeadStatusRequest(LeadStatus.Unqualified, lead.Version));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Contains("\"stale\"", await stale.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Lists_can_be_searched_filtered_sorted_and_paged()
    {
        var client = await Api.NewClient().RegisterAsync();
        for (var i = 0; i < 5; i++)
            await client.PostAsync<LeadDto>("leads", ApiClient.NewLead($"Person{i}") with { Score = i * 20, CompanyName = i % 2 == 0 ? "50%_off Ltd" : "Other" });

        var page = await client.GetAsync<PagedResult<LeadDto>>("leads?sort=-score&page=2&pageSize=2");
        Assert.Equal((5, 2), (page.TotalCount, page.Items.Count));
        Assert.Equal([40, 20], page.Items.Select(l => l.Score));
        Assert.Equal(2, (await client.GetAsync<PagedResult<LeadDto>>("leads?minScore=20&maxScore=40")).TotalCount);
        Assert.Equal(1, (await client.GetAsync<PagedResult<LeadDto>>("leads?search=PERSON3")).TotalCount);
        // Wildcards typed by the user are ordinary characters.
        Assert.Equal(3, (await client.GetAsync<PagedResult<LeadDto>>("leads?search=50%25_")).TotalCount);
        Assert.Equal(0, (await client.GetAsync<PagedResult<LeadDto>>("leads?search=5%25f")).TotalCount);
        Assert.Equal(5, (await client.GetAsync<PagedResult<LeadDto>>("leads?status=New&status=Contacted&sort=drop table")).TotalCount);
    }

    [Fact]
    public async Task Duplicates_are_reported_and_can_be_accepted_deliberately()
    {
        var owner = await Api.NewClient().RegisterAsync();
        var rep = await owner.InviteAsync(TenantRole.SalesRepresentative);
        await owner.CreateLeadAsync("Original", "same@example.test", owner.Me.Id);

        var response = await rep.PostAsync("leads", ApiClient.NewLead("Copy", "SAME@example.test"));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        // The representative learns that the lead is taken, not whose details it holds.
        Assert.DoesNotContain("Original", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Created, (await rep.PostAsync("leads", ApiClient.NewLead("Copy", "same@example.test") with { AllowDuplicate = true })).StatusCode);
    }

    [Fact]
    public async Task Converting_creates_linked_records_and_moves_the_conversation()
    {
        var client = await Api.NewClient().RegisterAsync();
        var lead = await client.CreateLeadAsync("Convert");
        await client.PostAsync<CreatedId>("notes", new SaveNoteRequest("Likes the product", lead.Id, null, null, null));
        var request = new ConvertLeadRequest(null, null, true, true, "First order", 2500, null, lead.Version);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.PostAsync($"leads/{lead.Id}/convert", request)).StatusCode);

        lead = await client.PutAsync<LeadDto>($"leads/{lead.Id}/status", new ChangeLeadStatusRequest(LeadStatus.Qualified, lead.Version));
        var result = await client.PostAsync<ConvertLeadResult>($"leads/{lead.Id}/convert", request with { Version = lead.Version });

        var contact = await client.GetAsync<ContactDto>($"contacts/{result.ContactId}");
        var deal = await client.GetAsync<DealDto>($"deals/{result.DealId}");
        Assert.Equal(("Convert", "Prospect Ltd"), (contact.LastName, contact.Company!.Name));
        Assert.Equal((2500m, "Qualification", contact.Id), (deal.Value, deal.Stage.Name, deal.Contact!.Id));
        Assert.Equal(1, (await client.GetAsync<PagedResult<TimelineItemDto>>($"activities?contactId={contact.Id}")).TotalCount);

        var converted = await client.GetAsync<LeadDto>($"leads/{lead.Id}");
        Assert.Equal(LeadStatus.Converted, converted.Status);
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await client.PutAsync($"leads/{lead.Id}/status", new ChangeLeadStatusRequest(LeadStatus.New, converted.Version))).StatusCode);
    }

    [Fact]
    public async Task A_failed_conversion_leaves_nothing_behind()
    {
        var client = await Api.NewClient().RegisterAsync();
        var lead = await client.PostAsync<LeadDto>("leads", ApiClient.NewLead("Partial") with { CompanyName = null });
        lead = await client.PutAsync<LeadDto>($"leads/{lead.Id}/status", new ChangeLeadStatusRequest(LeadStatus.Qualified, lead.Version));
        var response = await client.PostAsync($"leads/{lead.Id}/convert", new ConvertLeadRequest(null, null, true, true, "D", 1, null, lead.Version));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(0, (await client.GetAsync<PagedResult<ContactDto>>("contacts")).TotalCount);
        Assert.Equal(0, (await client.GetAsync<PagedResult<DealDto>>("deals")).TotalCount);
    }

    [Fact]
    public async Task Bulk_changes_skip_what_cannot_change()
    {
        var client = await Api.NewClient().RegisterAsync();
        var one = await client.CreateLeadAsync("One");
        var two = await client.CreateLeadAsync("Two");
        var result = await client.PostAsync<BulkResult>("leads/bulk",
            new BulkUpdateLeadsRequest([one.Id, two.Id, Guid.NewGuid()], LeadStatus.Contacted, client.Me.Id, false));
        Assert.Equal(new BulkResult(2, 1), result);
        Assert.Equal(2, (await client.GetAsync<PagedResult<LeadDto>>($"leads?status=Contacted&ownerId={client.Me.Id}")).TotalCount);
    }

    [Fact]
    public async Task Import_keeps_good_rows_and_explains_the_others()
    {
        var client = await Api.NewClient().RegisterAsync();
        await client.CreateLeadAsync("Existing", "known@example.test");
        const string csv = """
            First Name,last_name,Email,Company,Source,Score
            Ada,Quist,ada@example.test,"Quist, Sons & Co",Cold Call,70
            Ben,Known,known@example.test,,,
            Cid,,cid@example.test,,,
            Dee,Twice,ada@example.test,,,
            Eve,Badscore,,,,lots
            """;
        var result = await client.PostAsync<ImportResult>("leads/import", Upload(csv, "leads.csv"));
        Assert.Equal((1, 2), (result.Imported, result.Duplicates));
        Assert.Equal([4, 6], result.Errors.Select(e => e.Line));

        var ada = (await client.GetAsync<PagedResult<LeadDto>>("leads?search=Quist")).Items.Single();
        Assert.Equal(("Quist, Sons & Co", LeadSource.ColdCall, 70, null), (ada.CompanyName, ada.Source, ada.Score, ada.Owner));
    }

    [Theory]
    [InlineData("First name,Last name\nA,B", "leads.exe")]
    [InlineData("First name,Last name\nA,\0B", "leads.csv")]
    [InlineData("Name\nA", "leads.csv")]
    [InlineData("", "leads.csv")]
    public async Task Import_refuses_files_that_are_not_lead_lists(string content, string name)
    {
        var client = await Api.NewClient().RegisterAsync();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.PostAsync("leads/import", Upload(content, name))).StatusCode);
    }

    [Fact]
    public async Task Exports_cannot_smuggle_spreadsheet_formulas()
    {
        var client = await Api.NewClient().RegisterAsync();
        await client.CreateLeadAsync("=HYPERLINK(\"http://evil.test\")");
        var csv = await (await client.GetAsync("leads/export")).Content.ReadAsStringAsync();
        Assert.Contains("'=HYPERLINK", csv);
    }

    private static MultipartFormDataContent Upload(string content, string name) =>
        new() { { new ByteArrayContent(Encoding.UTF8.GetBytes(content)), "file", name } };
}
