using System.Drawing;

namespace PCPaws;

internal sealed class ChallengeForm : Form
{
    private readonly System.Windows.Forms.Timer _timer = new();
    private int _remaining;
    private readonly Label _countdown = new();
    private readonly Button _button = new();

    public bool Passed { get; private set; }

    public ChallengeForm(int timeoutSeconds, string reason)
    {
        _remaining = Math.Max(1, timeoutSeconds);

        Text = "PCPaws — possible cat detected";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        ShowInTaskbar = true;
        MinimizeBox = false;
        MaximizeBox = false;
        ControlBox = false;
        KeyPreview = false;
        ClientSize = new Size(460, 200);
        BackColor = Color.FromArgb(30, 30, 30);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10F);

        var info = new Label
        {
            Text = "Suspicious keyboard activity detected.\n" + reason,
            AutoSize = false,
            Top = 12,
            Left = 16,
            Width = ClientSize.Width - 32,
            Height = 60,
        };

        _countdown.AutoSize = false;
        _countdown.TextAlign = ContentAlignment.MiddleCenter;
        _countdown.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        _countdown.Top = 78;
        _countdown.Left = 16;
        _countdown.Width = ClientSize.Width - 32;
        _countdown.Height = 26;
        UpdateCountdown();

        _button.Text = "I am not a cat";
        _button.AutoSize = false;
        _button.Width = 220;
        _button.Height = 48;
        _button.Top = 120;
        _button.Left = (ClientSize.Width - 220) / 2;
        _button.FlatStyle = FlatStyle.Flat;
        _button.BackColor = Color.FromArgb(0, 122, 204);
        _button.ForeColor = Color.White;
        _button.FlatAppearance.BorderSize = 0;
        _button.TabStop = false;
        _button.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                Passed = true;
                _timer.Stop();
                Close();
            }
        };

        Controls.Add(info);
        Controls.Add(_countdown);
        Controls.Add(_button);

        _timer.Interval = 1000;
        _timer.Tick += (_, _) =>
        {
            _remaining--;
            UpdateCountdown();
            if (_remaining <= 0)
            {
                _timer.Stop();
                Close();
            }
        };
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Native.SetForegroundWindow(Handle);
        Activate();
        BringToFront();
        _timer.Start();
    }

    // Swallow every keystroke — the user must click with the mouse.
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) => true;
    protected override bool ProcessDialogKey(Keys keyData) => true;

    private void UpdateCountdown()
        => _countdown.Text = $"Click within {_remaining}s or the workstation will lock.";
}
