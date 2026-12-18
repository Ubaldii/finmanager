using FinancialManagement.Data;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

// Copia di sicurezza del DB: un solo file, sovrascritto a ogni avvio e dopo ogni import.
// Usa VACUUM INTO, che scrive una copia coerente anche con il WAL aperto (niente -wal/-shm da copiare a parte).
// La copia nuova si scrive prima in un file temporaneo: se qualcosa va storto, il backup precedente resta intatto.
public class DbBackupService(AppDbContext db, ILogger<DbBackupService> logger, BackupTarget? defaultTarget = null)
{
    public const string FileName = "financial-backup.db";

    // Cartella dei backup: FinManager:BackupFolder se impostata; altrimenti OneDrive\FinManager-backup
    // se OneDrive è configurato sul PC; altrimenti la sottocartella backup accanto al DB.
    public static string ResolveFolder(string? configured, string dataFolder, string? oneDrive)
    {
        if (!string.IsNullOrWhiteSpace(configured)) return configured;
        if (!string.IsNullOrWhiteSpace(oneDrive)) return Path.Combine(oneDrive, "FinManager-backup");
        return Path.Combine(dataFolder, "backup");
    }

    // Backup verso la destinazione configurata all'avvio (nessuna in modalità demo).
    public Task<string?> BackupAsync() =>
        defaultTarget is null ? Task.FromResult<string?>(null) : BackupAsync(defaultTarget.DbPath, defaultTarget.Folder);

    public async Task<string?> BackupAsync(string dbPath, string backupFolder)
    {
        // Primo avvio: non c'è ancora niente da salvare.
        if (!File.Exists(dbPath) || new FileInfo(dbPath).Length == 0)
            return null;

        try
        {
            Directory.CreateDirectory(backupFolder);
            var target = Path.Combine(backupFolder, FileName);
            var temp = target + ".tmp";
            if (File.Exists(temp)) File.Delete(temp);

            await db.Database.ExecuteSqlAsync($"VACUUM INTO {temp}");
            File.Move(temp, target, overwrite: true);

            // Le copie datate delle versioni precedenti (financial-20261218-163057.db) non servono più.
            foreach (var old in Directory.GetFiles(backupFolder, "financial-2*.db"))
                File.Delete(old);

            logger.LogInformation("Backup del DB salvato in {Target}", target);
            return target;
        }
        catch (Exception ex)
        {
            // Un backup fallito non deve impedire di usare l'app.
            logger.LogWarning(ex, "Backup del DB non riuscito in {Folder}", backupFolder);
            return null;
        }
    }
}

public record BackupTarget(string DbPath, string Folder);
