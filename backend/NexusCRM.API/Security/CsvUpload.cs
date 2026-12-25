using NexusCRM.Domain.Common;

namespace NexusCRM.API.Security;

public static class CsvUpload
{
    /// <summary>
    /// Checks an upload before it is parsed. The content type sent by the browser is not trusted; the content itself
    /// is. Files are read from memory and never stored, so their names are never used as paths.
    /// </summary>
    public static async Task<Stream> OpenAsync(IFormFile? file, long maxBytes, CancellationToken ct)
    {
        if (file is null || file.Length == 0) throw new DomainException("Choose a CSV file that is not empty.");
        if (file.Length > maxBytes) throw new DomainException($"The file is larger than {maxBytes / 1024 / 1024} MB.");
        if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            throw new DomainException("Choose a file that ends in .csv.");

        var content = new MemoryStream((int)file.Length);
        await file.CopyToAsync(content, ct);
        if (content.GetBuffer().AsSpan(0, (int)content.Length).Contains((byte)0))
            throw new DomainException("This is not a text file. Export the sheet as CSV (UTF-8) and try again.");
        content.Position = 0;
        return content;
    }
}
