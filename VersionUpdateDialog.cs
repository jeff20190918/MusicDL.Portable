using System.Diagnostics;

namespace MusicDL.Portable;

internal sealed class VersionUpdateDialog : Form
{
    private readonly Func<VersionUpdateDialog, Task> _check;
    private Uri? _releaseUri;
    internal Label StatusLabel { get; }
    internal Button CheckButton { get; }

    internal VersionUpdateDialog(string version, Uri? releaseUri, Func<VersionUpdateDialog, Task> check)
    {
        _check = check;
        _releaseUri = releaseUri;
        Text = UiLanguage.T("版本更新");
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = MainForm.CanvasColor;
        ForeColor = MainForm.PrimaryTextColor;
        Font = SystemFonts.MessageBoxFont;
        Padding = new Padding(18);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4,
            BackColor = BackColor, Margin = Padding.Empty
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var title = new Label
        {
            Text = UiLanguage.T("版本更新"), AutoSize = true,
            Font = new Font(Font, FontStyle.Bold), ForeColor = ForeColor,
            Margin = new Padding(0, 0, 0, 14)
        };
        var current = new Label
        {
            Text = UiLanguage.T($"目前 APP 版本：{version}"), AutoSize = true,
            ForeColor = ForeColor, Margin = new Padding(0, 0, 0, 10)
        };
        StatusLabel = new Label
        {
            Text = UiLanguage.T("正在檢查 GitHub Releases…"), AutoSize = true,
            MaximumSize = new Size(390, 0), ForeColor = MainForm.SecondaryTextColor,
            Margin = new Padding(0, 0, 0, 16)
        };
        CheckButton = CreateButton("檢查 APP 更新", false);
        var open = _openButton = CreateButton("開啟版本下載頁", true);
        open.Enabled = _releaseUri is not null;
        CheckButton.Click += async (_, _) => await _check(this);
        open.Click += (_, _) =>
        {
            if (_releaseUri is null) return;
            try { Process.Start(new ProcessStartInfo(_releaseUri.AbsoluteUri) { UseShellExecute = true }); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                SetStatus("無法開啟版本下載頁。");
            }
        };
        var buttons = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight, WrapContents = false,
            Anchor = AnchorStyles.Right, Margin = Padding.Empty, BackColor = BackColor
        };
        buttons.Controls.Add(CheckButton);
        buttons.Controls.Add(open);
        layout.Controls.Add(title, 0, 0);
        layout.Controls.Add(current, 0, 1);
        layout.Controls.Add(StatusLabel, 0, 2);
        layout.Controls.Add(buttons, 0, 3);
        Controls.Add(layout);
        ClientSize = new Size(410, 176);
        Shown += async (_, _) => await _check(this);
        CancelButton = null;
    }

    private Button CreateButton(string text, bool primary)
    {
        var accent = MainForm.AccentColor;
        var button = new Button
        {
            Text = UiLanguage.T(text), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(12, 5, 12, 5), Margin = new Padding(6, 0, 0, 0),
            FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false,
            BackColor = primary ? accent : MainForm.SurfaceColor,
            ForeColor = primary ? (accent.GetBrightness() > 0.55f ? Color.FromArgb(15, 35, 40) : Color.White) : MainForm.PrimaryTextColor
        };
        button.FlatAppearance.BorderColor = primary ? accent : MainForm.BorderColor;
        button.FlatAppearance.BorderSize = 1;
        return button;
    }

    private Button? _openButton;
    internal void SetReleaseUri(Uri uri)
    {
        _releaseUri = uri;
        if (_openButton is not null) _openButton.Enabled = true;
    }

    internal void SetStatus(string text)
    {
        if (!IsDisposed) StatusLabel.Text = UiLanguage.T(text);
    }
}
