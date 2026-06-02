using System.Diagnostics;
using System.Drawing;

namespace PCPaws;

internal sealed class TrayApp : ApplicationContext
{
    private readonly NotifyIcon _icon = new();
    private readonly KeyboardHook _hook = new();
    private readonly Form _anchor;
    private readonly string _configPath;

    private Detector _detector;
    private Config _config;
    private bool _paused;
    private bool _challengeOpen;
    private string? _lastTriggerText;
    private DateTime _lastTriggerAt;
    private IntPtr _iconHandle = IntPtr.Zero;

    public Config CurrentConfig => _config;

    public TrayApp(string configPath)
    {
        _configPath = configPath;
        _config = Config.LoadOrDefault(configPath);
        _detector = NewDetector(_config);

        // Hidden anchor form gives us a HWND on the UI thread for BeginInvoke marshalling.
        _anchor = new Form
        {
            ShowInTaskbar = false,
            FormBorderStyle = FormBorderStyle.None,
            WindowState = FormWindowState.Minimized,
            Opacity = 0,
            Visible = false,
        };
        _ = _anchor.Handle; // force creation

        _hook.KeyReceived += OnKey;

        var menu = new ContextMenuStrip();
        menu.Items.Add("PCPaws").Enabled = false;
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Pause detection", null, (_, _) => TogglePause());
        menu.Items.Add("Reload config", null, (_, _) => ReloadConfig());
        menu.Items.Add("Open config file", null, (_, _) => OpenConfig());
        menu.Items.Add("Show last trigger", null, (_, _) => ShowLastTrigger());
        menu.Items.Add("Test challenge", null, (_, _) => TestChallenge());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());

        ApplyTrayIcon();
        _icon.Text = "PCPaws";
        _icon.Visible = true;
        _icon.ContextMenuStrip = menu;

        _hook.Install();
    }

    private void ApplyTrayIcon()
    {
        var (icon, hIcon) = IconFactory.Build(32);
        var prev = _iconHandle;
        _icon.Icon = icon;
        _iconHandle = hIcon;
        IconFactory.Release(prev);
    }

    private Detector NewDetector(Config cfg)
    {
        var d = new Detector(cfg);
        d.Triggered += OnTriggered;
        return d;
    }

    private void OnKey(KeyEvent ev)
    {
        if (_paused || _challengeOpen) return;
        try { _detector.Push(ev); } catch { /* swallow — never break the hook */ }
    }

    private void TogglePause()
    {
        _paused = !_paused;
        _icon.ContextMenuStrip!.Items[2].Text = _paused ? "Resume detection" : "Pause detection";
        _icon.Text = _paused ? "PCPaws — paused" : "PCPaws";
        if (!_paused) _detector.Reset();
    }

    private void ReloadConfig()
    {
        try
        {
            _config = Config.LoadOrDefault(_configPath);
            KeyLayout.Use(KeyLayout.Parse(_config.Detection.Layout));
            ApplyTrayIcon();
            _detector = NewDetector(_config);
            _icon.ShowBalloonTip(1500, "PCPaws",
                $"Config reloaded (layout: {KeyLayout.Current}).", ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            _icon.ShowBalloonTip(3000, "PCPaws — config error", ex.Message, ToolTipIcon.Error);
        }
    }

    private void OpenConfig()
    {
        if (!File.Exists(_configPath))
        {
            _icon.ShowBalloonTip(3000, "PCPaws",
                $"Config file not found:\n{_configPath}", ToolTipIcon.Warning);
            return;
        }

        // Try the user's default association first. .toml usually has none,
        // so fall back to Notepad. As a last resort show "Open with..." so the
        // user can pick an editor.
        try
        {
            Process.Start(new ProcessStartInfo(_configPath) { UseShellExecute = true });
            return;
        }
        catch { /* no association — fall through */ }

        try
        {
            Process.Start(new ProcessStartInfo("notepad.exe", $"\"{_configPath}\"")
            {
                UseShellExecute = true,
            });
            return;
        }
        catch { /* fall through */ }

        try
        {
            Process.Start(new ProcessStartInfo("rundll32.exe",
                $"shell32.dll,OpenAs_RunDLL \"{_configPath}\"")
            {
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            _icon.ShowBalloonTip(3000, "PCPaws — open failed", ex.Message, ToolTipIcon.Error);
        }
    }

    private void TestChallenge()
        => OnTriggered(this, new DetectionEventArgs { Score = 999, Reasons = new[] { "manual test" } });

    private void OnTriggered(object? sender, DetectionEventArgs e)
    {
        _lastTriggerText = $"Score {e.Score:F2}: {string.Join(", ", e.Reasons)}";
        _lastTriggerAt = DateTime.Now;
        if (_challengeOpen) return;
        _challengeOpen = true;
        if (_config.Challenge.SuppressKeys) _hook.SuppressInput = true;
        _anchor.BeginInvoke(new Action(() => RunChallenge(e)));
    }

    private void ShowLastTrigger()
    {
        if (_lastTriggerText == null)
        {
            _icon.ShowBalloonTip(3000, "PCPaws",
                "No triggers since startup.", ToolTipIcon.Info);
            return;
        }
        var ago = DateTime.Now - _lastTriggerAt;
        var when = ago.TotalSeconds < 60
            ? $"{(int)ago.TotalSeconds}s ago"
            : ago.TotalMinutes < 60
                ? $"{(int)ago.TotalMinutes}m ago"
                : _lastTriggerAt.ToString("HH:mm:ss");
        _icon.ShowBalloonTip(5000, $"PCPaws — last trigger ({when})",
            _lastTriggerText, ToolTipIcon.Info);
    }

    private void RunChallenge(DetectionEventArgs e)
    {
        try
        {
            using var dlg = new ChallengeForm(
                _config.Challenge.TimeoutSeconds,
                $"Score {e.Score:F2}: {string.Join(", ", e.Reasons)}");
            dlg.ShowDialog();

            _hook.SuppressInput = false;

            if (!dlg.Passed)
                Native.LockWorkStation();
        }
        finally
        {
            _detector.Reset();
            _detector.NoteCooldown();
            _challengeOpen = false;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _icon.Visible = false;
            _icon.Dispose();
            _hook.Dispose();
            _anchor.Dispose();
            IconFactory.Release(_iconHandle);
        }
        base.Dispose(disposing);
    }
}
