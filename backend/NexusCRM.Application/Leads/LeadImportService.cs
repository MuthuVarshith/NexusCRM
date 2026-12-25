using System.Globalization;
using CsvHelper;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;

namespace NexusCRM.Application.Leads;

/// <summary>
/// Imports leads from CSV. Good rows are saved together; bad rows are reported by line number and duplicates are
/// skipped, so a corrected file can be uploaded again without creating anything twice. Imported leads start unassigned.
/// </summary>
public class LeadImportService(IAppDbContext db, EventRecorder events)
{
    public const int MaxRows = 5_000;
    public const int MaxBytes = 5 * 1024 * 1024;
    private const int MaxReportedErrors = 100;
    private static readonly LeadFieldsValidator Validator = new();

    public async Task<ImportResult> ImportAsync(Stream file, CancellationToken ct)
    {
        var errors = new List<ImportRowError>();
        var rows = await ReadAsync(file, errors, ct);

        var seenEmails = await ExistingAsync(rows.Select(r => Text.CleanEmail(r.Lead.Email)), l => l.Email, ct);
        var seenPhones = await ExistingAsync(rows.Select(r => Text.Clean(r.Lead.Phone)), l => l.Phone, ct);
        int imported = 0, duplicates = 0;

        foreach (var (line, row) in rows)
        {
            var validation = Validator.Validate(row);
            if (!validation.IsValid)
            {
                errors.Add(new(line, string.Join(" ", validation.Errors.Select(e => e.ErrorMessage))));
                continue;
            }

            var email = Text.CleanEmail(row.Email);
            var phone = Text.Clean(row.Phone);
            if ((email is not null && !seenEmails.Add(email)) | (phone is not null && !seenPhones.Add(phone)))
            {
                duplicates++;
                continue;
            }

            var lead = new Lead
            {
                FirstName = row.FirstName.Trim(),
                LastName = row.LastName.Trim(),
                Email = email,
                Phone = phone,
                CompanyName = Text.Clean(row.CompanyName),
                JobTitle = Text.Clean(row.JobTitle),
                Source = row.Source,
                Industry = Text.Clean(row.Industry),
                Location = Text.Clean(row.Location),
                Score = row.Score,
                Description = Text.Clean(row.Description)
            };
            db.Leads.Add(lead);
            events.Raise(CrmEventType.LeadCreated, RecordType.Lead, lead.Id);
            imported++;
        }

        await db.SaveChangesAsync(ct);
        return new ImportResult(imported, duplicates, errors.OrderBy(e => e.Line).Take(MaxReportedErrors).ToList());
    }

    private static async Task<List<(int Line, ILeadFields Lead)>> ReadAsync(
        Stream file, List<ImportRowError> errors, CancellationToken ct)
    {
        await using var csv = CsvReader.Create(file, new CsvReaderOptions
        {
            NormalizeHeaderName = Normalize,
            TrimWhitespace = true,
            TrackLineNumbers = true,
            IncludeValuesInExceptions = false,
            MaxRecordSize = 64 * 1024
        }, leaveOpen: true);

        try
        {
            return await ReadRowsAsync(csv, errors, ct);
        }
        catch (CsvFormatException)
        {
            throw new DomainException("The file could not be read as CSV. Check it for unbalanced quotes and try again.");
        }
    }

    private static async Task<List<(int Line, ILeadFields Lead)>> ReadRowsAsync(
        CsvReader csv, List<ImportRowError> errors, CancellationToken ct)
    {
        await csv.ReadHeaderAsync(ct);
        if (csv.Headers.Count == 0)
            throw new DomainException("The file is empty.");
        if (!csv.TryGetFieldIndex("firstname", out _) || !csv.TryGetFieldIndex("lastname", out _))
            throw new DomainException("The file needs \"First name\" and \"Last name\" columns in its first row.");

        var rows = new List<(int, ILeadFields)>();
        while (await csv.ReadAsync(ct))
        {
            var line = (int)csv.LineNumber;
            if (rows.Count + errors.Count >= MaxRows)
                throw new DomainException($"Import up to {MaxRows:N0} leads per file. Split this file and try again.");

            string? Get(string name) =>
                csv.TryGetFieldIndex(name, out var index) && index < csv.FieldCount ? Text.Clean(csv.GetString(index)) : null;

            var scoreText = Get("score");
            if (!int.TryParse(scoreText ?? "0", CultureInfo.InvariantCulture, out var score))
            {
                errors.Add(new(line, $"\"{scoreText}\" is not a valid score."));
                continue;
            }
            var source = Enum.TryParse<LeadSource>(Get("source")?.Replace(" ", ""), ignoreCase: true, out var parsed)
                && Enum.IsDefined(parsed) ? parsed : LeadSource.Import;

            rows.Add((line, new CreateLeadRequest(
                Get("firstname") ?? "", Get("lastname") ?? "", Get("email"), Get("phone"),
                Get("company") ?? Get("companyname"), Get("jobtitle"), source, Get("industry"), Get("location"), score,
                Get("description"), null, false)));
        }
        return rows;
    }

    private static string Normalize(string header) =>
        new(header.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private async Task<HashSet<string>> ExistingAsync(
        IEnumerable<string?> values, System.Linq.Expressions.Expression<Func<Lead, string?>> field, CancellationToken ct)
    {
        var wanted = values.OfType<string>().Distinct().ToList();
        if (wanted.Count == 0) return [];
        var existing = await db.Leads.Select(field).Where(v => v != null && wanted.Contains(v)).ToListAsync(ct);
        return existing.OfType<string>().ToHashSet();
    }
}
