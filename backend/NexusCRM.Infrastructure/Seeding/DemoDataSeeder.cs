using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Auth;
using NexusCRM.Application.Automation;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;
using NexusCRM.Domain.Tenancy;
using NexusCRM.Infrastructure.Persistence;

namespace NexusCRM.Infrastructure.Seeding;

/// <summary>
/// Fills one organization with a year of believable, invented sales data for development and demonstrations.
/// Deterministic, so screenshots and manual checks can be repeated. Never runs in production, except in the hosted demo.
/// </summary>
public class DemoDataSeeder(AppDbContext db, UserManager<User> users, WorkContext work, TimeProvider clock)
{
    public const string Password = "demo-password-2026";
    private readonly Random _random = new(2026);

    private static readonly (string First, string Last, TenantRole Role, string Title)[] People =
    [
        ("Maya", "Okafor", TenantRole.Owner, "Founder"),
        ("Tomas", "Lindqvist", TenantRole.Admin, "Operations lead"),
        ("Priya", "Raman", TenantRole.SalesManager, "Head of sales"),
        ("Daniel", "Ferreira", TenantRole.SalesRepresentative, "Account executive"),
        ("Aiko", "Tanaka", TenantRole.SalesRepresentative, "Account executive"),
        ("Leila", "Haddad", TenantRole.SalesRepresentative, "Account executive"),
        ("Owen", "Brandt", TenantRole.SupportAgent, "Customer support")
    ];

    private static readonly (string Name, string Industry, string City, string Country, int Employees)[] CompanyData =
    [
        ("Harbourline Freight", "Logistics", "Rotterdam", "Netherlands", 420), ("Juniper & Slate", "Architecture", "Bristol", "United Kingdom", 38),
        ("Copperfield Dairy", "Food production", "Cork", "Ireland", 160), ("Northwind Instruments", "Manufacturing", "Gothenburg", "Sweden", 275),
        ("Solace Clinics", "Healthcare", "Lisbon", "Portugal", 510), ("Tallgrass Energy Co-op", "Energy", "Omaha", "United States", 95),
        ("Pelican Print Works", "Printing", "Chennai", "India", 64), ("Meridian Schools Trust", "Education", "Leeds", "United Kingdom", 730),
        ("Kestrel Outdoor", "Retail", "Denver", "United States", 210), ("Bluefin Analytics", "Software", "Singapore", "Singapore", 48),
        ("Orchard Lane Hotels", "Hospitality", "Hobart", "Australia", 340), ("Vantage Rail Systems", "Transport", "Lyon", "France", 880),
        ("Saffron Street Foods", "Food production", "Mumbai", "India", 120), ("Granite Peak Insurance", "Insurance", "Calgary", "Canada", 1500),
        ("Lantern Media", "Media", "Berlin", "Germany", 55), ("Fernbank Laboratories", "Life sciences", "Basel", "Switzerland", 290)
    ];

    private static readonly string[] FirstNames =
        ["Ana", "Victor", "Grace", "Samir", "Elena", "Noah", "Ingrid", "Kofi", "Rosa", "Hugo", "Mei", "Patrick", "Zara", "Luca", "Farah", "Jonas", "Amara", "Felix", "Nadia", "Theo"];
    private static readonly string[] LastNames =
        ["Moreau", "Santos", "Whitfield", "Nair", "Kowalski", "Adeyemi", "Larsen", "Mensah", "Vega", "Bauer", "Lin", "Doyle", "Khan", "Romano", "Aziz", "Winter", "Obi", "Keller", "Petrova", "Hart"];
    private static readonly string[] Titles = ["Operations manager", "Procurement lead", "IT director", "Finance director", "Managing director", "Office manager"];
    private static readonly string[] DealKinds = ["Annual licence", "Pilot programme", "Fleet rollout", "Support contract", "Team expansion", "Platform migration"];

