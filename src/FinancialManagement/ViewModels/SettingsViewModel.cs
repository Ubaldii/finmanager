namespace FinancialManagement.ViewModels;

public class SettingsViewModel
{
    public string ApiKey { get; init; } = string.Empty;
    public double DbSizeKb { get; init; }
    public int SnapshotCount { get; init; }
    public int OldSnapshotCount { get; init; }
}
