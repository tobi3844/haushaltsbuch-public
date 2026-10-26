using System.Text;

namespace Haushalt.Import;

/// <summary>
/// Writes every row that was not imported (or imported with a warning) as CSV.
/// The file is always written, so an empty log explicitly means "no problems".
/// </summary>
public static class ErrorLog
{
    public static void Write(string path, IEnumerable<ImportIssue> issues)
    {
        var sb = new StringBuilder();
        sb.AppendLine("blatt;zeile;art;grund;inhalt");
        foreach (var i in issues.OrderBy(i => i.Severity).ThenBy(i => i.Sheet).ThenBy(i => i.RowNumber))
            sb.AppendLine(string.Join(';', Quote(i.Sheet), i.RowNumber, SeverityText(i.Severity), Quote(i.Reason), Quote(i.RawContent)));

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        // UTF-8 with BOM so Excel opens umlauts correctly.
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    public static string SeverityText(IssueSeverity severity) => severity switch
    {
        IssueSeverity.Error => "nicht importiert",
        IssueSeverity.Warning => "importiert mit Warnung",
        IssueSeverity.AlreadyPresent => "bereits vorhanden",
        _ => severity.ToString(),
    };

    private static string Quote(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
}
