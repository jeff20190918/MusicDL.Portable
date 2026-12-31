using System.Diagnostics;

namespace MusicDL.Portable;

internal sealed class SearchProgressView : UserControl
{
    private sealed class SourceRow(DataGridViewRow row)
    {
        public DataGridViewRow Row { get; } = row;
        public string Status { get; set; } = "waiting";
        public long Started { get; set; }
        public double? Duration { get; set; }
    }

    private readonly Dictionary<string, SourceRow> _sources = new(StringComparer.Ordinal);
    private readonly Label _summary = new()
    {
        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true
    };
    private readonly Button _toggle = new() { Dock = DockStyle.Right, FlatStyle = FlatStyle.Flat };
    private readonly Panel _header = new() { Dock = DockStyle.Top };
    private readonly Panel _bar = new() { Dock = DockStyle.Top };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
        AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
        RowHeadersVisible = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BorderStyle = BorderStyle.None,
        ScrollBars = ScrollBars.Vertical, TabStop = false
    };
    private readonly ToolTip _tip = new();
    private bool _expanded;
    private bool _finished;
    private bool _failed;
    private int _done;
    private int _songs;
    private int _lastSecond = -1;
    public string SummaryText => _summary.Text;

    public SearchProgressView()
    {
        Dock = DockStyle.Top;
        Visible = false;
        BackColor = MainForm.SurfaceColor;
        ForeColor = MainForm.PrimaryTextColor;
        _header.Height = S(34);
        _header.Padding = new Padding(S(8), 0, S(4), 0);
        _summary.ForeColor = MainForm.PrimaryTextColor;
        _toggle.AutoSize = false;
        _toggle.Width = S(100);
        _toggle.BackColor = MainForm.SurfaceColor;
        _toggle.ForeColor = MainForm.PrimaryTextColor;
        _toggle.FlatAppearance.BorderColor = MainForm.BorderColor;
        _toggle.Click += (_, _) => SetExpanded(!_expanded);
        _header.Controls.Add(_summary);
        _header.Controls.Add(_toggle);
        _bar.Height = S(4);
        _bar.Paint += (_, e) =>
        {
            using var track = new SolidBrush(MainForm.BorderColor);
            using var fill = new SolidBrush(MainForm.AccentColor);
            e.Graphics.FillRectangle(track, _bar.ClientRectangle);
            if (_sources.Count > 0)
                e.Graphics.FillRectangle(fill, 0, 0, _bar.Width * _done / _sources.Count, _bar.Height);
        };
        _grid.EnableHeadersVisualStyles = false;
        _grid.ColumnHeadersHeight = S(25);
        _grid.RowTemplate.Height = S(22);
        AddColumn("音樂來源", 42);
        AddColumn("狀態", 22);
        AddColumn("結果數", 16);
        AddColumn("已用時間", 20);
        Controls.Add(_grid);
        Controls.Add(_bar);
        Controls.Add(_header);
        ApplyPalette();
        SetExpanded(false);
    }

    public void ApplyPalette()
    {
        BackColor = _header.BackColor = _summary.BackColor = _bar.BackColor = MainForm.SurfaceColor;
        ForeColor = _summary.ForeColor = _toggle.ForeColor = MainForm.PrimaryTextColor;
        _toggle.BackColor = MainForm.SurfaceColor;
        _toggle.FlatAppearance.BorderColor = MainForm.BorderColor;
        _toggle.FlatAppearance.MouseOverBackColor = MainForm.SelectionColor;
        _toggle.FlatAppearance.MouseDownBackColor = MainForm.SelectionColor;
        _grid.BackgroundColor = MainForm.SurfaceColor;
        _grid.GridColor = MainForm.BorderColor;
        _grid.DefaultCellStyle.BackColor = MainForm.SurfaceColor;
        _grid.DefaultCellStyle.ForeColor = MainForm.PrimaryTextColor;
        _grid.DefaultCellStyle.SelectionBackColor = MainForm.SelectionColor;
        _grid.DefaultCellStyle.SelectionForeColor = MainForm.PrimaryTextColor;
        _grid.AlternatingRowsDefaultCellStyle.BackColor = MainForm.AlternateRowColor;
        _grid.AlternatingRowsDefaultCellStyle.ForeColor = MainForm.PrimaryTextColor;
        _grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = MainForm.SelectionColor;
        _grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = MainForm.PrimaryTextColor;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = MainForm.HeaderColor;
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = MainForm.SecondaryTextColor;
        _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = MainForm.HeaderColor;
        _grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = MainForm.SecondaryTextColor;
        Invalidate(true);
    }

    private int S(int value) => Math.Max(1, (int)Math.Round(value * DeviceDpi / 96F));

    private void AddColumn(string text, float weight)
    {
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = UiLanguage.T(text), FillWeight = weight, MinimumWidth = S(35),
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
    }

    public void Begin(IEnumerable<(string Id, string Name)> sources)
    {
        _grid.Rows.Clear();
        _sources.Clear();
        _done = _songs = 0;
        _finished = _failed = false;
        _lastSecond = -1;
        foreach (var (id, name) in sources)
        {
            var index = _grid.Rows.Add(name, UiLanguage.T("等待搜尋"), "—", "—");
            _sources.Add(id, new SourceRow(_grid.Rows[index]));
        }
        Visible = true;
        SetExpanded(true);
        Tick(0);
    }

    public void UpdateSource(string id, string status, int count = 0, double? duration = null)
    {
        if (_finished || !_sources.TryGetValue(id, out var source)) return;
        if (source.Status is "complete" or "timeout" or "failed") return;
        source.Status = status;
        if (status == "searching")
        {
            source.Started = Stopwatch.GetTimestamp();
            source.Row.Cells[1].Value = UiLanguage.T("搜尋中");
        }
        else if (status is "complete" or "timeout" or "failed")
        {
            source.Duration = duration;
            _done++;
            _songs += count;
            source.Row.Cells[1].Value = UiLanguage.T(status switch
            {
                "complete" => "已完成",
                "timeout" => "逾時",
                _ => "搜尋失敗"
            });
            source.Row.Cells[2].Value = count.ToString();
            source.Row.Cells[3].Value = FormatTime(duration ?? 0);
            _bar.Invalidate();
        }
    }

    public void Tick(double elapsed)
    {
        var second = (int)elapsed;
        if (_lastSecond != second)
        {
            _lastSecond = second;
            foreach (var source in _sources.Values.Where(s => s.Status == "searching"))
                source.Row.Cells[3].Value = FormatTime(Stopwatch.GetElapsedTime(source.Started).TotalSeconds);
        }
        var summary = UiLanguage.T($"搜尋進度 {_done}/{_sources.Count}・找到 {_songs} 首・已用 {FormatTime(elapsed)}");
        var timeouts = _sources.Values.Count(s => s.Status == "timeout");
        var failures = _sources.Values.Count(s => s.Status == "failed");
        if (timeouts > 0 || failures > 0)
            summary += " · " + UiLanguage.T($"逾時 {timeouts} 個・失敗 {failures} 個");
        if (_finished) summary = UiLanguage.T(_failed ? "搜尋失敗" : "搜尋完成") + " · " + summary;
        var active = _sources.Values.Where(s => s.Status == "searching")
            .Select(s => Convert.ToString(s.Row.Cells[0].Value) ?? "").ToArray();
        var detail = active.Length == 0 ? "" : string.Join("、", active);
        var shortDetail = active.Length == 0 ? "" : " · " + string.Join("、", active.Take(2))
            + (active.Length > 2 ? $" +{active.Length - 2}" : "");
        _summary.Text = summary + shortDetail;
        _tip.SetToolTip(_summary, summary + (detail.Length == 0 ? "" : Environment.NewLine + detail));
    }

    public void Finish(bool success, double elapsed)
    {
        _finished = true;
        _failed = !success;
        foreach (var source in _sources.Values.Where(s => s.Status is "waiting" or "searching"))
        {
            source.Status = "unknown";
            source.Row.Cells[1].Value = UiLanguage.T("未回報");
        }
        Tick(elapsed);
        SetExpanded(false);
    }

    private void SetExpanded(bool expanded)
    {
        _expanded = expanded;
        _grid.Visible = expanded;
        _toggle.Text = UiLanguage.T(expanded ? "收合明細" : "展開明細");
        var buttonWidth = TextRenderer.MeasureText(_toggle.Text, _toggle.Font).Width + S(18);
        _toggle.Width = Math.Max(S(80), buttonWidth);
        var rows = Math.Min(5, Math.Max(1, _sources.Count));
        Height = S(34) + S(4) + (expanded ? S(25) + rows * S(22) : 0);
    }

    private static string FormatTime(double seconds)
    {
        var time = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return time.TotalHours >= 1 ? time.ToString(@"hh\:mm\:ss") : time.ToString(@"mm\:ss");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}
