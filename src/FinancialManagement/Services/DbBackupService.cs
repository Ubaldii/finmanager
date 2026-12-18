using FinancialManagement.Data;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

// Copia di sicurezza del DB a ogni avvio: un file datato per avvio, tenendo solo gli ultimi.
// Usa VACUUM INTO, che scrive una copia coerente anche con il WAL aperto (niente -wal/-shm da copiare a parte).
public class DbBackupService(AppDbContext db, ILogger<DbBackupService> logger)
{
    public const int DefaultKeep = 30;
    private const string Prefix = "financial-";

    // Cartella dei backup: FinManager:BackupFolder se impostata; altrimenti OneDrive\FinManager-backup
    // se OneDrive è configurato sul PC; altrimenti la sottocartella backup accanto al DB.
    public static string ResolveFolder(string? configured, string dataFolder, string? oneDrive)
    {
        if (!string.IsNullOrWhiteSpace(configured)) return configured;
        if (!string.IsNullOrWhiteSpace(oneDrive)) return Path.Combine(oneDrive, "FinManager-backup");
        return Path.Combine(dataFolder, "backup");
    }

    public async Task<string?> BackupAsync(string dbPath, string backupFolder, int keep = DefaultKeep, DateTime? now = null)
    {
        // Primo avvio: non c'è ancora niente da salvare.
        if (!File.Exists(dbPath) || new FileInfo(dbPath).Length == 0)
            return null;

        try
        {
            Directory.CreateDirectory(backupFolder);
            var target = Path.Combine(backupFolder, $"{Prefix}{(now ?? DateTime.Now):yyyyMMdd-HHmmss}.db");
            if (File.Exists(target)) return target;

            await db.Database.ExecuteSqlRawAsync($"VACUUM INTO '{target.Replace("'", "''")}'");

            foreach (var old in Directory.GetFiles(backupFolder, $"{Prefix}*.db")
                         .OrderByDescending(Path.GetFileName, StringComparer.Ordinal)
                         .Skip(keep))
                File.Delete(old);

            logger.LogInformation("Backup del DB salvato in {Target}", target);
            return target;
        }
        catch (Exception ex)
        {
            // Un backup fallito non deve impedire di aprire l'app.
            logger.LogWarning(ex, "Backup del DB non riuscito in {Folder}", backupFolder);
            return null;
        }
    }
}
