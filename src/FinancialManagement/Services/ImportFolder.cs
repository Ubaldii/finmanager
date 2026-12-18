namespace FinancialManagement.Services;

// Cartella da cui l'import legge i CSV (di default Download, dove il browser salva l'export del broker).
// Leggere dal disco invece che da un upload permette di cancellare il file dopo un import riuscito:
// con un upload il browser manda solo il contenuto, non il percorso dell'originale.
public class ImportFolder(string path)
{
    public string Path { get; } = path;

    public static string ResolvePath(string? configured) =>
        string.IsNullOrWhiteSpace(configured)
            ? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")
            : configured;

    // I CSV della cartella, dal più recente. Solo il primo livello, niente sottocartelle.
    public IReadOnlyList<ImportFile> ListCsvFiles(int max = 20)
    {
        if (!Directory.Exists(Path)) return [];
        return new DirectoryInfo(Path).EnumerateFiles("*.csv", SearchOption.TopDirectoryOnly)
            .OrderByDescending(f => f.LastWriteTime)
            .Take(max)
            .Select(f => new ImportFile(f.Name, f.LastWriteTime, f.Length))
            .ToList();
    }

    // Percorso completo di un file della cartella, o null se il nome non è un CSV che sta proprio lì
    // (niente "..\", percorsi assoluti o altre estensioni).
    public string? Resolve(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name != System.IO.Path.GetFileName(name)
            || !name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            return null;
        var full = System.IO.Path.Combine(Path, name);
        return File.Exists(full) ? full : null;
    }

    public bool Delete(string name)
    {
        var full = Resolve(name);
        if (full is null) return false;
        File.Delete(full);
        return true;
    }
}

public record ImportFile(string Name, DateTime Modified, long Size);
