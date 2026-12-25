using System.Globalization;
using System.Text;

namespace NexusCRM.Application.Common;

public record FileContent(byte[] Bytes, string FileName, string ContentType);

public static class Csv
{
    public static FileContent Write(string fileName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<object?>> rows)
    {
        var csv = new StringBuilder();
        csv.AppendJoin(',', headers.Select(Cell)).Append("\r\n");
        foreach (var row in rows) csv.AppendJoin(',', row.Select(Cell)).Append("\r\n");

        // The byte order mark makes Excel read the file as UTF-8.
        return new FileContent([.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(csv.ToString())], fileName, "text/csv");
    }

    public static string Cell(object? value)
    {
        var text = value switch
        {
            null => "",
            string s => NeutralizeFormula(s),
            DateTimeOffset d => d.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? ""
        };
        return text.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
    }

    /// <summary>
    /// Spreadsheets run cells that start with these characters as formulas. Exports contain text typed by
    /// strangers (web leads), so such cells are prefixed with an apostrophe. Phone numbers are left alone.
    /// </summary>
    private static string NeutralizeFormula(string text)
    {
        if (text.Length == 0 || text[0] is not ('=' or '+' or '-' or '@' or '\t' or '\r')) return text;
        var isPhoneNumber = text[0] == '+' && text.Skip(1).All(c => char.IsDigit(c) || c is ' ' or '(' or ')' or '-');
        return isPhoneNumber ? text : "'" + text;
    }
}
