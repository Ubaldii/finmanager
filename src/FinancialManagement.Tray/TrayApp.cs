using System.Diagnostics;

namespace FinancialManagement.Tray;

public class TrayApp : ApplicationContext
{
    private readonly NotifyIcon _trayIcon;
    private readonly ToolStripMenuItem _openMenuItem;
    private readonly ToolStripMenuItem _stopMenuItem;
    private readonly ToolStripMenuItem _refreshPricesMenuItem;
    private readonly HttpClient _httpClient = new();
    private Process? _serverProcess;
    private bool _disposed;
    private readonly SynchronizationContext _syncCtx = SynchronizationContext.Current!;
    private const string AppUrl = "http://localhost:5000";

    public TrayApp()
    {
        _openMenuItem = new ToolStripMenuItem("Apri FinManager", null, OnOpen);
        _stopMenuItem = new ToolStripMenuItem("Ferma server", null, OnStop) { Enabled = false };
        _refreshPricesMenuItem = new ToolStripMenuItem("Aggiorna prezzi ora", null, OnRefreshPrices) { Enabled = false };

        var menu = new ContextMenuStrip();
        menu.Items.Add(_openMenuItem);
        menu.Items.Add(_stopMenuItem);
        menu.Items.Add(_refreshPricesMenuItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Esci", null, OnExit);

        _trayIcon = new NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "FinManager — Avvio...",
            ContextMenuStrip = menu,
            Visible = true,
        };

        _trayIcon.DoubleClick += OnOpen;

        StartServer();
    }

    private static Icon LoadIcon()
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, "icon.ico");
        return File.Exists(iconPath) ? new Icon(iconPath) : SystemIcons.Application;
    }

    private void StartServer()
    {
        try
        {
            var webRoot = FindWebProjectPath();
            if (webRoot is null)
            {
                SetStatus(false, "Progetto web non trovato");
                return;
            }

            var psi = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = $"run --project \"{webRoot}\" --urls {AppUrl}",
                WorkingDirectory = webRoot,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            _serverProcess = Process.Start(psi);

            if (_serverProcess is null)
            {
                SetStatus(false, "Impossibile avviare il server");
                return;
            }

            _serverProcess.EnableRaisingEvents = true;
            _serverProcess.Exited += (_, _) => SetStatus(false, "Server fermato");

            // Wait briefly then assume started
            Task.Delay(3000).ContinueWith(_ =>
            {
                if (_serverProcess is { HasExited: false })
                    SetStatus(true, "In esecuzione");
            });
        }
        catch (Exception ex)
        {
            SetStatus(false, $"Errore: {ex.Message}");
        }
    }

    private void SetStatus(bool running, string detail)
    {
        if (_disposed) return;
        _syncCtx.Post(_ =>
        {
            if (_disposed) return;
            _trayIcon.Text = $"FinManager — {detail}";
            _stopMenuItem.Enabled = running;
            _refreshPricesMenuItem.Enabled = running;
        }, null);
    }

    private static string? FindWebProjectPath()
    {
        var exe = AppContext.BaseDirectory;
        var current = new DirectoryInfo(exe);

        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "src", "FinancialManagement");
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "FinancialManagement.csproj")))
                return candidate;
            current = current.Parent;
        }

        return null;
    }

    private void OnOpen(object? sender, EventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(AppUrl) { UseShellExecute = true }); }
        catch { /* ignore */ }
    }

    private void OnStop(object? sender, EventArgs e)
    {
        StopServer();
        SetStatus(false, "Fermato");
    }

    private async void OnRefreshPrices(object? sender, EventArgs e)
    {
        _refreshPricesMenuItem.Enabled = false;
        _refreshPricesMenuItem.Text = "Aggiornamento...";
        try
        {
            var res = await _httpClient.PostAsync($"{AppUrl}/api/prices/refresh", null);
            var msg = res.IsSuccessStatusCode ? "Prezzi aggiornati." : "Aggiornamento fallito.";
            _trayIcon.ShowBalloonTip(3000, "FinManager", msg, res.IsSuccessStatusCode ? ToolTipIcon.Info : ToolTipIcon.Error);
        }
        catch
        {
            _trayIcon.ShowBalloonTip(3000, "FinManager", "Impossibile raggiungere il server.", ToolTipIcon.Error);
        }
        finally
        {
            _syncCtx.Post(_ =>
            {
                _refreshPricesMenuItem.Enabled = _stopMenuItem.Enabled;
                _refreshPricesMenuItem.Text = "Aggiorna prezzi ora";
            }, null);
        }
    }

    private void OnExit(object? sender, EventArgs e)
    {
        StopServer();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        Application.Exit();
    }

    private void StopServer()
    {
        if (_serverProcess is { HasExited: false })
        {
            try { _serverProcess.Kill(entireProcessTree: true); }
            catch { /* ignore */ }
            _serverProcess = null;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            StopServer();
            _trayIcon.Dispose();
            _httpClient.Dispose();
        }
        base.Dispose(disposing);
    }
}