    public async Task<bool> SeedAsync(Guid tenantId, CancellationToken ct)
    {
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == "MAYA@LARKSPUR.EXAMPLE", ct)) return false;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var members = new List<User>();
        foreach (var (first, last, _, title) in People)
        {
            var email = $"{first}@larkspur.example".ToLowerInvariant();
            var user = new User { UserName = email, Email = email, EmailConfirmed = true, FirstName = first, LastName = last, JobTitle = title };
            (await users.CreateAsync(user, Password)).ThrowIfFailed();
            members.Add(user);
        }
        work.SetUser(members[0].Id, null);

        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Larkspur Supply", Slug = "larkspur-supply", Industry = "Business equipment", Currency = "USD", TimeZone = "Europe/London" });
        db.Memberships.AddRange(members.Select((m, i) => new TenantMembership { UserId = m.Id, Role = People[i].Role }));
        var pipeline = Pipeline.CreateDefault();
        db.Pipelines.Add(pipeline);
        db.Workflows.AddRange(StarterWorkflows.Create(members[0].Id));
        await db.SaveChangesAsync(ct);

        var team = new Team { Name = "New business", Description = "Leads and first contracts" };
        team.Members.AddRange(members.Skip(2).Take(4).Select((m, i) => new TeamMember { TeamId = team.Id, UserId = m.Id, IsLead = i == 0 }));
        db.Teams.Add(team);

        var reps = members.Skip(3).Take(3).ToList();
        var companies = AddCompanies(reps);
        var contacts = AddContacts(companies, reps);
        AddDeals(pipeline, contacts, reps);
        AddLeads(contacts, reps);
        await db.SaveChangesAsync(ct);
        AddEngagement(contacts, reps);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private T Pick<T>(IReadOnlyList<T> items) => items[_random.Next(items.Count)];

    private DateTimeOffset DaysAgo(double days) => clock.GetUtcNow().AddDays(-days);

    private List<Company> AddCompanies(List<User> reps)
    {
        var companies = CompanyData.Select((c, i) => new Company
        {
            Name = c.Name,
            Industry = c.Industry,
            Website = $"https://{c.Name.ToLowerInvariant().Replace(" & ", "-").Replace(' ', '-')}.example",
            EmployeeCount = c.Employees,
            AnnualRevenue = c.Employees * 145_000m,
            Email = $"hello@{c.Name.Split(' ')[0].ToLowerInvariant()}.example",
            Address = new Address { City = c.City, Country = c.Country },
            OwnerId = reps[i % reps.Count].Id,
            CreatedAt = DaysAgo(340 - i * 18)
        }).ToList();
        db.Companies.AddRange(companies);
        return companies;
    }

    private List<Contact> AddContacts(List<Company> companies, List<User> reps)
    {
        var tags = new[] { "decision maker", "newsletter", "renewal", "event 2026" }.Select(n => new Tag { Name = n }).ToList();
        db.Tags.AddRange(tags);
        var contacts = Enumerable.Range(0, 36).Select(i =>
        {
            var company = companies[i % companies.Count];
            var (first, last) = (FirstNames[i % 20], LastNames[(i * 7 + 3) % 20]);
            var contact = new Contact
            {
                FirstName = first,
                LastName = last,
                Email = $"{first}.{last}{i}@{company.Name.Split(' ')[0]}.example".ToLowerInvariant(),
                Phone = $"+1 555 01{i:00}",
                JobTitle = Titles[i % Titles.Length],
                CompanyId = company.Id,
                OwnerId = reps[i % reps.Count].Id,
                CreatedAt = DaysAgo(320 - i * 8)
            };
            contact.Tags.Add(new ContactTag { ContactId = contact.Id, TagId = tags[i % tags.Count].Id });
            return contact;
        }).ToList();
        db.Contacts.AddRange(contacts);
        return contacts;
    }

    private void AddDeals(Pipeline pipeline, List<Contact> contacts, List<User> reps)
    {
        var stages = pipeline.Stages.OrderBy(s => s.Position).ToList();
        for (var i = 0; i < 64; i++)
        {
            var contact = contacts[i % contacts.Count];
            var isClosed = i < 42;
            var createdDaysAgo = isClosed ? 350 - i * 8 : 60 - (i - 42) * 2.4;
            var owner = reps[_random.Next(10) switch { < 5 => 0, < 8 => 1, _ => 2 }];
            var deal = new Deal
            {
                Name = $"{Pick(DealKinds)}, {CompanyData[i % contacts.Count % CompanyData.Length].Name}",
                ContactId = contact.Id,
                CompanyId = contact.CompanyId,
                OwnerId = owner.Id,
                CreatedAt = DaysAgo(createdDaysAgo),
                BoardPosition = 1000 + i,
                ExpectedCloseDate = DateOnly.FromDateTime((isClosed ? DaysAgo(createdDaysAgo - 30) : DaysAgo(-5 - i)).UtcDateTime)
            };
            deal.SetValue(_random.Next(8, 180) * 500m, "USD", 1m);

            var moment = createdDaysAgo;
            var lastOpenStage = isClosed ? 3 : _random.Next(0, 4);
            for (var s = 0; s <= lastOpenStage; s++)
            {
                deal.MoveTo(stages[s], owner.Id, DaysAgo(moment));
                moment = Math.Max(0.2, moment - _random.Next(2, 7));
            }
            if (isClosed)
            {
                var won = _random.NextDouble() < 0.64;
                deal.MoveTo(won ? stages[4] : stages[5], owner.Id, DaysAgo(moment), won ? null : Pick(["Chose a competitor", "No budget this year", "Project cancelled"]));
            }
            db.Deals.Add(deal);
        }
    }

    private void AddLeads(List<Contact> contacts, List<User> reps)
    {
        var sources = Enum.GetValues<LeadSource>().Where(s => s is not (LeadSource.Import or LeadSource.Other)).ToList();
        for (var i = 0; i < 90; i++)
        {
            var (first, last) = (FirstNames[(i * 3 + 1) % 20], LastNames[(i * 11 + i / 20) % 20]);
            var created = 200 - i * 2.2;
            var lead = new Lead
            {
                FirstName = first,
                LastName = last,
                Email = $"{first}.{last}.{i}@prospect.example".ToLowerInvariant(),
                Phone = $"+44 20 7946 0{i:000}",
                CompanyName = $"{LastNames[(i * 5) % 20]} {Pick(["Trading", "Partners", "Group", "Studio", "Works"])}",
                JobTitle = Pick(Titles),
                Source = sources[_random.Next(sources.Count)],
                Industry = CompanyData[i % CompanyData.Length].Industry,
                Location = CompanyData[(i * 3) % CompanyData.Length].City,
                Score = _random.Next(10, 96),
                OwnerId = i % 11 == 0 ? null : Pick(reps).Id,
                CreatedAt = DaysAgo(Math.Max(0.1, created))
            };
            var status = _random.Next(10) switch { < 3 => LeadStatus.New, < 6 => LeadStatus.Contacted, < 9 => LeadStatus.Qualified, _ => LeadStatus.Unqualified };
            lead.ChangeStatus(status, DaysAgo(Math.Max(0.05, created - 3)));
            if (status == LeadStatus.Qualified && i % 2 == 0)
            {
                var contact = contacts[i % contacts.Count];
                lead.OwnerId ??= Pick(reps).Id;
                lead.MarkConverted(contact.Id, contact.CompanyId, null, DaysAgo(Math.Max(0.02, created - 9)));
            }
            db.Leads.Add(lead);
        }
    }

    private void AddEngagement(List<Contact> contacts, List<User> reps)
    {
        // One list per activity type, in the order of the enum: call, meeting, email, other interaction.
        string[][] subjects =
        [
            ["Introductory call", "Call about contract terms"], ["Product walkthrough", "Quarterly review"],
            ["Sent pricing summary", "Shared the updated proposal"], ["Met at a trade fair", "Asked for a reference"]
        ];
        string[] details = ["Interested in starting with one team.", "Asked for references from the same industry.", "Wants to compare the annual and monthly plans.", "Decision expected after the board meeting."];
        var deals = db.Deals.Local.ToList();
        for (var i = 0; i < 80; i++)
        {
            var contact = contacts[i % contacts.Count];
            db.Activities.Add(new Activity
            {
                Type = (ActivityType)(i % 4),
                Subject = subjects[i % 4][i / 4 % 2],
                Details = Pick(details),
                OccurredAt = DaysAgo(80 - i + 0.1),
                DurationMinutes = i % 4 == 2 ? null : _random.Next(2, 12) * 5,
                ContactId = contact.Id,
                CompanyId = contact.CompanyId,
                DealId = deals.LastOrDefault(d => d.ContactId == contact.Id)?.Id,
                CreatedById = Pick(reps).Id
            });
        }
        string[] titles = ["Send revised proposal", "Call to confirm requirements", "Prepare demo agenda", "Check contract terms", "Share onboarding plan"];
        for (var i = 0; i < 30; i++)
        {
            var contact = contacts[(i * 5) % contacts.Count];
            var task = new CrmTask
            {
                Title = titles[i % titles.Length],
                Priority = (TaskPriority)(i % 4),
                AssigneeId = (i % 6 == 0 ? db.Memberships.Local.First(m => m.Role == TenantRole.Owner).UserId : reps[i % reps.Count].Id),
                CreatedById = work.UserId,
                ContactId = contact.Id,
                CompanyId = contact.CompanyId,
                CreatedAt = DaysAgo(20)
            };
            var due = clock.GetUtcNow().AddDays(i - 12).AddHours(3);
            task.Schedule(due, null);
            if (i < 9) task.Complete(due.AddHours(i % 3 == 0 ? 20 : -5));
            // Old alerts would otherwise all go off when the demo starts.
            if (due < clock.GetUtcNow()) task.OverdueRaisedAt = due;
            db.Tasks.Add(task);
        }
    }
}
