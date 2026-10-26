using Haushalt.Import;

// Usage (from the repository root):
//   dotnet run --project src/Haushalt.Import -- [--input data/export.xlsx] [--db data/haushalt.db]
//       [--mapping data/mapping.json] [--errors data/import-fehler.csv] [--report docs/abgleich.md]
//       [--backups data/backups]
// Exit codes: 0 = ok, 1 = import aborted, 2 = imported, but rows were rejected (see error log).

var settings = new Dictionary<string, string>
{
    ["--input"] = "data/export.xlsx",
    ["--db"] = "data/haushalt.db",
    ["--mapping"] = "data/mapping.json",
    ["--errors"] = "data/import-fehler.csv",
    ["--report"] = "docs/abgleich.md",
    ["--backups"] = "data/backups",
};

for (var i = 0; i < args.Length; i++)
{
    if (!settings.ContainsKey(args[i]) || i + 1 >= args.Length)
    {
        Console.Error.WriteLine($"Unbekanntes oder unvollständiges Argument: {args[i]}");
        Console.Error.WriteLine($"Erlaubt: {string.Join(", ", settings.Keys)}");
        return 1;
    }

    settings[args[i]] = args[++i];
}

var options = new ImportOptions(
    settings["--input"], settings["--db"], settings["--mapping"], settings["--errors"], settings["--report"], settings["--backups"]);

if (!File.Exists(options.InputPath))
{
    Console.Error.WriteLine($"Export nicht gefunden: {options.InputPath}");
    return 1;
}

ImportResult result;
try
{
    result = Importer.Run(options);
}
catch (ExportFormatException ex)
{
    Console.Error.WriteLine($"Import abgebrochen, Datenbank unverändert: {ex.Message}");
    return 1;
}

foreach (var s in result.Export.Sheets)
    Console.WriteLine($"{s.Sheet,-14} {s.DataRows,6} Datenzeilen gelesen");
foreach (var a in result.MappingAdditions)
    Console.WriteLine($"Mapping ergänzt: {a}");
if (result.BackupPath is not null)
    Console.WriteLine($"Backup:           {result.BackupPath}");
Console.WriteLine($"Neu importiert:   {result.Inserted}");
Console.WriteLine($"Bereits vorhanden:{result.AlreadyPresent,6}");
Console.WriteLine($"Nicht importiert: {result.Errors} (siehe {options.ErrorLogPath})");
Console.WriteLine($"Abgleich:         {options.ReportPath} -> {(result.Reconciliation.AllChecksOk ? "OK" : "ABWEICHUNG")}");

return result.Errors > 0 || !result.Reconciliation.AllChecksOk ? 2 : 0;
