namespace MusicDL.Portable;

internal sealed record LocalAudioTrack(string Path, LoudnessMeasurement? Measurement);

internal sealed class LoudnessManagerView : UserControl
{
    public event Action<IReadOnlyList<LocalAudioTrack>, int>? PlayRequested;
    private sealed record Entry(string Path, LoudnessMeasurement Measurement, long Length, DateTime Modified);
    private readonly TextBox _folder = new() { ReadOnly = true, BorderStyle = BorderStyle.None, AutoSize = false, Dock = DockStyle.Fill };
    private readonly LoudnessLevelSelector _target = new();
    private readonly AudioSampleRateSelector _sampleRate = new();
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = true,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BorderStyle = BorderStyle.None
    };
    private readonly IconButton _browse = new() { Text = "選擇資料夾", Glyph = PlayerGlyph.Folder, Outline = true };
    private readonly IconButton _play = new() { Text = "試聽選取", Glyph = PlayerGlyph.Play, Outline = true, Enabled = false };
    private readonly IconButton _reanalyze = new() { Text = "重新分析選取", Glyph = PlayerGlyph.Search, Outline = true, Enabled = false };
    private readonly IconButton _apply = new() { Text = "調整全部", Glyph = PlayerGlyph.CheckAll, Outline = true, Enabled = false };
    private readonly IconButton _selected = new() { Text = "調整選取", Glyph = PlayerGlyph.CheckAll, Outline = true, Enabled = false };
    private readonly IconButton _cancel = new() { Text = "取消作業", Glyph = PlayerGlyph.ClearSelection, Outline = true, Enabled = false };
    private readonly Label _status = new() { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly LoudnessProgress _progress = new() { Dock = DockStyle.Fill };
    private CancellationTokenSource? _cancellation;
    public event EventHandler? TargetChanged;
    public event EventHandler? SampleRateChanged;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal decimal Target
    {
        get => _target.Value;
        set { if (_target.Value != value) _target.Value = value; }
    }

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int? SampleRate
    {
        get => _sampleRate.SampleRate;
        set => _sampleRate.SampleRate = value;
    }

    public LoudnessManagerView()
    {
        Dock = DockStyle.Fill;
        BackColor = MainForm.CanvasColor;
        ForeColor = MainForm.PrimaryTextColor;
        foreach (var button in new[] { _browse, _play, _reanalyze, _apply, _selected, _cancel })
        {
            button.Width = TextRenderer.MeasureText(UiLanguage.T(button.Text), Font).Width + Math.Max(48, Font.Height * 4);
            button.Height = Math.Max(26, Font.Height + 8);
        }
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), ColumnCount = 1, RowCount = 5 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 12));
        var folderRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, _browse.Width + 8));
        var folderField = new MainForm.RoundedFieldPanel
        {
            Dock = DockStyle.Fill, BackColor = MainForm.InputColor, Padding = new Padding(9, 8, 9, 8),
            Margin = new Padding(3)
        };
        _folder.BackColor = MainForm.InputColor;
        _folder.ForeColor = MainForm.PrimaryTextColor;
        folderField.Controls.Add(_folder);
        folderRow.Controls.Add(folderField, 0, 0);
        folderRow.Controls.Add(_browse, 1, 0);
        layout.Controls.Add(folderRow, 0, 0);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
        actions.Controls.Add(new Label { Text = "目標音量", AutoSize = true, Anchor = AnchorStyles.Left });
        _target.Width = 180;
        actions.Controls.Add(_target);
        actions.Controls.Add(new Label { Text = "輸出取樣率", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(8, 6, 3, 3) });
        _sampleRate.Width = 120;
        actions.Controls.Add(_sampleRate);
        actions.Controls.Add(_play);
        actions.Controls.Add(_reanalyze);
        actions.Controls.Add(_apply);
        actions.Controls.Add(_selected);
        actions.Controls.Add(_cancel);
        layout.Controls.Add(actions, 0, 1);
        actions.Layout += (_, _) =>
        {
            var available = Math.Max(1, actions.ClientSize.Width - actions.Padding.Horizontal);
            var used = 0;
            var rowHeight = 0;
            var height = actions.Padding.Vertical;
            foreach (Control control in actions.Controls)
            {
                var width = control.Width + control.Margin.Horizontal;
                var itemHeight = control.Height + control.Margin.Vertical;
                if (used > 0 && used + width > available)
                {
                    height += rowHeight;
                    used = 0;
                    rowHeight = 0;
                }
                used += width;
                rowHeight = Math.Max(rowHeight, itemHeight);
            }
            height = Math.Max(40, height + rowHeight);
            if (layout.RowStyles[1].Height != height) layout.RowStyles[1].Height = height;
        };
        _grid.BackgroundColor = MainForm.SurfaceColor;
        _grid.GridColor = MainForm.BorderColor;
        _grid.EnableHeadersVisualStyles = false;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = MainForm.SurfaceColor;
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = MainForm.SecondaryTextColor;
        _grid.DefaultCellStyle.BackColor = MainForm.SurfaceColor;
        _grid.DefaultCellStyle.ForeColor = MainForm.PrimaryTextColor;
        _grid.DefaultCellStyle.SelectionBackColor = MainForm.SelectionColor;
        _grid.DefaultCellStyle.SelectionForeColor = MainForm.PrimaryTextColor;
        _grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
        _grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        void CompactRows()
        {
            _grid.RowTemplate.Height = Math.Max(18, _grid.Font.Height + 3);
            _grid.ColumnHeadersHeight = Math.Max(22, _grid.Font.Height + 5);
            _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            foreach (DataGridViewRow row in _grid.Rows) row.Height = _grid.RowTemplate.Height;
        }
        CompactRows();
        _grid.FontChanged += (_, _) => CompactRows();
        foreach (var (name, title, width, minimumWidth) in new[]
        {
            ("Path", "音訊檔案", 27F, 220), ("Loudness", "原音量", 7F, 90),
            ("Target", "目標音量", 11F, 120), ("Difference", "建議調整", 8F, 115),
            ("Size", "檔案大小（前 → 後）", 13F, 160), ("Status", "狀態", 34F, 300)
        })
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = name, HeaderText = title, FillWeight = width, MinimumWidth = minimumWidth
            });
        layout.Controls.Add(_grid, 0, 2);
        _status.Text = "選擇資料夾開始分析。滑鼠停留可查看詳細數值。";
        layout.Controls.Add(_status, 0, 3);
        layout.Controls.Add(_progress, 0, 4);
        Controls.Add(layout);
        _browse.Click += async (_, _) => await BrowseAsync();
        _play.Click += (_, _) => PlaySelected();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) PlayRow(e.RowIndex); };
        _reanalyze.Click += async (_, _) => await ReanalyzeSelectedAsync();
        _apply.Click += async (_, _) => await ApplyAsync(false);
        _selected.Click += async (_, _) => await ApplyAsync(true);
        _cancel.Click += (_, _) => _cancellation?.Cancel();
        _target.ValueChanged += (_, _) =>
        {
            RefreshTargets();
            TargetChanged?.Invoke(this, EventArgs.Empty);
        };
        _sampleRate.SampleRateChanged += (_, _) => SampleRateChanged?.Invoke(this, EventArgs.Empty);
        _grid.SelectionChanged += (_, _) => UpdateButtons();
        Disposed += (_, _) => _cancellation?.Cancel();
    }

    private void UpdateButtons()
    {
        var ready = _cancellation is null;
        _browse.Enabled = ready;
        _target.Enabled = ready;
        _sampleRate.Enabled = ready;
        _cancel.Enabled = !ready;
        _play.Enabled = ready && _grid.SelectedRows.Cast<DataGridViewRow>()
            .Any(row => row.Cells["Path"].Value is string);
        _reanalyze.Enabled = ready && _grid.SelectedRows.Cast<DataGridViewRow>()
            .Any(row => row.Cells["Path"].Value is string);
        _apply.Enabled = ready && _grid.Rows.Cast<DataGridViewRow>().Any(row => row.Tag is Entry);
        _selected.Enabled = ready && _grid.SelectedRows.Cast<DataGridViewRow>().Any(row => row.Tag is Entry);
    }

    private void PlaySelected()
    {
        var row = _grid.SelectedRows.Cast<DataGridViewRow>().OrderBy(item => item.Index).FirstOrDefault();
        if (row is not null) PlayRow(row.Index);
    }

    private void PlayRow(int index)
    {
        if (_cancellation is not null) return;
        var tracks = _grid.Rows.Cast<DataGridViewRow>()
            .Where(row => row.Cells["Path"].Value is string)
            .Select(row =>
            {
                var path = (string)row.Cells["Path"].Value!;
                var file = new FileInfo(path);
                var entry = row.Tag as Entry;
                var measurement = entry is not null && file.Exists && file.Length == entry.Length
                    && file.LastWriteTimeUtc == entry.Modified ? entry.Measurement : null;
                return new LocalAudioTrack(path, measurement);
            }).ToList();
        var pathAtIndex = _grid.Rows[index].Cells["Path"].Value as string;
        var trackIndex = tracks.FindIndex(track => track.Path == pathAtIndex);
        if (trackIndex >= 0) PlayRequested?.Invoke(tracks, trackIndex);
    }

    private void RefreshTargets()
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            row.Cells["Target"].Value = LoudnessPresentation.Level(Target);
            if (row.Tag is not Entry entry) continue;
            PresentRow(row, entry.Measurement);
        }
    }

    private void PresentRow(DataGridViewRow row, LoudnessMeasurement measurement)
    {
        var target = (double)Target;
        row.Cells["Loudness"].Value = LoudnessPresentation.Original(measurement.Integrated, target);
        row.Cells["Difference"].Value = LoudnessPresentation.Adjustment(measurement.Integrated, target);
        var detail = LoudnessPresentation.Detail(measurement.Integrated, target);
        if (target - measurement.Integrated - measurement.AppliedGain(target) > 0.1)
            detail += " · 為避免破音，播放增益會受限制";
        row.Cells["Loudness"].ToolTipText = detail;
        row.Cells["Difference"].ToolTipText = detail;
        row.Cells["Target"].ToolTipText = $"目標 {target:F1} LUFS";
    }

    private static (List<string> Files, List<string> Errors) FindFiles(string root, CancellationToken token)
    {
        List<string> files = [], errors = [];
        Stack<string> folders = new();
        folders.Push(root);
        while (folders.TryPop(out var folder))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                foreach (var path in Directory.EnumerateFileSystemEntries(folder))
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        var attributes = File.GetAttributes(path);
                        if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
                        if ((attributes & FileAttributes.Directory) != 0) folders.Push(path);
                        else if (LoudnessService.IsAudioFile(path)) files.Add(path);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { errors.Add(path + "：" + ex.Message); }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { errors.Add(folder + "：" + ex.Message); }
        }
        return (files, errors);
    }

    private async Task BrowseAsync()
    {
        using var picker = new FolderBrowserDialog { Description = "選擇音訊資料夾（包含子目錄）", UseDescriptionForTitle = true };
        if (Directory.Exists(_folder.Text)) picker.SelectedPath = _folder.Text;
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        await LoadFolderAsync(picker.SelectedPath);
    }

    internal async Task LoadFolderAsync(string folder)
    {
        if (_cancellation is not null) return;
        _folder.Text = folder;
        _grid.Rows.Clear();
        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        UpdateButtons();
        DataGridViewRow[] rows = [];
        try
        {
            _status.Text = "搜尋音訊檔案中…";
            var (files, errors) = await Task.Run(() => FindFiles(folder, cancellation.Token), cancellation.Token);
            foreach (var file in files) _grid.Rows.Add(file, "", LoudnessPresentation.Level(Target), "", "等待分析", "");
            rows = _grid.Rows.Cast<DataGridViewRow>().ToArray();
            _progress.Maximum = Math.Max(1, rows.Length);
            _progress.Value = 0;
            var (analyzed, failed) = await AnalyzeRowsAsync(rows, "等待分析", "分析中", "分析", true, cancellation.Token);
            _status.Text = $"分析完成 {analyzed} 個，失敗 {failed} 個，無法讀取的項目 {errors.Count} 個。";
            if (errors.Count > 0) UiLanguage.ShowMessage(this, string.Join(Environment.NewLine, errors), "無法讀取的項目");
        }
        catch (OperationCanceledException)
        {
            MarkPending(rows, "等待分析", "未分析（已取消）");
            _status.Text = "分析已取消。";
        }
        catch (Exception ex) { _status.Text = "分析失敗：" + ex.Message; }
        finally { _cancellation = null; UpdateButtons(); }
    }

    private IEnumerable<DataGridViewRow> SelectedRowsInDisplayOrder() =>
        _grid.SelectedRows.Cast<DataGridViewRow>().OrderBy(row => row.Index);

    private async Task ReanalyzeSelectedAsync()
    {
        if (_cancellation is not null) return;
        var rows = SelectedRowsInDisplayOrder()
            .Where(row => row.Cells["Path"].Value is string).ToArray();
        if (rows.Length == 0) return;
        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        UpdateButtons();
        _progress.Maximum = rows.Length;
        _progress.Value = 0;
        try
        {
            var (analyzed, failed) = await AnalyzeRowsAsync(rows, "等待重新分析", "重新分析中", "重新分析", false, cancellation.Token);
            _status.Text = $"重新分析完成 {analyzed} 個，失敗 {failed} 個。";
        }
        catch (OperationCanceledException)
        {
            MarkPending(rows, "等待重新分析", "未分析（已取消）");
            _status.Text = "重新分析已取消。";
        }
        finally { _cancellation = null; UpdateButtons(); }
    }

    private async Task<(int Analyzed, int Failed)> AnalyzeRowsAsync(DataGridViewRow[] rows,
        string pendingStatus, string runningStatus, string operation, bool preferTags, CancellationToken token)
    {
        foreach (var row in rows) SetStatus(row, pendingStatus);
        int next = -1, done = 0, analyzed = 0, failed = 0;
        async Task AnalyzeWorkerAsync()
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();
                var index = Interlocked.Increment(ref next);
                if (index >= rows.Length) return;
                var row = rows[index];
                var path = (string)row.Cells["Path"].Value!;
                SetStatus(row, runningStatus);
                try
                {
                    var before = new FileInfo(path);
                    var length = before.Length;
                    var modified = before.LastWriteTimeUtc;
                    row.Cells["Size"].Value = MainForm.FormatBytes(length);
                    var measurement = await LoudnessService.MeasureAsync(path, null, preferTags, token);
                    var after = new FileInfo(path);
                    if (after.Length != length || after.LastWriteTimeUtc != modified)
                        throw new IOException("檔案在分析期間已變更。");
                    row.Tag = new Entry(path, measurement, length, modified);
                    PresentRow(row, measurement);
                    SetStatus(row, measurement.FromTags ? "已讀取標籤" : "已分析");
                    Interlocked.Increment(ref analyzed);
                }
                catch (OperationCanceledException)
                {
                    SetStatus(row, "已取消");
                    throw;
                }
                catch (Exception ex)
                {
                    row.Tag = null;
                    row.Cells["Loudness"].Value = "";
                    row.Cells["Difference"].Value = "";
                    SetStatus(row, "分析失敗：" + ex.Message);
                    Interlocked.Increment(ref failed);
                }
                var progress = Interlocked.Increment(ref done);
                _progress.Value = progress;
                _status.Text = $"{operation} {progress} / {rows.Length}，完成 {analyzed} 個，失敗 {failed} 個";
            }
        }

        var workerCount = Math.Min(Math.Clamp(Environment.ProcessorCount / 2, 2, 4), rows.Length);
        await Task.WhenAll(Enumerable.Range(0, workerCount).Select(_ => AnalyzeWorkerAsync()));
        return (analyzed, failed);
    }

    private void MarkPending(IEnumerable<DataGridViewRow> rows, string pendingStatus, string cancelledStatus)
    {
        foreach (var row in rows)
            if (Equals(row.Cells["Status"].Value, pendingStatus))
                SetStatus(row, cancelledStatus);
    }

    private void SetStatus(DataGridViewRow row, string status)
    {
        row.Cells["Status"].Value = status;
        row.Cells["Status"].ToolTipText = status;
        _grid.InvalidateRow(row.Index);
    }

    private async Task ApplyAsync(bool selectedOnly)
    {
        var rows = (selectedOnly ? SelectedRowsInDisplayOrder() : _grid.Rows.Cast<DataGridViewRow>())
            .Where(row => row.Tag is Entry).ToArray();
        if (rows.Length == 0) return;
        var target = (double)Target;
        var sampleRateText = UiLanguage.T(SampleRate is int rate ? $"輸出取樣率 {rate / 1000.0:0.#} kHz" : "保留原取樣率");
        if (UiLanguage.ShowMessage(this, $"將重新編碼 {rows.Length} 個檔案，以整體增益調整至目標 {target:F1} LUFS，{sampleRateText}。音訊內容會變更，是否繼續？",
            "實際調整音量", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
        await ApplyRowsAsync(rows, target);
    }

    private async Task ApplyRowsAsync(DataGridViewRow[] rows, double target)
    {
        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        UpdateButtons();
        _progress.Maximum = rows.Length;
        _progress.Value = 0;
        int achieved = 0, offTarget = 0, failed = 0;
        foreach (var row in rows) SetStatus(row, "等待調整");
        try
        {
            foreach (var row in rows)
            {
                cancellation.Token.ThrowIfCancellationRequested();
                var entry = (Entry)row.Tag!;
                _status.Text = $"重新編碼 {_progress.Value + 1} / {rows.Length}";
                SetStatus(row, "重新編碼中…");
                try
                {
                    var current = new FileInfo(entry.Path);
                    if (current.Length != entry.Length || current.LastWriteTimeUtc != entry.Modified)
                        throw new IOException("檔案已變更，請重新選擇資料夾分析。");
                    var adjustment = await LoudnessService.AdjustVolumeAsync(entry.Path, cancellation.Token, target, SampleRate);
                    var actual = adjustment.After;
                    var difference = actual.Integrated - target;
                    var withinTarget = Math.Abs(difference) <= 0.5;
                    SetStatus(row, LoudnessPresentation.AdjustmentResult(adjustment, target));
                    current.Refresh();
                    row.Cells["Size"].Value = $"{MainForm.FormatBytes(entry.Length)} → {MainForm.FormatBytes(current.Length)}";
                    row.Cells["Size"].ToolTipText = $"調整前 {MainForm.FormatBytes(entry.Length)}，調整後 {MainForm.FormatBytes(current.Length)}";
                    row.Tag = entry with
                    {
                        Measurement = actual,
                        Length = current.Length,
                        Modified = current.LastWriteTimeUtc
                    };
                    PresentRow(row, actual);
                    if (withinTarget) achieved++;
                    else offTarget++;
                }
                catch (OperationCanceledException)
                {
                    SetStatus(row, "已取消，原檔保留");
                    failed++;
                    throw;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    SetStatus(row, "保留原檔：" + ex.Message);
                    failed++;
                }
                _progress.Value++;
            }
            _status.Text = $"實測達標 {achieved} 個、未達目標 {offTarget} 個，失敗並保留原檔 {failed} 個。";
        }
        catch (OperationCanceledException)
        {
            var pending = 0;
            foreach (var row in rows)
            {
                if (Equals(row.Cells["Status"].Value, "等待調整"))
                {
                    SetStatus(row, "未處理（已取消）");
                    pending++;
                }
            }
            _status.Text = $"已取消，實測達標 {achieved} 個、未達目標 {offTarget} 個，失敗並保留原檔 {failed} 個，未處理 {pending} 個。";
        }
        finally { _cancellation = null; UpdateButtons(); }
    }
}

internal sealed class LoudnessProgress : Control
{
    private int _maximum = 1;
    private int _value;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Maximum
    {
        get => _maximum;
        set { _maximum = Math.Max(1, value); _value = Math.Min(_value, _maximum); Invalidate(); }
    }

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set { _value = Math.Clamp(value, 0, _maximum); Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var track = new SolidBrush(MainForm.BorderColor);
        using var fill = new SolidBrush(MainForm.AccentColor);
        var height = Math.Min(4, ClientSize.Height);
        var top = (ClientSize.Height - height) / 2;
        e.Graphics.FillRectangle(track, 0, top, ClientSize.Width, height);
        e.Graphics.FillRectangle(fill, 0, top, ClientSize.Width * _value / _maximum, height);
    }
}
