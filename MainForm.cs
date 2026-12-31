using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace MusicDL.Portable;

internal sealed class MainForm : Form
{
    private sealed record CompletedAudioEntry(string Path, long Length, DateTime Modified);
    private sealed record CompletedAudioStatus(long Length, DateTime Modified, string Text,
        double? Integrated = null, string? AnalysisError = null, string? SizeText = null);
    private const int WmSettingChange = 0x001A;
    private const int WmThemeChanged = 0x031A;
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr window, string? subAppName, string? subIdList);
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int valueSize);
    internal static Color CanvasColor => _activeTheme.Canvas;
    internal static Color CanvasEndColor => _activeTheme.CanvasEnd;
    internal static Color SurfaceColor => _activeTheme.Surface;
    internal static Color PrimaryTextColor => _activeTheme.PrimaryText;
    internal static Color SecondaryTextColor => _activeTheme.SecondaryText;
    internal static Color AccentColor => _activeTheme.Accent;
    internal static Color SelectionColor => _activeTheme.Selection;
    internal static Color BorderColor => _activeTheme.Border;
    internal static Color InputColor => InputSurface(_activeTheme);
    private static Color InputSurface(ThemePalette theme) => Color.FromArgb(
        (theme.Surface.R * 3 + theme.Canvas.R) / 4,
        (theme.Surface.G * 3 + theme.Canvas.G) / 4,
        (theme.Surface.B * 3 + theme.Canvas.B) / 4);
    internal static Color HeaderColor => _activeTheme == DarkOceanTheme ? Color.FromArgb(20, 35, 47) : SurfaceColor;
    internal static Color AlternateRowColor => _activeTheme == DarkOceanTheme ? Color.FromArgb(17, 31, 43) : CanvasColor;
    private static Color PlayerSurfaceColor => SurfaceColor;
    private static readonly ThemePalette LightMintTheme = new(
        Color.FromArgb(233, 233, 237), Color.FromArgb(244, 244, 246), Color.FromArgb(32, 33, 36), Color.FromArgb(92, 97, 102),
        Color.FromArgb(0, 121, 107), Color.FromArgb(214, 235, 231), Color.FromArgb(184, 184, 192), Color.FromArgb(233, 233, 237));
    private static readonly ThemePalette LightOceanTheme = new(
        Color.FromArgb(231, 236, 242), Color.FromArgb(242, 245, 248), Color.FromArgb(23, 32, 51), Color.FromArgb(89, 101, 122),
        Color.FromArgb(35, 115, 190), Color.FromArgb(212, 230, 246), Color.FromArgb(177, 190, 205), Color.FromArgb(231, 236, 242));
    private static readonly ThemePalette LightVioletTheme = new(
        Color.FromArgb(235, 231, 241), Color.FromArgb(245, 242, 248), Color.FromArgb(48, 42, 59), Color.FromArgb(99, 89, 111),
        Color.FromArgb(125, 94, 180), Color.FromArgb(229, 219, 243), Color.FromArgb(190, 179, 207), Color.FromArgb(235, 231, 241));
    private static readonly ThemePalette DarkGraphiteTheme = new(
        Color.FromArgb(28, 28, 30), Color.FromArgb(36, 36, 38), Color.FromArgb(242, 242, 247), Color.FromArgb(174, 174, 184),
        Color.FromArgb(59, 160, 141), Color.FromArgb(48, 70, 65), Color.FromArgb(72, 72, 77), Color.FromArgb(28, 28, 30));
    private static readonly ThemePalette DarkOceanTheme = new(
        Color.FromArgb(11, 29, 43), Color.FromArgb(15, 31, 45), Color.FromArgb(243, 247, 250), Color.FromArgb(184, 199, 212),
        Color.FromArgb(78, 218, 196), Color.FromArgb(17, 69, 72), Color.FromArgb(42, 69, 88), Color.FromArgb(20, 40, 58));
    private static readonly ThemePalette DarkVioletTheme = new(
        Color.FromArgb(34, 29, 42), Color.FromArgb(45, 38, 54), Color.FromArgb(244, 239, 250), Color.FromArgb(178, 168, 191),
        Color.FromArgb(173, 132, 230), Color.FromArgb(66, 50, 83), Color.FromArgb(70, 60, 83), Color.FromArgb(34, 29, 42));
    private static readonly (string Id, string Label)[] ThemeOptions =
    [
        ("system", "跟隨系統"),
        ("light-mint", "淺色・薄荷"),
        ("light-ocean", "淺色・海洋"),
        ("light-violet", "淺色・紫羅蘭"),
        ("dark-graphite", "深色・石墨"),
        ("dark-ocean", "深色・海洋"),
        ("dark-violet", "深色・紫羅蘭"),
    ];
    private static ThemePalette _activeTheme = LightMintTheme;
    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".aac", ".aif", ".aiff", ".alac", ".ape", ".flac", ".m4a", ".m4b", ".mp3", ".mp2", ".ogg", ".oga", ".opus", ".wav", ".wave", ".wma", ".wv", ".aax", ".ac3", ".amr", ".caf", ".dff", ".dsf", ".dts", ".mid", ".midi", ".ra", ".tta"
    };
    private static readonly Dictionary<string, string> SourceDisplayNames = new(StringComparer.Ordinal)
    {
        ["QQMusicClient"] = "QQ 音樂",
        ["KugouMusicClient"] = "酷狗音樂",
        ["StreetVoiceMusicClient"] = "街聲",
        ["SodaMusicClient"] = "汽水音樂",
        ["FiveSingMusicClient"] = "5SING 音樂",
        ["NeteaseMusicClient"] = "網易雲音樂",
        ["QianqianMusicClient"] = "千千音樂",
        ["MiguMusicClient"] = "咪咕音樂",
        ["KuwoMusicClient"] = "酷我音樂",
        ["BilibiliMusicClient"] = "Bilibili 音樂",
        ["BodianMusicClient"] = "波點音樂",
        ["MOOVMusicClient"] = "摩音符（MOOV）",
        ["YouTubeMusicClient"] = "油管音樂（YouTube Music）",
        ["JooxMusicClient"] = "JOOX（QQ 音樂海外版）",
        ["AppleMusicClient"] = "蘋果音樂（Apple Music）",
        ["JamendoMusicClient"] = "簡音樂（Jamendo）",
        ["SoundCloudMusicClient"] = "聲雲（SoundCloud）",
        ["DeezerMusicClient"] = "Deezer（法國音樂平台）",
        ["QobuzMusicClient"] = "Qobuz（高音質串流）",
        ["SpotifyMusicClient"] = "Spotify（思播）",
        ["TIDALMusicClient"] = "TIDAL（高音質串流）",
        ["FMAMusicClient"] = "自由音樂網（FMA）",
        ["JioSaavnMusicClient"] = "JioSaavn（印度音樂）",
        ["OpenGameArtMusicClient"] = "開源遊戲素材網",
        ["SunoMusicClient"] = "Suno AI 音樂",
        ["WikimediaCommonsMusicClient"] = "維基共享資源音訊",
        ["AudiusMusicClient"] = "Audius 音樂平台",
        ["CCMixterMusicClient"] = "ccMixter 混音社群",
        ["XimalayaMusicClient"] = "喜馬拉雅",
        ["LizhiMusicClient"] = "荔枝 FM",
        ["QingtingMusicClient"] = "蜻蜓 FM",
        ["LRTSMusicClient"] = "懶人聽書",
        ["ITunesMusicClient"] = "蘋果播客（iTunes）",
        ["MP3JuiceMusicClient"] = "MP3 Juice",
        ["TuneHubMusicClient"] = "TuneHub 音樂",
        ["GDStudioMusicClient"] = "GD 音樂台",
        ["MyFreeMP3MusicClient"] = "MyFreeMP3",
        ["JBSouMusicClient"] = "煎餅搜",
        ["XiaoBaiMusicClient"] = "小白音樂",
        ["MituMusicClient"] = "米兔音樂",
        ["BuguyyMusicClient"] = "布谷音樂",
        ["GequbaoMusicClient"] = "歌曲寶",
        ["YinyuedaoMusicClient"] = "音樂島",
        ["XiagebaMusicClient"] = "下歌吧",
        ["FangpiMusicClient"] = "放屁音樂",
        ["FiveSongMusicClient"] = "5Song 無損音樂",
        ["KKWSMusicClient"] = "開開無損音樂",
        ["GequhaiMusicClient"] = "歌曲海",
        ["HeishanMusicClient"] = "黑山音樂",
        ["HTQYYMusicClient"] = "好聽輕音樂網",
        ["TwoT58MusicClient"] = "愛聽音樂網",
        ["YinyuekuMusicClient"] = "音樂庫",
        ["GequkeMusicClient"] = "歌曲客",
        ["MGMP3MusicClient"] = "木瓜音樂",
        ["LeedodoMusicClient"] = "樂多多輕音樂",
        ["SgogoMusicClient"] = "搜歌網",
        ["XMFWAVMusicClient"] = "小蜜蜂音樂網",
    };

    private readonly EngineClient _engine = new();
    private readonly AudioPlayer _player = new();
    private readonly ThemedCheckedListBox _sources = new();
    private readonly ThemedResultsGrid _results = new();
    private readonly DataGridView _downloadQueue = new();
    private readonly DataGridView _completedDownloads = new();
    private readonly Dictionary<string, CompletedAudioStatus> _completedAudioStatuses = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _completedAudioAnalysisCancellation;
    private readonly ThemedTabControl _resultTabs = new();
    private LoudnessManagerView _loudnessManager = null!;
    private readonly TextBox _query = new();
    private readonly TextBox _outputFolder = new();
    private readonly TextBox _log = new();
    private readonly ThemedComboBox _mode = new();
    private readonly ThemedComboBox _searchLimit = new();
    private readonly ThemedComboBox _appearance = new();
    private readonly AudioSampleRateSelector _completedSampleRate = new();
    private string _resultsEmptyMessage = "選取音樂來源，輸入歌名或關鍵字開始搜尋。";
    private readonly ToolTip _sourceToolTip = new();
    private readonly ToolTip _textToolTip = new();
    private readonly IconButton _searchButton = new() { Glyph = PlayerGlyph.Search, Text = "搜尋", Primary = true };
    private readonly IconButton _downloadButton = new() { Glyph = PlayerGlyph.Download, Text = "下載勾選項目" };
    private readonly IconButton _updateButton = new() { Text = "更新", ShowGlyph = false, Outline = true };
    private readonly IconButton _selectAllResultsButton = new() { Glyph = PlayerGlyph.CheckAll, Text = "全選" };
    private readonly IconButton _clearResultSelectionButton = new() { Glyph = PlayerGlyph.ClearSelection, Text = "取消全選" };
    private readonly IconButton _selectAllSourcesButton = new() { Glyph = PlayerGlyph.CheckAll, Text = "全選", Outline = true };
    private readonly IconButton _clearSourceSelectionButton = new() { Glyph = PlayerGlyph.ClearSelection, Text = "全不選", Outline = true };
    private readonly IconButton _browseButton = new() { Glyph = PlayerGlyph.Folder, Text = "瀏覽" };
    private readonly IconButton _previousButton = new() { Glyph = PlayerGlyph.Previous };
    private readonly IconButton _playButton = new() { Glyph = PlayerGlyph.Play, Primary = true };
    private readonly IconButton _nextButton = new() { Glyph = PlayerGlyph.Next };
    private readonly IconButton _stopPlaybackButton = new() { Glyph = PlayerGlyph.Stop };
    private readonly IconButton _volumeButton = new() { Glyph = PlayerGlyph.Volume };
    private readonly IconButton _playerWindowButton = new() { Glyph = PlayerGlyph.Music, Text = "播放器" };
    private readonly IconButton _messagesButton = new() { Glyph = PlayerGlyph.Info, Text = "訊息" };
    private readonly IconButton _mainPreviousButton = new() { Glyph = PlayerGlyph.Previous };
    private readonly IconButton _mainPlayButton = new() { Glyph = PlayerGlyph.Play, Primary = true };
    private readonly IconButton _mainNextButton = new() { Glyph = PlayerGlyph.Next };
    private readonly IconButton _pauseAllDownloadsButton = new() { Glyph = PlayerGlyph.Pause, Text = "全部暫停" };
    private readonly IconButton _resumeAllDownloadsButton = new() { Glyph = PlayerGlyph.Play, Text = "全部繼續" };
    private readonly IconButton _cancelAllDownloadsButton = new() { Glyph = PlayerGlyph.Stop, Text = "取消全部" };
    private readonly IconButton _clearFailedDownloadsButton = new() { Glyph = PlayerGlyph.Trash, Text = "清除失敗" };
    private readonly IconButton _adjustCompletedVolumeButton = new() { Glyph = PlayerGlyph.Volume, Text = "調整選取", Outline = true, Enabled = false };
    private readonly IconButton _cancelCompletedVolumeButton = new() { Glyph = PlayerGlyph.Stop, Text = "取消調整", Outline = true, Enabled = false };
    private CancellationTokenSource? _completedVolumeCancellation;
    private readonly Form _playerWindow = new();
    private Form? _messagesDialog;
    private readonly TrackBar _seekBar = new();
    private readonly TrackBar _volumeSlider = new();
    private readonly PictureBox _artwork = new();
    private readonly SingleLineLabel _nowPlayingTitle = new();
    private readonly SingleLineLabel _nowPlayingArtist = new();
    private readonly SingleLineLabel _elapsedTime = new();
    private readonly SingleLineLabel _totalTime = new();
    private readonly SingleLineLabel _status = new();
    private readonly SearchProgressView _searchProgressView = new();
    private readonly CheckBox _loudnessEnabled = new() { Text = "自動音量均衡", AutoSize = true, Checked = true };
    private readonly LoudnessLevelSelector _targetLufs = new();
    private readonly SingleLineLabel _loudnessStatus = new();
    private CancellationTokenSource? _loudnessCancellation;
    private LoudnessMeasurement? _loudnessMeasurement;
    private string? _loudnessSource;
    private IReadOnlyDictionary<string, string>? _loudnessHeaders;
    private readonly System.Windows.Forms.Timer _positionTimer = new() { Interval = 250 };
    private readonly Stopwatch _searchElapsed = new();
    private readonly HttpClient _artworkClient = new() { Timeout = TimeSpan.FromSeconds(3) };
    private readonly HttpClient _updateClient = new() { Timeout = TimeSpan.FromSeconds(12) };
    private readonly List<SongResult> _playQueue = [];
    private IReadOnlyList<LocalAudioTrack> _localQueue = [];
    private bool _localPlayback;
    private bool _localStarting;
    private SongResult? _currentSong;
    private string? _displayedSongId;
    private int _playingIndex = -1;
    private TimeSpan _trackDuration;
    private float _volume = 0.8f;
    private float _volumeBeforeMute = 0.8f;
    private bool _seeking;
    private bool _sourceSaveQueued;
    private bool _searchInProgress;
    private bool _searchProgressReceived;
    private bool _settingsLoaded;
    private bool _shuttingDown;
    private string _themeChoice = "system";
    private const string DefaultUpdateRepositoryUrl = "https://github.com/jeff20190918/MusicDL.Portable";
    private AppSettings _settings = new(null, null, null);
    private int _lastSourceTooltipIndex = -1;

    public MainForm()
    {
        _settings = LoadSettings();
        if (string.IsNullOrWhiteSpace(_settings.UpdateRepositoryUrl))
            _settings = _settings with { UpdateRepositoryUrl = DefaultUpdateRepositoryUrl };
        _loudnessEnabled.Checked = _settings.LoudnessEnabled ?? true;
        _themeChoice = ThemeOptions.Any(option => option.Id == _settings.Theme) ? _settings.Theme! : "system";
        _activeTheme = ResolveTheme(_themeChoice);
        _searchProgressView.ApplyPalette();
        Text = "MusicDL Portable  音樂搜尋與下載";
        using (var iconStream = typeof(MainForm).Assembly.GetManifestResourceStream("MusicDL.AppIcon.ico")
            ?? throw new InvalidOperationException("找不到主程式圖示。"))
        {
            Icon = new System.Drawing.Icon(iconStream);
        }
        _playerWindow.Icon = Icon;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        var workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
        MinimumSize = new Size(Math.Min(Scale(640), workArea.Width), Math.Min(Scale(400), workArea.Height));
        Size = new Size(Math.Min(Scale(1460), workArea.Width), Math.Min(Scale(920), workArea.Height));
        WindowState = FormWindowState.Maximized;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = CanvasColor;
        ForeColor = PrimaryTextColor;
        AcceptButton = _searchButton;

        BuildLayout();
        UiLanguage.Bind(this);
        UiLanguage.Bind(_playerWindow);
        _resultTabs.RefreshTabLabels();
        _engine.LogReceived += AppendLog;
        _engine.ProgressReceived += HandleSearchProgress;
        _positionTimer.Tick += (_, _) =>
        {
            UpdatePlaybackPosition();
            UpdateSearchProgressClock();
        };
        _positionTimer.Start();
        Shown += async (_, _) =>
        {
            await LoadSourcesAsync();
            _query.Focus();
        };
        FormClosing += (_, _) => SaveSettings();
        FormClosed += (_, _) =>
        {
            _shuttingDown = true;
            if (!_playerWindow.IsDisposed)
                _playerWindow.Close();
            if (!_playerWindow.IsDisposed)
                _playerWindow.Dispose();
            _positionTimer.Dispose();
            _loudnessCancellation?.Cancel();
            _loudnessCancellation?.Dispose();
            _completedVolumeCancellation?.Cancel();
            _completedVolumeCancellation?.Dispose();
            _completedAudioAnalysisCancellation?.Cancel();
            _completedAudioAnalysisCancellation?.Dispose();
            _textToolTip.Dispose();
            _sourceToolTip.Dispose();
            _artworkClient.Dispose();
            _updateClient.Dispose();
            _artwork.Image?.Dispose();
            _player.Dispose();
            _engine.Dispose();
        };
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if ((m.Msg is WmSettingChange or WmThemeChanged) && _themeChoice == "system")
            ApplyTheme(ResolveTheme("system"));
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyTitleBarAppearance();
    }

    private static ThemePalette ResolveTheme(string choice) => choice switch
    {
        "light-mint" => LightMintTheme,
        "light-ocean" => LightOceanTheme,
        "light-violet" => LightVioletTheme,
        "dark-graphite" => DarkGraphiteTheme,
        "dark-ocean" => DarkOceanTheme,
        "dark-violet" => DarkVioletTheme,
        _ => IsSystemDark() ? DarkOceanTheme : LightMintTheme,
    };

    private static bool IsSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int isLight && isLight == 0;
        }
        catch
        {
            return false;
        }
    }

    private void ApplySourceListTheme()
    {
        if (!_sources.IsHandleCreated)
            return;

        var isDark = _activeTheme == DarkGraphiteTheme || _activeTheme == DarkOceanTheme || _activeTheme == DarkVioletTheme;
        SetWindowTheme(_sources.Handle, isDark ? "DarkMode_Explorer" : "Explorer", null);
    }

    private void ApplyResultsScrollBarTheme()
    {
        var isDark = _activeTheme == DarkGraphiteTheme || _activeTheme == DarkOceanTheme || _activeTheme == DarkVioletTheme;
        _results.ApplyScrollBarTheme(isDark);
    }

    private void ApplyTheme(ThemePalette palette)
    {
        if (_activeTheme == palette)
            return;

        var previous = _activeTheme;
        _activeTheme = palette;
        ApplyTitleBarAppearance();
        ApplyThemeToControl(this, previous, palette);
        _searchProgressView.ApplyPalette();
        ApplySourceListTheme();
        ApplyResultsScrollBarTheme();
        ApplyThemeToControl(_playerWindow, previous, palette);
        if (_messagesDialog is { IsDisposed: false } messagesDialog)
            ApplyThemeToControl(messagesDialog, previous, palette);
    }

    private void ApplyTitleBarAppearance()
    {
        if (!IsHandleCreated)
            return;

        var dark = CanvasColor.GetBrightness() < 0.5F ? 1 : 0;
        _ = DwmSetWindowAttribute(Handle, DwmwaUseImmersiveDarkMode, ref dark, sizeof(int));
        _ = DwmSetWindowAttribute(Handle, 19, ref dark, sizeof(int));
        var captionColor = dark == 1
            ? CanvasColor.R | (CanvasColor.G << 8) | (CanvasColor.B << 16)
            : unchecked((int)0xFFFFFFFF);
        var textColor = dark == 1
            ? Color.White.R | (Color.White.G << 8) | (Color.White.B << 16)
            : unchecked((int)0xFFFFFFFF);
        _ = DwmSetWindowAttribute(Handle, DwmwaCaptionColor, ref captionColor, sizeof(int));
        _ = DwmSetWindowAttribute(Handle, DwmwaTextColor, ref textColor, sizeof(int));
    }

    private static void ApplyThemeToControl(Control control, ThemePalette previous, ThemePalette next)
    {
        control.BackColor = Recolor(control.BackColor, previous, next);
        control.ForeColor = Recolor(control.ForeColor, previous, next);
        if (control is Button button)
        {
            button.FlatAppearance.MouseOverBackColor = Recolor(button.FlatAppearance.MouseOverBackColor, previous, next);
            button.FlatAppearance.MouseDownBackColor = Recolor(button.FlatAppearance.MouseDownBackColor, previous, next);
        }
        if (control is DataGridView grid)
        {
            grid.BackgroundColor = Recolor(grid.BackgroundColor, previous, next);
            grid.GridColor = Recolor(grid.GridColor, previous, next);
            Recolor(grid.DefaultCellStyle, previous, next);
            Recolor(grid.AlternatingRowsDefaultCellStyle, previous, next);
            Recolor(grid.ColumnHeadersDefaultCellStyle, previous, next);
            Recolor(grid.RowsDefaultCellStyle, previous, next);
            grid.ColumnHeadersDefaultCellStyle.BackColor = HeaderColor;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = SecondaryTextColor;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = HeaderColor;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = SecondaryTextColor;
        }

        foreach (Control child in control.Controls)
            ApplyThemeToControl(child, previous, next);
        control.Invalidate(true);
    }

    private static void Recolor(DataGridViewCellStyle style, ThemePalette previous, ThemePalette next)
    {
        style.BackColor = Recolor(style.BackColor, previous, next);
        style.ForeColor = Recolor(style.ForeColor, previous, next);
        style.SelectionBackColor = Recolor(style.SelectionBackColor, previous, next);
        style.SelectionForeColor = Recolor(style.SelectionForeColor, previous, next);
    }

    private static Color Recolor(Color color, ThemePalette previous, ThemePalette next)
    {
        if (color == InputSurface(previous)) return InputSurface(next);
        if (color == previous.Canvas) return next.Canvas;
        if (color == previous.Surface) return next.Surface;
        if (color == previous.PrimaryText) return next.PrimaryText;
        if (color == previous.SecondaryText) return next.SecondaryText;
        if (color == previous.Accent) return next.Accent;
        if (color == previous.Selection) return next.Selection;
        if (color == previous.Border) return next.Border;
        return color;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = Scale(new Padding(12, 12, 12, 12)), BackColor = CanvasColor };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(100)));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);

        var top = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = Scale(new Padding(0, 0, 0, 8)), BackColor = SurfaceColor };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        top.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        _mode.Dock = DockStyle.None;
        _mode.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _mode.Margin = Scale(new Padding(4, 4, 8, 4));
        _mode.DropDownStyle = ComboBoxStyle.DropDownList;
        _mode.Items.AddRange(["歌曲搜尋", "歌單網址"]);
        _mode.SelectedIndex = 0;
        _mode.BackColor = SurfaceColor;
        _mode.ForeColor = PrimaryTextColor;
        ConfigureThemeCombo(_mode);
        _mode.SelectedIndexChanged += (_, _) => UpdateQueryPlaceholder();
        _searchLimit.DropDownStyle = ComboBoxStyle.DropDownList;
        _searchLimit.Items.AddRange(Enumerable.Range(1, 60).Select(value => (value * 5).ToString()).ToArray());
        _searchLimit.SelectedItem = "5";
        _searchLimit.Dock = DockStyle.None;
        _searchLimit.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _searchLimit.Margin = Scale(new Padding(4, 4, 4, 4));
        _searchLimit.BackColor = SurfaceColor;
        _searchLimit.ForeColor = PrimaryTextColor;
        ConfigureThemeCombo(_searchLimit, centerText: true);
        _searchLimit.MaxDropDownItems = 8;
        _searchLimit.IntegralHeight = false;
        void ResizeSearchLimitDropDown()
        {
            _searchLimit.ItemHeight = Math.Max(DisplayScale(24), _searchLimit.Font.Height + DisplayScale(6));
            _searchLimit.DropDownHeight = _searchLimit.ItemHeight * 8 + 2;
        }
        ResizeSearchLimitDropDown();
        _searchLimit.FontChanged += (_, _) => ResizeSearchLimitDropDown();
        _searchLimit.DpiChangedAfterParent += (_, _) => ResizeSearchLimitDropDown();
        _searchLimit.AccessibleName = "每平台搜尋結果上限";
        UiLanguage.SetToolTip(_sourceToolTip, _searchLimit, "設定每個平台搜尋上限，最多 300 首");
        _query.AutoSize = false;
        _query.BorderStyle = BorderStyle.None;
        _query.BackColor = InputColor;
        _query.ForeColor = PrimaryTextColor;
        UpdateQueryPlaceholder();
        var queryField = new RoundedFieldPanel { BackColor = InputColor, Padding = Scale(new Padding(8, 2, 8, 2)), Height = Scale(34), Anchor = AnchorStyles.Left | AnchorStyles.Right };
        queryField.Margin = Scale(new Padding(4));
        queryField.Controls.Add(_query);
        CenterTextBoxInField(queryField, _query);
        _searchButton.AccessibleName = "搜尋歌曲或歌單";
        _searchButton.Dock = DockStyle.Right;
        _searchButton.Width = ButtonWidth(_searchButton);
        _searchButton.Margin = Scale(new Padding(4));
        _searchButton.Click += async (_, _) => await SearchAsync();

        _outputFolder.AutoSize = false;
        _outputFolder.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "MusicDL");
        _outputFolder.BorderStyle = BorderStyle.None;
        _outputFolder.BackColor = InputColor;
        _outputFolder.ForeColor = PrimaryTextColor;
        var outputField = new RoundedFieldPanel { BackColor = InputColor, Padding = Scale(new Padding(8, 2, 8, 2)), Height = Scale(34), Anchor = AnchorStyles.Left | AnchorStyles.Right };
        outputField.Margin = Scale(new Padding(4));
        outputField.Controls.Add(_outputFolder);
        CenterTextBoxInField(outputField, _outputFolder);
        _browseButton.Dock = DockStyle.Fill;
        _browseButton.Margin = Scale(new Padding(4, 4, 4, 4));
        _browseButton.Outline = true;
        _browseButton.AccessibleName = "選擇儲存資料夾";
        _browseButton.Click += (_, _) => BrowseForFolder();
        _downloadButton.Dock = DockStyle.Fill;
        _downloadButton.Outline = true;
        _downloadButton.AccessibleName = "下載勾選項目";
        _downloadButton.Margin = Scale(new Padding(4));
        _downloadButton.Click += async (_, _) => await DownloadAsync();
        _updateButton.Text = $"版本 {CurrentAppVersion}";
        _updateButton.Width = Scale(118);
        _updateButton.Height = Scale(34);
        _updateButton.CornerRadius = Scale(17);
        _updateButton.Anchor = AnchorStyles.Right;
        _updateButton.Margin = Scale(new Padding(4));
        _updateButton.AccessibleName = $"目前版本 {CurrentAppVersion}，點擊檢查更新";
        UiLanguage.SetToolTip(_sourceToolTip, _updateButton, $"MusicDL Portable {CurrentAppVersion}，點擊檢查 GitHub Release 更新");
        _updateButton.Click += (_, _) => ShowVersionUpdateDialog();

        var searchModeLabel = StyledLabel("搜尋模式", 10F, SecondaryTextColor);
        var searchLimitLabel = StyledLabel("每平台上限", 10F, SecondaryTextColor);
        var outputFolderLabel = StyledLabel("儲存位置", 9F, SecondaryTextColor);
        searchModeLabel.TextAlign = ContentAlignment.MiddleRight;
        searchLimitLabel.TextAlign = ContentAlignment.MiddleRight;
        foreach (var label in new[] { searchModeLabel, searchLimitLabel, outputFolderLabel })
            label.Margin = Scale(new Padding(4));
        var outputFolderLabelWidth = TextRenderer.MeasureText(outputFolderLabel.Text, outputFolderLabel.Font, Size.Empty, TextFormatFlags.SingleLine).Width
            + outputFolderLabel.Margin.Horizontal + DisplayScale(2);
        bool? compactTop = null;
        TableLayoutPanel? searchLimitRow = null;
        int SearchLimitColumnWidth()
        {
            var textWidth = _searchLimit.Items.Cast<object>().Max(item =>
                TextRenderer.MeasureText(item.ToString(), _searchLimit.Font, Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width);
            var arrowWidth = Math.Max(1, (int)Math.Round(_searchLimit.Font.Size / 10F * 24));
            return Math.Max(DisplayScale(88), textWidth + arrowWidth + DisplayScale(22) + _searchLimit.Margin.Horizontal);
        }
        void UpdateSearchLimitWidth()
        {
            if (searchLimitRow is null) return;
            var width = SearchLimitColumnWidth();
            if (searchLimitRow.ColumnStyles[3].Width == width) return;
            searchLimitRow.ColumnStyles[3].Width = width;
        }
        _searchLimit.FontChanged += (_, _) => UpdateSearchLimitWidth();
        _searchLimit.DpiChangedAfterParent += (_, _) => UpdateSearchLimitWidth();
        TableLayoutPanel CreateTopRow(params float?[] columnWidths)
        {
            var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = columnWidths.Length, RowCount = 1, Margin = Padding.Empty, BackColor = SurfaceColor };
            foreach (var width in columnWidths)
                row.ColumnStyles.Add(width.HasValue
                    ? new ColumnStyle(SizeType.Absolute, width.Value)
                    : new ColumnStyle(SizeType.Percent, 100));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            return row;
        }
        void ArrangeTop()
        {
            var compact = root.ClientSize.Width < DisplayScale(960);
            var showSearchHeader = _resultTabs.SelectedIndex != 3;
            top.Visible = showSearchHeader;
            root.RowStyles[0].Height = showSearchHeader ? DisplayScale(compact ? 150 : 100) : 0;
            if (compactTop == compact)
            {
                root.PerformLayout();
                return;
            }
            compactTop = compact;
            root.SuspendLayout();
            top.SuspendLayout();
            top.Controls.Clear();
            top.ColumnStyles.Clear();
            top.ColumnCount = 1;
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.RowStyles.Clear();
            top.RowCount = compact ? 3 : 2;
            for (var row = 0; row < top.RowCount; row++)
                top.RowStyles.Add(new RowStyle(SizeType.Percent, 100F / top.RowCount));
            if (compact)
            {
                var searchOptionsRow = CreateTopRow(DisplayScale(82), DisplayScale(130), DisplayScale(90), SearchLimitColumnWidth(), null);
                searchLimitRow = searchOptionsRow;
                searchOptionsRow.Controls.Add(searchModeLabel, 0, 0);
                searchOptionsRow.Controls.Add(_mode, 1, 0);
                searchOptionsRow.Controls.Add(searchLimitLabel, 2, 0);
                searchOptionsRow.Controls.Add(_searchLimit, 3, 0);
                var queryRow = CreateTopRow(null, ButtonWidth(_searchButton) + DisplayScale(8), _updateButton.Width + DisplayScale(8));
                queryRow.Controls.Add(queryField, 0, 0);
                queryRow.Controls.Add(_searchButton, 1, 0);
                queryRow.Controls.Add(_updateButton, 2, 0);
                var storageRow = CreateTopRow(outputFolderLabelWidth, null, ButtonWidth(_browseButton) + DisplayScale(8), ButtonWidth(_downloadButton) + DisplayScale(8));
                storageRow.Controls.Add(outputFolderLabel, 0, 0);
                storageRow.Controls.Add(outputField, 1, 0);
                storageRow.Controls.Add(_browseButton, 2, 0);
                storageRow.Controls.Add(_downloadButton, 3, 0);
                top.Controls.Add(searchOptionsRow, 0, 0);
                top.Controls.Add(queryRow, 0, 1);
                top.Controls.Add(storageRow, 0, 2);
            }
            else
            {
                var searchModeLabelWidth = TextRenderer.MeasureText(searchModeLabel.Text, searchModeLabel.Font, Size.Empty, TextFormatFlags.SingleLine).Width
                    + searchModeLabel.Margin.Horizontal + DisplayScale(2);
                var searchLimitLabelWidth = TextRenderer.MeasureText(searchLimitLabel.Text, searchLimitLabel.Font, Size.Empty, TextFormatFlags.SingleLine).Width
                    + searchLimitLabel.Margin.Horizontal + DisplayScale(2);
                var queryRow = CreateTopRow(searchModeLabelWidth, DisplayScale(120), searchLimitLabelWidth, SearchLimitColumnWidth(), null,
                    ButtonWidth(_searchButton) + DisplayScale(8), _updateButton.Width + DisplayScale(8));
                searchLimitRow = queryRow;
                queryRow.Controls.Add(searchModeLabel, 0, 0);
                queryRow.Controls.Add(_mode, 1, 0);
                queryRow.Controls.Add(searchLimitLabel, 2, 0);
                queryRow.Controls.Add(_searchLimit, 3, 0);
                queryRow.Controls.Add(queryField, 4, 0);
                queryRow.Controls.Add(_searchButton, 5, 0);
                queryRow.Controls.Add(_updateButton, 6, 0);
                var storageRow = CreateTopRow(outputFolderLabelWidth, null, ButtonWidth(_browseButton) + DisplayScale(8), ButtonWidth(_downloadButton) + DisplayScale(8));
                storageRow.Controls.Add(outputFolderLabel, 0, 0);
                storageRow.Controls.Add(outputField, 1, 0);
                storageRow.Controls.Add(_browseButton, 2, 0);
                storageRow.Controls.Add(_downloadButton, 3, 0);
                top.Controls.Add(queryRow, 0, 0);
                top.Controls.Add(storageRow, 0, 1);
            }
            top.ResumeLayout(true);
            root.ResumeLayout(true);
        }
        root.Controls.Add(top, 0, 0);
        root.SizeChanged += (_, _) => ArrangeTop();
        ArrangeTop();

        var body = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = CanvasColor, Margin = Padding.Empty, ColumnCount = 3, RowCount = 1 };
        var divider = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = CanvasColor };
        bool? stackedBody = null;
        bool managementBody = false;
        bool arrangingBody = false;
        int? sourceWidth = null, sourceHeight = null;
        var providerCard = new RoundedCardPanel { Dock = DockStyle.Fill, BackColor = CanvasColor, Padding = Scale(new Padding(2)) };
        var providerPanel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = Scale(new Padding(10, 5, 6, 4)), BackColor = CanvasColor };
        providerPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        providerPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(36)));
        providerPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        providerPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(54)));
        var sourceHeading = new Panel { Dock = DockStyle.Fill, BackColor = CanvasColor };
        sourceHeading.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var layers = new Pen(AccentColor, ScaleFloat(1.8F)) { LineJoin = LineJoin.Round };
            var x = Scale(3);
            var y = sourceHeading.Height / 2 - Scale(8);
            for (var layer = 0; layer < 3; layer++)
            {
                var offset = layer * Scale(5);
                e.Graphics.DrawLines(layers, [new Point(x, y + offset + Scale(4)), new Point(x + Scale(10), y + offset), new Point(x + Scale(20), y + offset + Scale(4)), new Point(x + Scale(10), y + offset + Scale(8)), new Point(x, y + offset + Scale(4))]);
            }
            var textBounds = new Rectangle(Scale(34), 0, sourceHeading.Width - Scale(34), sourceHeading.Height);
            using var headerFont = new Font(Font.FontFamily, Font.Size * 1.15F, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, UiLanguage.T("音樂來源"), headerFont, textBounds, PrimaryTextColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        };
        providerPanel.Controls.Add(sourceHeading, 0, 0);
        _sources.Dock = DockStyle.Fill;
        _sources.CheckOnClick = true;
        _sources.IntegralHeight = false;
        _sources.HorizontalScrollbar = false;
        _sources.BorderStyle = BorderStyle.None;
        _sources.BackColor = SurfaceColor;
        _sources.ForeColor = PrimaryTextColor;
        _sources.DrawMode = DrawMode.OwnerDrawFixed;
        _sources.HandleCreated += (_, _) => ApplySourceListTheme();
        _sources.ItemHeight = Math.Max(Scale(20), Font.Height + Scale(4));
        _sources.DrawItemContent = e => DrawSourceItem(_sources, e);
        void ResizeSourceRows() => _sources.ItemHeight = Math.Max(DisplayScale(20), _sources.Font.Height + DisplayScale(4));
        _sources.FontChanged += (_, _) => ResizeSourceRows();
        _sources.DpiChangedAfterParent += (_, _) => ResizeSourceRows();
        _sourceToolTip.ShowAlways = true;
        _sources.MouseMove += (_, e) =>
        {
            var index = _sources.IndexFromPoint(e.Location);
            if (index == _lastSourceTooltipIndex)
                return;
            _lastSourceTooltipIndex = index;
            _sourceToolTip.Hide(_sources);
            if (index >= 0 && _sources.Items[index] is SourceOption option)
                _sourceToolTip.Show(option.DisabledReason is null ? _sources.GetItemText(option) : $"{_sources.GetItemText(option)}\n{option.DisabledReason}", _sources, e.X + 16, e.Y + 16, 4000);
        };
        _sources.MouseLeave += (_, _) =>
        {
            _lastSourceTooltipIndex = -1;
            _sourceToolTip.Hide(_sources);
        };
        _sources.ItemCheck += (_, e) =>
        {
            if (_sources.Items[e.Index] is SourceOption { DisabledReason: not null })
                e.NewValue = e.CurrentValue;
        };
        providerPanel.Controls.Add(_sources, 0, 1);
        var providerActions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, BackColor = CanvasColor, Padding = Scale(new Padding(0, 5, 0, 0)) };
        foreach (var button in new[] { _selectAllSourcesButton, _clearSourceSelectionButton })
        {
            button.Width = Scale(136);
            button.Height = Scale(36);
            button.Margin = Scale(new Padding(4, 0, 4, 0));
            providerActions.Controls.Add(button);
        }
        providerActions.SizeChanged += (_, _) =>
        {
            var width = Math.Min(DisplayScale(136), Math.Max(1, (providerActions.ClientSize.Width - DisplayScale(16)) / 2));
            _selectAllSourcesButton.Width = width;
            _clearSourceSelectionButton.Width = width;
            _selectAllSourcesButton.ShowGlyph = _clearSourceSelectionButton.ShowGlyph = width >= DisplayScale(115);
            _selectAllSourcesButton.Invalidate();
            _clearSourceSelectionButton.Invalidate();
        };
        _selectAllSourcesButton.Click += (_, _) => SetAllSources(true);
        _clearSourceSelectionButton.Click += (_, _) => SetAllSources(false);
        providerPanel.Controls.Add(providerActions, 0, 2);
        providerCard.Controls.Add(providerPanel);

        var resultCard = new RoundedCardPanel { Dock = DockStyle.Fill, BackColor = CanvasColor, Padding = Scale(new Padding(2)) };
        var resultPanel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, BackColor = CanvasColor, Padding = Scale(new Padding(5, 5, 5, 0)) };
        resultPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        resultPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        resultPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(56)));
        _results.Dock = DockStyle.Fill;
        _results.AllowUserToAddRows = false;
        _results.AllowUserToDeleteRows = false;
        _results.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _results.BackgroundColor = CanvasColor;
        _results.EnableHeadersVisualStyles = false;
        _results.BorderStyle = BorderStyle.None;
        _results.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _results.GridColor = BorderColor;
        _results.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        _results.ColumnHeadersHeight = Math.Max(Scale(32), Font.Height + Scale(14));
        _results.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _results.ColumnHeadersDefaultCellStyle.BackColor = HeaderColor;
        _results.ColumnHeadersDefaultCellStyle.ForeColor = SecondaryTextColor;
        _results.ColumnHeadersDefaultCellStyle.SelectionBackColor = HeaderColor;
        _results.ColumnHeadersDefaultCellStyle.SelectionForeColor = SecondaryTextColor;
        _results.ColumnHeadersDefaultCellStyle.Font = new Font(Font.FontFamily, Font.Size * 0.9F, FontStyle.Bold);
        _results.ColumnHeadersDefaultCellStyle.Padding = Scale(new Padding(4, 0, 4, 0));
        _results.DefaultCellStyle.BackColor = SurfaceColor;
        _results.DefaultCellStyle.ForeColor = PrimaryTextColor;
        _results.DefaultCellStyle.SelectionBackColor = SelectionColor;
        _results.DefaultCellStyle.SelectionForeColor = PrimaryTextColor;
        _results.DefaultCellStyle.Padding = Scale(new Padding(4, 0, 4, 0));
        _results.DefaultCellStyle.Font = Font;
        ConfigureSingleLineGrid(_results);
        _results.RowTemplate.Height = Math.Max(Scale(24), Font.Height + Scale(8));
        _results.AlternatingRowsDefaultCellStyle.BackColor = AlternateRowColor;
        _results.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _results.MultiSelect = false;
        _results.RowHeadersVisible = false;
        var downloadColumn = new DataGridViewCheckBoxColumn
        {
            Name = "Selected",
            HeaderText = "下載",
            Width = Scale(64),
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            CellTemplate = new ThemedDataGridViewCheckBoxCell(),
        };
        downloadColumn.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        downloadColumn.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        _results.Columns.Add(downloadColumn);
        AddColumn("Title", "歌曲", 180);
        AddColumn("Artists", "歌手／作者", 140);
        AddColumn("Album", "專輯／歌單", 140);
        AddColumn("Format", "格式", 60);
        AddColumn("Duration", "長度", 72);
        AddColumn("Source", "來源", 150);
        AddColumn("Size", "大小", 76);
        _results.SelectionChanged += (_, _) => UpdateSelectionPreview();
        _results.RowPostPaint += (_, e) =>
        {
            if ((e.State & DataGridViewElementStates.Selected) == 0)
                return;
            var bounds = e.RowBounds;
            bounds.Width -= 1;
            bounds.Height -= 1;
            using var outline = new Pen(AccentColor, ScaleFloat(1.4F));
            e.Graphics.DrawRoundedRectangle(outline, bounds, Scale(6));
        };
        _results.CellClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex <= 0)
                return;

            var cell = _results.Rows[e.RowIndex].Cells["Selected"];
            cell.Value = cell.Value is not true;
        };
        _results.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0)
                await PlayRowAsync(_results.Rows[e.RowIndex]);
        };
        _results.Paint += DrawResultsEmptyState;
        _results.RowsAdded += (_, _) => UpdateTabCounts();
        _results.RowsRemoved += (_, _) => UpdateTabCounts();
        ConfigureDownloadGrid(_downloadQueue,
            ("Title", "歌曲", 1.5F), ("Artists", "歌手", 1F), ("Source", "來源", 0.8F),
            ("Status", "狀態", 0.75F), ("Size", "下載大小", 0.8F), ("Reason", "未下載原因", 1.5F),
            ("Pause", "控制", 0.55F), ("Cancel", "取消", 0.45F));
        _downloadQueue.RowsAdded += (_, _) => UpdateTabCounts();
        _downloadQueue.RowsRemoved += (_, _) => UpdateTabCounts();
        foreach (DataGridViewRow row in _downloadQueue.Rows)
        {
            row.Cells["Pause"].Value = "暫停";
            row.Cells["Cancel"].Value = "取消";
        }
        _downloadQueue.CellContentClick += async (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || _downloadQueue.Rows[e.RowIndex].Tag is not SongResult song)
                return;
            var row = _downloadQueue.Rows[e.RowIndex];
            var status = Convert.ToString(row.Cells["Status"].Value);
            if (_downloadQueue.Columns[e.ColumnIndex].Name == "Cancel" && status is "下載失敗" or "已取消")
            {
                _downloadQueue.Rows.Remove(row);
                UpdateQueueToolbarState();
                return;
            }
            if (status is "已完成" or "下載失敗" or "已取消")
                return;
            if (_downloadQueue.Columns[e.ColumnIndex].Name == "Pause")
                await SendDownloadControlAsync(status == "已暫停" ? "resume" : "pause", [song.Id]);
            else if (_downloadQueue.Columns[e.ColumnIndex].Name == "Cancel")
                await SendDownloadControlAsync("cancel", [song.Id]);
        };
        ConfigureDownloadGrid(_completedDownloads,
            ("Title", "檔案名稱", 1.8F), ("Format", "格式", 0.6F), ("Size", "檔案大小", 1.3F),
            ("Volume", "實測音量", 0.8F), ("Status", "調整狀態", 1.3F));
        _completedDownloads.MultiSelect = true;
        _completedDownloads.SelectionChanged += (_, _) => UpdateCompletedVolumeButtons();
        _completedDownloads.RowsAdded += (_, _) => UpdateTabCounts();
        _completedDownloads.RowsRemoved += (_, _) => UpdateTabCounts();
        var searchPage = new ThemedTabPage("搜尋結果 (0)");
        searchPage.BackColor = CanvasColor;
        searchPage.ForeColor = PrimaryTextColor;
        var selectionToolbar = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = CanvasColor, Margin = Padding.Empty, Padding = Padding.Empty };
        foreach (var button in new[] { _clearResultSelectionButton, _selectAllResultsButton })
        {
            button.Width = ButtonWidth(button);
            button.Height = Scale(28);
            button.Margin = Scale(new Padding(4, 0, 0, 0));
            button.Outline = true;
            selectionToolbar.Controls.Add(button);
        }
        _selectAllResultsButton.Click += (_, _) => SetResultSelection(true);
        _clearResultSelectionButton.Click += (_, _) => SetResultSelection(false);
        selectionToolbar.Size = new Size(
            selectionToolbar.Controls.Cast<Control>().Sum(button => button.Width + button.Margin.Horizontal),
            Scale(28));
        var queuePage = new ThemedTabPage("下載列表 (0)");
        queuePage.BackColor = CanvasColor;
        queuePage.ForeColor = PrimaryTextColor;
        var queueToolbar = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = CanvasColor, Margin = Padding.Empty, Padding = Padding.Empty };
        foreach (var button in new[] { _clearFailedDownloadsButton, _cancelAllDownloadsButton, _resumeAllDownloadsButton, _pauseAllDownloadsButton })
        {
            button.Width = ButtonWidth(button);
            button.Height = Scale(28);
            button.Margin = Scale(new Padding(4, 0, 0, 0));
            queueToolbar.Controls.Add(button);
        }
        queueToolbar.Size = new Size(
            queueToolbar.Controls.Cast<Control>().Sum(button => button.Width + button.Margin.Horizontal),
            Scale(30));
        _clearFailedDownloadsButton.Enabled = false;
        _clearFailedDownloadsButton.Click += (_, _) =>
        {
            foreach (var row in _downloadQueue.Rows.Cast<DataGridViewRow>()
                .Where(row => Convert.ToString(row.Cells["Status"].Value) == "下載失敗")
                .ToArray())
                _downloadQueue.Rows.Remove(row);
            UpdateQueueToolbarState();
        };
        _pauseAllDownloadsButton.Click += async (_, _) => await SendDownloadControlAsync("pause");
        _resumeAllDownloadsButton.Click += async (_, _) => await SendDownloadControlAsync("resume");
        _cancelAllDownloadsButton.Click += async (_, _) => await SendDownloadControlAsync("cancel");
        var completedPage = new ThemedTabPage("已完成 (0)");
        completedPage.BackColor = CanvasColor;
        completedPage.ForeColor = PrimaryTextColor;
        var loudnessPage = new ThemedTabPage("音量管理") { BackColor = CanvasColor, ForeColor = PrimaryTextColor };
        _loudnessManager = new LoudnessManagerView
        {
            Target = (decimal)Math.Clamp(_settings.TargetLufs ?? -18, -36, -10),
            SampleRate = _settings.SampleRate is int rate and > 0 ? rate : null
        };
        _completedSampleRate.SampleRate = _loudnessManager.SampleRate;
        _loudnessManager.PlayRequested += async (tracks, index) =>
        {
            if (_localStarting) return;
            _localQueue = tracks;
            try { await PlayLocalAsync(index); }
            catch (Exception ex) { ShowPlaybackError(ex); }
        };
        _loudnessManager.TargetChanged += (_, _) =>
        {
            _targetLufs.Value = _loudnessManager.Target;
            QueueSettingsSave();
        };
        _loudnessManager.SampleRateChanged += (_, _) =>
        {
            _completedSampleRate.SampleRate = _loudnessManager.SampleRate;
            QueueSettingsSave();
        };
        _completedSampleRate.Width = Scale(120);
        _completedSampleRate.Height = Scale(28);
        _completedSampleRate.Margin = Scale(new Padding(4, 0, 0, 0));
        _completedSampleRate.SampleRateChanged += (_, _) =>
        {
            _loudnessManager.SampleRate = _completedSampleRate.SampleRate;
            QueueSettingsSave();
        };
        loudnessPage.Controls.Add(_loudnessManager);
        var openDownloadFolderButton = new IconButton { Glyph = PlayerGlyph.Folder, Text = "開啟下載資料夾", Height = Scale(28), Outline = true };
        openDownloadFolderButton.Width = ButtonWidth(openDownloadFolderButton);
        openDownloadFolderButton.AccessibleName = "開啟下載資料夾";
        openDownloadFolderButton.Click += (_, _) => OpenDownloadFolder();
        var completedActions = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft, WrapContents = false,
            BackColor = CanvasColor, Margin = Padding.Empty, Padding = Padding.Empty,
            Height = Scale(28)
        };
        foreach (var button in new[] { openDownloadFolderButton, _adjustCompletedVolumeButton, _cancelCompletedVolumeButton })
        {
            button.Width = ButtonWidth(button);
            button.Height = Scale(28);
            button.Margin = Scale(new Padding(4, 0, 0, 0));
            completedActions.Controls.Add(button);
        }
        completedActions.Controls.Add(new Label
        {
            Text = "取樣率", AutoSize = true, ForeColor = SecondaryTextColor,
            Margin = Scale(new Padding(8, 6, 0, 0))
        });
        completedActions.Controls.Add(_completedSampleRate);
        completedActions.Size = new Size(
            completedActions.Controls.Cast<Control>().Sum(control => control.Width + control.Margin.Horizontal),
            Scale(28));
        _adjustCompletedVolumeButton.Click += async (_, _) => await AdjustCompletedAudioVolumeAsync();
        _cancelCompletedVolumeButton.Click += (_, _) => _completedVolumeCancellation?.Cancel();
        _results.Dock = DockStyle.Fill;
        searchPage.Controls.Add(_results);
        searchPage.Controls.Add(_searchProgressView);
        queuePage.Controls.Add(_downloadQueue);
        completedPage.Controls.Add(_completedDownloads);
        _resultTabs.Dock = DockStyle.Fill;
        _resultTabs.BackColor = CanvasColor;
        _resultTabs.ForeColor = PrimaryTextColor;
        _resultTabs.AddPages(searchPage, queuePage, completedPage, loudnessPage);
        _resultTabs.SetSearchActions(selectionToolbar);
        _resultTabs.SetQueueActions(queueToolbar);
        _resultTabs.SetCompletedActions(completedActions);
        _resultTabs.SelectedIndexChanged += (_, _) =>
        {
            ArrangeTop();
            ArrangeBody();
            if (_resultTabs.SelectedIndex == 2)
                RefreshCompletedDownloads();
        };
        resultPanel.Controls.Add(_resultTabs, 0, 0);
        _status.Dock = DockStyle.Fill;
        _status.BackColor = SurfaceColor;
        _status.TextAlign = ContentAlignment.MiddleLeft;
        _status.ForeColor = SecondaryTextColor;
        _status.Font = new Font(Font.FontFamily, Font.Size);
        _status.Padding = Scale(new Padding(10, 0, 0, 0));
        _status.Text = "正在載入來源…";
        var statusBar = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 9, RowCount = 1, BackColor = SurfaceColor };
        statusBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Scale(140)));
        statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Scale(50)));
        statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Scale(60)));
        statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Scale(50)));
        statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Scale(12)));
        statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Scale(130)));
        statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Scale(12)));
        statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Scale(260)));
        _playerWindowButton.Dock = DockStyle.Fill;
        _playerWindowButton.Margin = Scale(new Padding(2, 1, 2, 1));
        _playerWindowButton.AccessibleName = "開啟浮動播放器";
        _playerWindowButton.Click += (_, _) => ShowPlayerWindow();
        _messagesButton.Dock = DockStyle.Fill;
        _messagesButton.Margin = Scale(new Padding(2, 1, 2, 1));
        _messagesButton.Glyph = PlayerGlyph.Chat;
        _messagesButton.AccessibleName = "查看訊息紀錄";
        _messagesButton.Click += (_, _) => ShowMessagesDialog();
        var themeControls = new Panel { Dock = DockStyle.Fill, BackColor = SurfaceColor };
        var themeButton = new IconButton { Glyph = PlayerGlyph.Palette, Text = "主題", Dock = DockStyle.Left, Width = Scale(88), AccessibleName = "選擇介面主題" };
        themeButton.Click += (_, _) => _appearance.DroppedDown = true;
        var languageButton = new IconButton { Text = "語言", ShowGlyph = false, Width = Scale(76), AccessibleName = "語言" };
        var languageMenu = new ContextMenuStrip();
        foreach (var option in UiLanguage.Options)
        {
            var item = new ToolStripMenuItem(option.Id == "system" ? UiLanguage.T(option.Name) : option.Name)
            {
                Checked = UiLanguage.Choice == option.Id
            };
            item.Click += (_, _) =>
            {
                if (UiLanguage.Choice == option.Id) return;
                UiLanguage.Choice = option.Id;
                foreach (ToolStripMenuItem entry in languageMenu.Items) entry.Checked = entry == item;
                SaveSettings();
                UiLanguage.ShowMessage(this, "語言設定已儲存，重新啟動程式後套用。", "語言");
            };
            languageMenu.Items.Add(item);
        }
        languageButton.Click += (_, _) => languageMenu.Show(languageButton, new Point(0, languageButton.Height));
        Disposed += (_, _) => languageMenu.Dispose();
        _appearance.DropDownStyle = ComboBoxStyle.DropDownList;
        _appearance.Items.AddRange(ThemeOptions.Select(option => option.Label).Cast<object>().ToArray());
        _appearance.SelectedIndex = Array.FindIndex(ThemeOptions, option => option.Id == _themeChoice);
        _appearance.Dock = DockStyle.None;
        _appearance.Width = Scale(160);
        _appearance.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _appearance.Margin = Scale(new Padding(2, 2, 2, 2));
        _appearance.BackColor = SurfaceColor;
        _appearance.ForeColor = PrimaryTextColor;
        _appearance.Font = Font;
        ConfigureThemeCombo(_appearance);
        _appearance.AccessibleName = "介面外觀與配色";
        UiLanguage.SetToolTip(_sourceToolTip, _appearance, "選擇跟隨 Windows、淺色或深色配色");
        void ArrangeLanguageControls()
        {
            _appearance.Location = new Point(themeControls.ClientSize.Width - _appearance.Width - Scale(2), (themeControls.ClientSize.Height - _appearance.Height) / 2);
            languageButton.Location = new Point(_appearance.Left - languageButton.Width - Scale(3), (themeControls.ClientSize.Height - languageButton.Height) / 2);
        }
        themeControls.SizeChanged += (_, _) => ArrangeLanguageControls();
        _appearance.SelectedIndexChanged += (_, _) =>
        {
            if (_appearance.SelectedIndex < 0)
                return;
            _themeChoice = ThemeOptions[_appearance.SelectedIndex].Id;
            ApplyTheme(ResolveTheme(_themeChoice));
            QueueSettingsSave();
        };
        themeControls.Controls.Add(themeButton);
        themeControls.Controls.Add(_appearance);
        themeControls.Controls.Add(languageButton);
        ArrangeLanguageControls();
        var statusCell = new Panel { Dock = DockStyle.Fill, BackColor = SurfaceColor, Padding = Scale(new Padding(4, 0, 0, 0)) };
        var statusIcon = new IconButton { Glyph = PlayerGlyph.Info, Dock = DockStyle.Left, Width = Scale(32), Enabled = false, AccessibleName = "狀態" };
        statusCell.Controls.Add(_status);
        statusCell.Controls.Add(statusIcon);
        statusBar.Controls.Add(statusCell, 0, 0);
        statusBar.Controls.Add(_playerWindowButton, 1, 0);
        ConfigurePlayerButton(_mainPreviousButton, "上一首", 36, 36);
        ConfigurePlayerButton(_mainPlayButton, "播放／暫停", 42, 42);
        ConfigurePlayerButton(_mainNextButton, "下一首", 36, 36);
        _mainPreviousButton.Anchor = AnchorStyles.None;
        _mainPlayButton.Anchor = AnchorStyles.None;
        _mainNextButton.Anchor = AnchorStyles.None;
        _mainPreviousButton.Click += async (_, _) => await PlayRelativeAsync(-1);
        _mainPlayButton.Click += async (_, _) => await TogglePlaybackAsync();
        _mainNextButton.Click += async (_, _) => await PlayRelativeAsync(1);
        _mainPreviousButton.Enabled = false;
        _mainPlayButton.Enabled = false;
        _mainNextButton.Enabled = false;
        statusBar.Controls.Add(_mainPreviousButton, 2, 0);
        statusBar.Controls.Add(_mainPlayButton, 3, 0);
        statusBar.Controls.Add(_mainNextButton, 4, 0);
        AddStatusSeparator(statusBar, 5);
        statusBar.Controls.Add(_messagesButton, 6, 0);
        AddStatusSeparator(statusBar, 7);
        statusBar.Controls.Add(themeControls, 8, 0);
        var firstSeparator = statusBar.GetControlFromPosition(5, 0)!;
        var secondSeparator = statusBar.GetControlFromPosition(7, 0)!;
        int? statusMode = null;
        void ArrangeStatus()
        {
            var mode = resultPanel.ClientSize.Width < DisplayScale(620) ? 2 : resultPanel.ClientSize.Width < DisplayScale(880) ? 1 : 0;
            var shortPanel = resultPanel.ClientSize.Height < DisplayScale(320);
            _resultTabs.SetCompactHeight(shortPanel);
            var layoutMode = mode + (shortPanel ? 3 : 0);
            if (statusMode == layoutMode)
                return;
            statusMode = layoutMode;
            var compact = mode != 0;
            var small = mode == 2;
            resultPanel.SuspendLayout();
            statusBar.SuspendLayout();
            statusBar.SetColumnSpan(statusCell, 1);
            foreach (var control in new Control[] { _playerWindowButton, _mainPreviousButton, _mainPlayButton, _mainNextButton, firstSeparator, _messagesButton, secondSeparator, themeControls })
                statusBar.SetRow(control, compact ? 1 : 0);
            statusBar.RowCount = compact ? 2 : 1;
            statusBar.RowStyles.Clear();
            for (var row = 0; row < statusBar.RowCount; row++)
                statusBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F / statusBar.RowCount));
            if (compact)
                statusBar.SetColumnSpan(statusCell, 9);
            _playerWindowButton.Text = small ? "" : "播放器";
            _messagesButton.Text = small ? "" : "訊息";
            themeButton.Text = small ? "" : "主題";
            themeButton.Width = DisplayScale(small ? 36 : 88);
            _appearance.Width = DisplayScale(small ? 125 : 160);
            languageButton.Height = Math.Min(DisplayScale(30), themeControls.ClientSize.Height);
            ArrangeLanguageControls();
            var widths = small ? new[] { 0, 38, 36, 38, 36, 1, 38, 1, 240 }
                : compact ? new[] { 0, 96, 40, 44, 40, 1, 100, 1, 340 } : new[] { 0, 140, 50, 60, 50, 12, 130, 12, 340 };
            for (var column = 1; column < widths.Length; column++)
                statusBar.ColumnStyles[column].Width = DisplayScale(widths[column]);
            resultPanel.RowStyles[1].Height = DisplayScale(shortPanel ? (compact ? 72 : 34) : (compact ? 96 : 56));
            statusBar.ResumeLayout(true);
            resultPanel.ResumeLayout(true);
        }
        resultPanel.SizeChanged += (_, _) => ArrangeStatus();
        ArrangeStatus();
        resultPanel.Controls.Add(statusBar, 0, 1);
        resultCard.Controls.Add(resultPanel);
        void ArrangeBody()
        {
            if (arrangingBody || body.Width < DisplayScale(100) || body.Height < DisplayScale(100))
                return;
            if (_resultTabs.SelectedIndex == 3)
            {
                if (managementBody) return;
                arrangingBody = true;
                body.SuspendLayout();
                try
                {
                    body.Controls.Clear();
                    body.RowStyles.Clear();
                    body.ColumnStyles.Clear();
                    body.RowCount = body.ColumnCount = 1;
                    body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                    body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                    body.Controls.Add(resultCard, 0, 0);
                    managementBody = true;
                    stackedBody = null;
                }
                finally { body.ResumeLayout(true); arrangingBody = false; }
                return;
            }
            if (managementBody) { managementBody = false; stackedBody = null; }
            var stacked = body.Width < DisplayScale(900) && body.Height >= DisplayScale(500);
            var available = (stacked ? body.Height : body.Width) - DisplayScale(8);
            var minimum = DisplayScale(stacked ? 100 : 130);
            var remaining = DisplayScale(stacked ? 100 : 200);
            if (available < minimum + remaining)
                minimum = remaining = Math.Max(1, available / 3);
            var preferred = stacked ? sourceHeight : sourceWidth;
            var distance = Math.Clamp(preferred ?? Math.Min(DisplayScale(stacked ? 200 : 340), available * (stacked ? 35 : 32) / 100), minimum, available - remaining);
            arrangingBody = true;
            body.SuspendLayout();
            try
            {
                if (stackedBody != stacked)
                {
                    stackedBody = stacked;
                    body.Controls.Clear();
                    body.RowStyles.Clear();
                    body.ColumnStyles.Clear();
                    body.RowCount = stacked ? 3 : 1;
                    body.ColumnCount = stacked ? 1 : 3;
                    if (stacked)
                    {
                        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                        body.RowStyles.Add(new RowStyle(SizeType.Absolute, distance));
                        body.RowStyles.Add(new RowStyle(SizeType.Absolute, DisplayScale(8)));
                        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                        body.Controls.Add(providerCard, 0, 0);
                        body.Controls.Add(divider, 0, 1);
                        body.Controls.Add(resultCard, 0, 2);
                    }
                    else
                    {
                        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, distance));
                        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, DisplayScale(8)));
                        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                        body.Controls.Add(providerCard, 0, 0);
                        body.Controls.Add(divider, 1, 0);
                        body.Controls.Add(resultCard, 2, 0);
                    }
                    divider.Cursor = stacked ? Cursors.HSplit : Cursors.VSplit;
                }
                if (stacked)
                {
                    body.RowStyles[0].Height = distance;
                    body.RowStyles[1].Height = DisplayScale(8);
                }
                else
                {
                    body.ColumnStyles[0].Width = distance;
                    body.ColumnStyles[1].Width = DisplayScale(8);
                }
            }
            finally
            {
                body.ResumeLayout(true);
                arrangingBody = false;
            }
        }
        divider.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) divider.Capture = true; };
        divider.MouseUp += (_, _) => divider.Capture = false;
        divider.MouseMove += (_, _) =>
        {
            if (!divider.Capture)
                return;
            var point = body.PointToClient(Cursor.Position);
            if (stackedBody == true) sourceHeight = point.Y;
            else sourceWidth = point.X;
            ArrangeBody();
        };
        body.SizeChanged += (_, _) => ArrangeBody();
        root.Controls.Add(body, 0, 1);
        ArrangeBody();

        ApplyResultsScrollBarTheme();
        BuildPlayerWindow();
        ConfigureTextToolTips(this);
        ConfigureTextToolTips(_playerWindow);
    }

    private void CenterTextBoxInField(RoundedFieldPanel field, TextBox textBox)
    {
        textBox.Dock = DockStyle.None;
        textBox.Margin = Padding.Empty;
        textBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;

        void AlignTextBox()
        {
            var content = field.DisplayRectangle;
            var height = Math.Min(content.Height, Font.Height + Scale(4));
            textBox.SetBounds(content.Left, content.Top + Math.Max(0, (content.Height - height) / 2), content.Width, height);
        }

        field.SizeChanged += (_, _) => AlignTextBox();
        AlignTextBox();
    }

    private void BuildPlayerWindow()
    {
        _playerWindow.Text = "MusicDL 播放器";
        var workArea = Screen.FromControl(this).WorkingArea;
        var maxWindowSize = new Size(Math.Max(320, workArea.Width - Scale(40)), Math.Max(320, workArea.Height - Scale(80)));
        _playerWindow.ClientSize = new Size(Math.Min(Scale(520), maxWindowSize.Width), Math.Min(Scale(660), maxWindowSize.Height));
        _playerWindow.MinimumSize = new Size(Math.Min(Scale(340), maxWindowSize.Width), Math.Min(Scale(380), maxWindowSize.Height));
        _playerWindow.AutoScaleMode = AutoScaleMode.Dpi;
        _playerWindow.AutoScaleDimensions = new SizeF(96F, 96F);
        _playerWindow.Font = Font;
        _playerWindow.StartPosition = FormStartPosition.Manual;
        _playerWindow.FormBorderStyle = FormBorderStyle.SizableToolWindow;
        _playerWindow.ShowInTaskbar = false;
        _playerWindow.BackColor = PlayerSurfaceColor;
        _playerWindow.FormClosing += (_, e) =>
        {
            if (!_shuttingDown && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                _playerWindow.Hide();
            }
        };

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = Scale(new Padding(20, 18, 20, 18)), BackColor = PlayerSurfaceColor };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(76)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(84)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(72)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(60)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(110)));
        _artwork.Dock = DockStyle.Fill;
        _artwork.Margin = Scale(new Padding(4, 0, 4, 8));
        _artwork.SizeMode = PictureBoxSizeMode.Zoom;
        _artwork.Image = CreateDefaultArtwork();
        layout.Controls.Add(_artwork, 0, 0);

        var metadata = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = PlayerSurfaceColor, Padding = Scale(new Padding(8, 4, 8, 2)) };
        metadata.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        metadata.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        _nowPlayingTitle.Text = "尚未播放歌曲";
        _nowPlayingTitle.Dock = DockStyle.Fill;
        _nowPlayingTitle.ForeColor = PrimaryTextColor;
        _nowPlayingTitle.Font = new Font(Font.FontFamily, Font.Size * 1.5F, FontStyle.Bold);
        _nowPlayingTitle.TextAlign = ContentAlignment.MiddleCenter;
        _nowPlayingTitle.AutoEllipsis = true;
        _nowPlayingArtist.Text = "選取歌曲後，按播放或雙擊開始";
        _nowPlayingArtist.Dock = DockStyle.Fill;
        _nowPlayingArtist.ForeColor = SecondaryTextColor;
        _nowPlayingArtist.Font = Font;
        _nowPlayingArtist.TextAlign = ContentAlignment.MiddleCenter;
        _nowPlayingArtist.AutoEllipsis = true;
        metadata.Controls.Add(_nowPlayingTitle, 0, 0);
        metadata.Controls.Add(_nowPlayingArtist, 0, 1);
        layout.Controls.Add(metadata, 0, 1);

        _elapsedTime.Text = "00:00:00";
        _elapsedTime.ForeColor = SecondaryTextColor;
        _elapsedTime.TextAlign = ContentAlignment.MiddleLeft;
        _elapsedTime.Dock = DockStyle.Fill;
        _elapsedTime.Margin = Padding.Empty;
        _elapsedTime.AutoSize = false;
        _elapsedTime.Font = new Font(Font.FontFamily, Font.Size * 1.1F);
        _totalTime.Text = "00:00:00";
        _totalTime.ForeColor = SecondaryTextColor;
        _totalTime.TextAlign = ContentAlignment.MiddleRight;
        _totalTime.Dock = DockStyle.Fill;
        _totalTime.Margin = Padding.Empty;
        _totalTime.AutoSize = false;
        _totalTime.Font = new Font(Font.FontFamily, Font.Size * 1.1F);
        _seekBar.Dock = DockStyle.Fill;
        _seekBar.Minimum = 0;
        _seekBar.Maximum = 1000;
        _seekBar.TickStyle = TickStyle.None;
        _seekBar.AutoSize = false;
        _seekBar.Height = Scale(30);
        _seekBar.Margin = Padding.Empty;
        _seekBar.BackColor = PlayerSurfaceColor;
        _seekBar.Enabled = false;
        _seekBar.MouseDown += (_, _) => _seeking = true;
        _seekBar.MouseUp += async (_, _) =>
        {
            _seeking = false;
            await SeekToSliderAsync();
        };
        var progressHost = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = PlayerSurfaceColor };
        progressHost.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        progressHost.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        progressHost.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var progress = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, BackColor = PlayerSurfaceColor };
        progress.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        progress.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        progress.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
        progress.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        progress.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
        progress.Controls.Add(_elapsedTime, 0, 1);
        progress.Controls.Add(_seekBar, 0, 0);
        progress.SetColumnSpan(_seekBar, 3);
        progress.Controls.Add(_totalTime, 2, 1);
        progressHost.Controls.Add(progress, 0, 0);
        progressHost.SetRowSpan(progress, 2);
        layout.Controls.Add(progressHost, 0, 2);

        var transportHost = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = PlayerSurfaceColor };
        transportHost.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        transportHost.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Scale(220)));
        transportHost.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var transport = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = PlayerSurfaceColor, Padding = Scale(new Padding(4, 9, 4, 0)) };
        ConfigurePlayerButton(_previousButton, "上一首", 42, 42);
        ConfigurePlayerButton(_playButton, "播放", 50, 50);
        ConfigurePlayerButton(_nextButton, "下一首", 42, 42);
        ConfigurePlayerButton(_stopPlaybackButton, "停止", 42, 42);
        _previousButton.Enabled = false;
        _playButton.Enabled = false;
        _nextButton.Enabled = false;
        _stopPlaybackButton.Enabled = false;
        _previousButton.Click += async (_, _) => await PlayRelativeAsync(-1);
        _playButton.Click += async (_, _) => await TogglePlaybackAsync();
        _nextButton.Click += async (_, _) => await PlayRelativeAsync(1);
        _stopPlaybackButton.Click += async (_, _) => await StopPlaybackAsync();
        transport.Controls.Add(_previousButton);
        transport.Controls.Add(_playButton);
        transport.Controls.Add(_nextButton);
        transport.Controls.Add(_stopPlaybackButton);
        transportHost.Controls.Add(transport, 1, 0);
        layout.Controls.Add(transportHost, 0, 3);

        var volumeHost = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = PlayerSurfaceColor };
        volumeHost.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        volumeHost.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Scale(220)));
        volumeHost.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var volume = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = PlayerSurfaceColor, Padding = Scale(new Padding(4, 13, 0, 0)) };
        ConfigurePlayerButton(_volumeButton, "靜音／恢復音量", 36, 36);
        _volumeSlider.Minimum = 0;
        _volumeSlider.Maximum = 100;
        _volumeSlider.Value = 80;
        _volumeSlider.TickStyle = TickStyle.None;
        _volumeSlider.AutoSize = false;
        _volumeSlider.Width = Scale(150);
        _volumeSlider.Height = Scale(30);
        _volumeSlider.BackColor = PlayerSurfaceColor;
        _volumeSlider.ValueChanged += (_, _) =>
        {
            _volume = _volumeSlider.Value / 100f;
            if (_volume > 0)
                _volumeBeforeMute = _volume;
            _player.SetVolume(_volume);
            _volumeButton.Glyph = _volume == 0 ? PlayerGlyph.Muted : PlayerGlyph.Volume;
            _volumeButton.Invalidate();
        };
        _volumeButton.Click += (_, _) =>
        {
            _volumeSlider.Value = _volumeSlider.Value == 0 ? Math.Clamp((int)Math.Round(_volumeBeforeMute * 100), 1, 100) : 0;
        };
        volume.Controls.Add(_volumeButton);
        volume.Controls.Add(_volumeSlider);
        volumeHost.Controls.Add(volume, 1, 0);
        layout.Controls.Add(volumeHost, 0, 4);
        var loudnessPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, BackColor = PlayerSurfaceColor
        };
        loudnessPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        loudnessPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Scale(160)));
        loudnessPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 36));
        loudnessPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 32));
        loudnessPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 32));
        _loudnessEnabled.ForeColor = PrimaryTextColor;
        _loudnessEnabled.Anchor = AnchorStyles.Left;
        _targetLufs.Value = (decimal)Math.Clamp(_settings.TargetLufs ?? -18, -36, -10);
        _targetLufs.Dock = DockStyle.Fill;
        _targetLufs.ValueChanged += (_, _) =>
        {
            _loudnessManager.Target = _targetLufs.Value;
            UpdateLoudnessPlayback();
            QueueSettingsSave();
        };
        _loudnessEnabled.CheckedChanged += (_, _) =>
        {
            if (!_loudnessEnabled.Checked)
            {
                _loudnessCancellation?.Cancel();
                _loudnessCancellation?.Dispose();
                _loudnessCancellation = null;
            }
            UpdateLoudnessPlayback();
            if (_loudnessEnabled.Checked && _loudnessMeasurement is null)
                BeginLoudnessAnalysis();
            QueueSettingsSave();
        };
        var targetLabel = new SingleLineLabel { Text = "目標音量", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = SecondaryTextColor };
        _loudnessStatus.Dock = DockStyle.Fill;
        _loudnessStatus.ForeColor = SecondaryTextColor;
        _loudnessStatus.TextAlign = ContentAlignment.MiddleLeft;
        _loudnessStatus.Text = "尚未播放";
        loudnessPanel.Controls.Add(_loudnessEnabled, 0, 0);
        loudnessPanel.SetColumnSpan(_loudnessEnabled, 2);
        loudnessPanel.Controls.Add(targetLabel, 0, 1);
        loudnessPanel.Controls.Add(_targetLufs, 1, 1);
        loudnessPanel.Controls.Add(_loudnessStatus, 0, 2);
        loudnessPanel.SetColumnSpan(_loudnessStatus, 2);
        UiLanguage.SetToolTip(_sourceToolTip, _targetLufs, "選擇較小、一般或較大音量");
        UiLanguage.SetToolTip(_sourceToolTip, _loudnessEnabled, "播放時依目標響度調整音量");
        layout.Controls.Add(loudnessPanel, 0, 5);
        bool? compactPlayer = null;
        layout.SizeChanged += (_, _) =>
        {
            var compact = layout.ClientSize.Height < Scale(520);
            if (compactPlayer == compact) return;
            compactPlayer = compact;
            layout.SuspendLayout();
            layout.Padding = Scale(compact ? new Padding(12, 8, 12, 8) : new Padding(20, 18, 20, 18));
            var heights = compact ? new[] { 52, 68, 52, 44, 96 } : new[] { 76, 84, 72, 60, 110 };
            for (var index = 0; index < heights.Length; index++)
                layout.RowStyles[index + 1].Height = Scale(heights[index]);
            transport.Padding = Scale(new Padding(4, compact ? 0 : 9, 4, 0));
            volume.Padding = Scale(new Padding(4, compact ? 2 : 13, 0, 0));
            layout.ResumeLayout(true);
        };
        _playerWindow.Controls.Add(layout);
    }

    private void ConfigureDownloadGrid(DataGridView grid, params (string Name, string Header, float FillWeight)[] columns)
    {
        grid.Dock = DockStyle.Fill;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.ReadOnly = true;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.BackgroundColor = SurfaceColor;
        grid.GridColor = BorderColor;
        grid.BorderStyle = BorderStyle.None;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.ColumnHeadersHeight = Math.Max(Scale(32), Font.Height + Scale(14));
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = HeaderColor;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = SecondaryTextColor;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font(Font.FontFamily, Font.Size * 0.9F, FontStyle.Bold);
        grid.DefaultCellStyle.BackColor = SurfaceColor;
        grid.DefaultCellStyle.ForeColor = PrimaryTextColor;
        grid.DefaultCellStyle.SelectionBackColor = SelectionColor;
        grid.DefaultCellStyle.SelectionForeColor = PrimaryTextColor;
        grid.DefaultCellStyle.Font = Font;
        ConfigureSingleLineGrid(grid);
        grid.AlternatingRowsDefaultCellStyle.BackColor = AlternateRowColor;
        grid.RowTemplate.Height = Math.Max(Scale(30), Font.Height + Scale(14));
        foreach (var column in columns)
        {
            if (column.Name is "Pause" or "Cancel")
                grid.Columns.Add(new DataGridViewButtonColumn { Name = column.Name, HeaderText = column.Header, FillWeight = column.FillWeight, FlatStyle = FlatStyle.Flat, SortMode = DataGridViewColumnSortMode.NotSortable });
            else
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = column.Name, HeaderText = column.Header, FillWeight = column.FillWeight, SortMode = DataGridViewColumnSortMode.NotSortable });
        }
    }

    private static void ConfigureSingleLineGrid(DataGridView grid)
    {
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        grid.ShowCellToolTips = true;
        grid.CellMouseEnter += (_, e) =>
        {
            if (e.ColumnIndex < 0)
                return;
            if (e.RowIndex < 0)
            {
                grid.Columns[e.ColumnIndex].HeaderCell.ToolTipText = grid.Columns[e.ColumnIndex].HeaderText;
                return;
            }
            var cell = grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
            cell.ToolTipText = Convert.ToString(cell.FormattedValue) ?? string.Empty;
        };
    }

    private void ConfigureTextToolTips(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            if (control is SingleLineLabel or IconButton or TextBox)
            {
                void UpdateToolTip() => UiLanguage.SetToolTip(_textToolTip, control,
                    string.IsNullOrEmpty(control.Text) ? control.AccessibleName : control.Text);
                UpdateToolTip();
                control.TextChanged += (_, _) => UpdateToolTip();
            }
            ConfigureTextToolTips(control);
        }
    }

    private void DrawSourceItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _sources.Items.Count)
            return;

        var option = (SourceOption)_sources.Items[e.Index];
        var selected = (e.State & DrawItemState.Selected) != 0;
        var disabled = option.DisabledReason is not null;
        var background = selected ? SelectionColor : SurfaceColor;
        var foreground = disabled ? SecondaryTextColor : PrimaryTextColor;
        using (var brush = new SolidBrush(background))
            e.Graphics.FillRectangle(brush, e.Bounds);

        var checkSize = Math.Max(14, Font.Height - 4);
        var checkBox = new Rectangle(e.Bounds.Left + Scale(15), e.Bounds.Top + (e.Bounds.Height - checkSize) / 2, checkSize, checkSize);
        if (_sources.GetItemChecked(e.Index))
        {
            using var fill = new SolidBrush(disabled ? SecondaryTextColor : AccentColor);
            e.Graphics.FillRoundedRectangle(fill, checkBox, 3);
            using var check = new Pen(Color.White, Math.Max(1.5F, Font.Size / 6F));
            e.Graphics.DrawLines(check, [new Point(checkBox.Left + checkSize / 5, checkBox.Top + checkSize / 2), new Point(checkBox.Left + checkSize * 2 / 5, checkBox.Top + checkSize * 3 / 4), new Point(checkBox.Right - checkSize / 5, checkBox.Top + checkSize / 4)]);
        }
        else
        {
            using var fill = new SolidBrush(SurfaceColor);
            using var outline = new Pen(BorderColor);
            e.Graphics.FillRoundedRectangle(fill, checkBox, 3);
            using var outlinePath = new GraphicsPath();
            var radius = Math.Min(3, checkSize / 2);
            var diameter = radius * 2;
            outlinePath.AddArc(checkBox.Left, checkBox.Top, diameter, diameter, 180, 90);
            outlinePath.AddArc(checkBox.Right - diameter, checkBox.Top, diameter, diameter, 270, 90);
            outlinePath.AddArc(checkBox.Right - diameter, checkBox.Bottom - diameter, diameter, diameter, 0, 90);
            outlinePath.AddArc(checkBox.Left, checkBox.Bottom - diameter, diameter, diameter, 90, 90);
            outlinePath.CloseFigure();
            e.Graphics.DrawPath(outline, outlinePath);
        }

        var textBounds = new Rectangle(checkBox.Right + Scale(12), e.Bounds.Top, e.Bounds.Right - checkBox.Right - Scale(14), e.Bounds.Height);
        var sourceText = UiLanguage.T(DisplaySourceName(option.Name))
            + (option.DisabledReason is null ? string.Empty : UiLanguage.T("（停用）"));
        TextRenderer.DrawText(e.Graphics, sourceText, Font, textBounds, foreground,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        if ((e.State & DrawItemState.Focus) != 0)
            ControlPaint.DrawFocusRectangle(e.Graphics, e.Bounds, PrimaryTextColor, background);
    }

    private void ShowPlayerWindow()
    {
        if (_playerWindow.IsDisposed)
            return;
        if (!_playerWindow.Visible)
        {
            var area = Screen.FromControl(this).WorkingArea;
            var x = Math.Clamp(Bounds.Right - _playerWindow.Width - 24, area.Left, area.Right - _playerWindow.Width);
            var y = Math.Clamp(Bounds.Bottom - _playerWindow.Height - 24, area.Top, area.Bottom - _playerWindow.Height);
            _playerWindow.Location = new Point(x, y);
            _playerWindow.Show(this);
        }
        _playerWindow.BringToFront();
    }

    private void ShowMessagesDialog()
    {
        var workArea = Screen.FromControl(this).WorkingArea;
        var maxDialogSize = new Size(Math.Max(320, workArea.Width - Scale(40)), Math.Max(320, workArea.Height - Scale(80)));
        using var viewer = new Form
        {
            Text = "MusicDL 訊息紀錄",
            ClientSize = new Size(Math.Min(Scale(760), maxDialogSize.Width), Math.Min(Scale(440), maxDialogSize.Height)),
            MinimumSize = new Size(Math.Min(Scale(560), maxDialogSize.Width), Math.Min(Scale(340), maxDialogSize.Height)),
            AutoScaleMode = AutoScaleMode.Font,
            Font = Font,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = SurfaceColor,
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = Scale(new Padding(10)),
            BackColor = SurfaceColor,
            ColumnCount = 1,
            RowCount = 3,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(36)));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var updateSource = new TextBox
        {
            Dock = DockStyle.Fill,
            Text = _settings.UpdateRepositoryUrl ?? "",
            PlaceholderText = UiLanguage.Current == "zh-TW" ? "https://github.com/擁有者/儲存庫" : "https://github.com/owner/repository",
            BackColor = InputColor,
            ForeColor = PrimaryTextColor,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = Scale(new Padding(2)),
        };
        var saveUpdateSource = new IconButton
        {
            Glyph = PlayerGlyph.CheckAll,
            Text = "儲存網址",
            Dock = DockStyle.Fill,
            Margin = Scale(new Padding(2)),
            Outline = true,
        };
        var updateSourceRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = SurfaceColor,
            Margin = Padding.Empty,
        };
        updateSourceRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        updateSourceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        updateSourceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Scale(112)));
        updateSourceRow.Controls.Add(new Label
        {
            Text = "更新來源",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            ForeColor = SecondaryTextColor,
            BackColor = SurfaceColor,
            Margin = Scale(new Padding(2, 0, 8, 0)),
        }, 0, 0);
        updateSourceRow.Controls.Add(updateSource, 1, 0);
        updateSourceRow.Controls.Add(saveUpdateSource, 2, 0);
        var updateStatus = new Label
        {
            Text = string.IsNullOrWhiteSpace(_settings.UpdateRepositoryUrl)
                ? "尚未設定 GitHub 儲存庫網址。"
                : "設定 GitHub 儲存庫網址後，可檢查最新 Release。",
            Dock = DockStyle.Fill,
            AutoSize = true,
            ForeColor = SecondaryTextColor,
            BackColor = SurfaceColor,
            Padding = Scale(new Padding(2, 5, 2, 8)),
        };
        var messages = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            WordWrap = false,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            BorderStyle = BorderStyle.None,
            BackColor = SurfaceColor,
            ForeColor = PrimaryTextColor,
            Font = new Font("Consolas", Font.Size * 0.9F),
            Text = string.IsNullOrWhiteSpace(_log.Text) ? "目前沒有訊息。" : _log.Text,
        };
        layout.Controls.Add(updateSourceRow, 0, 0);
        layout.Controls.Add(updateStatus, 0, 1);
        layout.Controls.Add(messages, 0, 2);
        viewer.Controls.Add(layout);
        saveUpdateSource.Click += (_, _) => SaveUpdateSource(updateSource.Text, updateStatus);
        ApplyThemeToControl(viewer, _activeTheme, _activeTheme);
        _messagesDialog = viewer;
        try
        {
            UiLanguage.Bind(viewer);
            viewer.ShowDialog(this);
        }
        finally
        {
            _messagesDialog = null;
        }
    }

    private static string CurrentAppVersion =>
        typeof(MainForm).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    private void SaveUpdateSource(string value, Label status)
    {
        var repositoryUrl = value.Trim();
        if (repositoryUrl.Length > 0 && !TryParseGitHubRepository(repositoryUrl, out _, out _))
        {
            status.Text = "請輸入 https://github.com/擁有者/儲存庫 格式的網址。";
            return;
        }

        _settings = _settings with { UpdateRepositoryUrl = repositoryUrl };
        SaveSettings();
        status.Text = repositoryUrl.Length == 0 ? "已清除更新來源網址。" : "更新來源網址已儲存。";
    }

    private void ShowVersionUpdateDialog()
    {
        var value = _settings.UpdateRepositoryUrl ?? "";
        Uri? releaseUri = TryParseGitHubRepository(value, out var owner, out var repository)
            ? new Uri($"https://github.com/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repository)}/releases/latest")
            : null;
        using var dialog = new VersionUpdateDialog(CurrentAppVersion, releaseUri,
            updateDialog => CheckForUpdatesAsync(value, updateDialog));
        dialog.ShowDialog(this);
    }

    private async Task CheckForUpdatesAsync(string value, VersionUpdateDialog dialog)
    {
        var status = dialog.StatusLabel;
        var button = dialog.CheckButton;
        var repositoryUrl = value.Trim();
        if (!TryParseGitHubRepository(repositoryUrl, out var owner, out var repository))
        {
            dialog.SetStatus("請先在「訊息」設定有效的 GitHub 儲存庫網址。");
            return;
        }

        _settings = _settings with { UpdateRepositoryUrl = repositoryUrl };
        SaveSettings();
        button.Enabled = false;
        dialog.SetStatus("正在檢查 GitHub Releases…");
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"https://api.github.com/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repository)}/releases/latest");
            request.Headers.UserAgent.ParseAdd($"MusicDLPortable/{CurrentAppVersion}");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await _updateClient.SendAsync(request);
            if (dialog.IsDisposed || dialog.Disposing) return;
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                using var repositoryRequest = new HttpRequestMessage(HttpMethod.Get,
                    $"https://api.github.com/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repository)}");
                repositoryRequest.Headers.UserAgent.ParseAdd($"MusicDLPortable/{CurrentAppVersion}");
                repositoryRequest.Headers.Accept.ParseAdd("application/vnd.github+json");
                using var repositoryResponse = await _updateClient.SendAsync(repositoryRequest);
                if (repositoryResponse.StatusCode != System.Net.HttpStatusCode.NotFound)
                    repositoryResponse.EnsureSuccessStatusCode();
                var message = repositoryResponse.IsSuccessStatusCode
                    ? "已連線 GitHub，尚無正式更新版本。"
                    : "找不到最新 Release，請確認網址及該儲存庫是否已發布版本。";
                dialog.SetStatus(message);
                return;
            }
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = document.RootElement;
            var tag = root.GetProperty("tag_name").GetString()?.Trim();
            var releaseUrl = root.GetProperty("html_url").GetString();
            if (string.IsNullOrWhiteSpace(tag) || !Uri.TryCreate(releaseUrl, UriKind.Absolute, out var releaseUri)
                || releaseUri.Scheme != Uri.UriSchemeHttps || releaseUri.Host != "github.com")
            {
                dialog.SetStatus("GitHub Release 回傳的版本或下載網址格式無效。");
                return;
            }

            dialog.SetReleaseUri(releaseUri);
            if (!IsNewerRelease(CurrentAppVersion, tag))
            {
                var message = $"目前已是最新版本（{CurrentAppVersion}）。";
                dialog.SetStatus(message);
                return;
            }

            dialog.SetStatus($"發現新版 {tag}，目前版本為 {CurrentAppVersion}。");
            var asset = GitHubReleaseDownload.FindPortableZip(root, owner, repository, tag);
            if (asset is null)
            {
                if (UiLanguage.ShowMessage(dialog, "找不到適用的免安裝 ZIP，是否開啟發布頁？",
                        "發現更新", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                    Process.Start(new ProcessStartInfo(releaseUri.ToString()) { UseShellExecute = true });
                return;
            }
            if (UiLanguage.ShowMessage(dialog, $"發現 MusicDL Portable 新版 {tag}。是否下載更新 ZIP？",
                    "發現更新", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                await DownloadUpdateAsync(asset, status, dialog);
        }
        catch (HttpRequestException ex)
        {
            dialog.SetStatus("更新檢查失敗，請確認網路連線或 GitHub API 限流狀態。");
            AppendLog("更新檢查失敗：" + ex.Message);
        }
        catch (TaskCanceledException)
        {
            dialog.SetStatus("更新檢查逾時，請稍後再試。");
        }
        catch (Exception ex)
        {
            dialog.SetStatus("更新檢查失敗，請查看訊息紀錄。");
            AppendLog("更新檢查失敗：" + ex.Message);
        }
        finally
        {
            if (!button.IsDisposed)
                button.Enabled = true;
        }
    }

    private async Task DownloadUpdateAsync(GitHubReleaseDownload.Asset asset, Label status, Form owner)
    {
        using var save = new SaveFileDialog
        {
            Title = UiLanguage.T("儲存更新檔"),
            FileName = asset.Name,
            Filter = "ZIP (*.zip)|*.zip",
            DefaultExt = "zip",
            AddExtension = true,
            OverwritePrompt = true
        };
        if (save.ShowDialog(owner) != DialogResult.OK) return;

        using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(30));
        using var dialog = new Form
        {
            Text = UiLanguage.T("下載更新"),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(Scale(360), Scale(112)),
            BackColor = SurfaceColor,
            ForeColor = PrimaryTextColor
        };
        var label = new Label { Text = UiLanguage.T("正在下載更新…"), AutoEllipsis = true,
            Location = new Point(Scale(12), Scale(10)), Size = new Size(Scale(336), Scale(24)) };
        var bar = new ProgressBar { Location = new Point(Scale(12), Scale(39)), Size = new Size(Scale(336), Scale(17)) };
        var cancel = new Button { Text = UiLanguage.T("取消"), Location = new Point(Scale(258), Scale(69)),
            Size = new Size(Scale(90), Scale(30)) };
        cancel.Click += (_, _) => dialog.Close();
        dialog.FormClosing += (_, _) => cancellation.Cancel();
        dialog.Controls.AddRange([label, bar, cancel]);
        dialog.Show(owner);
        var progress = new Progress<int>(percent =>
        {
            if (dialog.IsDisposed) return;
            bar.Value = Math.Clamp(percent, 0, 100);
            label.Text = UiLanguage.T($"正在下載更新 {percent}%");
            status.Text = label.Text;
        });
        try
        {
            await GitHubReleaseDownload.DownloadAsync(_updateClient, asset, save.FileName, progress, cancellation.Token);
            if (!dialog.IsDisposed) dialog.Close();
            if (!IsDisposed && !Disposing)
                UiLanguage.ShowMessage(this, $"更新檔已下載至 {save.FileName}。請解壓至新資料夾後執行。",
                    "下載更新", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException)
        {
            if (!dialog.IsDisposed) dialog.Close();
            if (!IsDisposed) status.Text = "更新下載已取消。";
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException or UnauthorizedAccessException)
        {
            if (!dialog.IsDisposed) dialog.Close();
            if (!IsDisposed && !Disposing)
            {
                status.Text = "更新下載失敗，請稍後再試。";
                AppendLog("更新下載失敗：" + ex.Message);
                UiLanguage.ShowMessage(this, ex is InvalidDataException ? ex.Message : "更新下載失敗，請稍後再試。",
                    "下載失敗", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        finally
        {
            if (!dialog.IsDisposed) dialog.Close();
        }
    }

    private static bool TryParseGitHubRepository(string value, out string owner, out string repository)
    {
        owner = "";
        repository = "";
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
            return false;

        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2)
            return false;

        owner = Uri.UnescapeDataString(segments[0]);
        repository = Uri.UnescapeDataString(segments[1]);
        if (repository.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
            repository = repository[..^4];
        return owner.Length > 0 && repository.Length > 0;
    }

    private static bool IsNewerRelease(string current, string latest)
    {
        static string Normalize(string value) => value.Trim().TrimStart('v', 'V');
        var normalizedCurrent = Normalize(current);
        var normalizedLatest = Normalize(latest);
        if (Version.TryParse(normalizedCurrent, out var currentVersion)
            && Version.TryParse(normalizedLatest, out var latestVersion))
            return latestVersion > currentVersion;
        return !string.Equals(normalizedCurrent, normalizedLatest, StringComparison.OrdinalIgnoreCase);
    }

    private void ConfigurePlayerButton(IconButton button, string accessibleName, int width, int height)
    {
        button.Width = Scale(width);
        button.Height = Scale(height);
        button.Margin = Scale(new Padding(3, 0, 3, 0));
        button.BackColor = PlayerSurfaceColor;
        button.AccessibleName = accessibleName;
        UiLanguage.SetToolTip(_sourceToolTip, button, accessibleName);
    }

    private void AddStatusSeparator(TableLayoutPanel statusBar, int column)
    {
        var separator = new Panel { Dock = DockStyle.Fill, BackColor = SurfaceColor };
        separator.Paint += (_, e) =>
        {
            using var line = new Pen(BorderColor, Scale(1));
            var x = separator.Width / 2;
            e.Graphics.DrawLine(line, x, Scale(15), x, separator.Height - Scale(15));
        };
        statusBar.Controls.Add(separator, column, 0);
    }

    private Label StyledLabel(string text, float size, Color color, FontStyle style = FontStyle.Regular) =>
        new SingleLineLabel { Text = UiLanguage.T(text), TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill, ForeColor = color, Font = new Font(Font.FontFamily, Font.Size * (size / 10F), style), AutoEllipsis = true };

    internal static void ConfigureThemeCombo(ComboBox combo, bool centerText = false)
    {
        combo.FlatStyle = FlatStyle.Flat;
        combo.DrawMode = DrawMode.OwnerDrawFixed;
        combo.ItemHeight = Math.Max(24, combo.Font.Height + 6);
        if (centerText && combo is ThemedComboBox themedCombo)
            themedCombo.CenterText = true;
        combo.HandleCreated += (_, _) => SetWindowTheme(combo.Handle, string.Empty, string.Empty);
        combo.DrawItem += (_, e) =>
        {
            var background = e.Index >= 0 && (e.State & DrawItemState.Selected) != 0 ? SelectionColor : InputColor;
            using var brush = new SolidBrush(background);
            e.Graphics.FillRectangle(brush, e.Bounds);
            var text = e.Index >= 0 ? combo.GetItemText(combo.Items[e.Index]) : combo.Text;
            var alignment = centerText ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left;
            TextRenderer.DrawText(e.Graphics, UiLanguage.T(text), combo.Font, e.Bounds, PrimaryTextColor,
                alignment | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if ((e.State & DrawItemState.Focus) != 0)
                ControlPaint.DrawFocusRectangle(e.Graphics, e.Bounds, PrimaryTextColor, background);
        };
    }

    private sealed class SingleLineLabel : Label
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            var bounds = new Rectangle(Padding.Left, Padding.Top,
                Math.Max(0, ClientSize.Width - Padding.Horizontal), Math.Max(0, ClientSize.Height - Padding.Vertical));
            var alignment = TextAlign switch
            {
                ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => TextFormatFlags.HorizontalCenter,
                ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => TextFormatFlags.Right,
                _ => TextFormatFlags.Left,
            };
            var vertical = TextAlign switch
            {
                ContentAlignment.TopLeft or ContentAlignment.TopCenter or ContentAlignment.TopRight => TextFormatFlags.Top,
                ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => TextFormatFlags.Bottom,
                _ => TextFormatFlags.VerticalCenter,
            };
            var text = Text.Replace("\r", " ").Replace("\n", " ");
            TextRenderer.DrawText(e.Graphics, text, Font, bounds, Enabled ? ForeColor : SystemColors.GrayText,
                alignment | vertical | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    private sealed class ThemedTabControl : Panel
    {
        private readonly Panel _tabHeader = new() { Dock = DockStyle.Top, Height = 42, BackColor = CanvasColor, Padding = new Padding(2, 2, 2, 2) };
        private readonly Panel _pageHost = new() { Dock = DockStyle.Fill, BackColor = CanvasColor };
        private readonly IconButton[] _tabButtons = new IconButton[4];
        private int _selectedIndex = -1;
        private bool _compactHeight;
        private bool _arrangingHeader;
        private Control? _searchActions;
        private Control? _completedActions;
        private FlowLayoutPanel? _queueActions;
        private (IconButton Button, int Width)[] _queueActionWidths = [];
        private int _queueActionsWidth;

        public List<ThemedTabPage> TabPages { get; } = [];
        public int TabCount => TabPages.Count;
        public event EventHandler? SelectedIndexChanged;

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int SelectedIndex { get => _selectedIndex; set => SelectPage(value); }

        public ThemedTabControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            _tabHeader.SizeChanged += (_, _) => UpdateTabGlyphs();
            Controls.Add(_pageHost);
            Controls.Add(_tabHeader);
        }

        public void AddPages(params ThemedTabPage[] pages)
        {
            _tabHeader.BackColor = CanvasColor;
            _pageHost.BackColor = CanvasColor;
            var glyphs = new[] { PlayerGlyph.Search, PlayerGlyph.Download, PlayerGlyph.CheckAll, PlayerGlyph.Volume };
            for (var index = 0; index < pages.Length; index++)
            {
                var page = pages[index];
                page.Dock = DockStyle.Fill;
                page.Margin = Padding.Empty;
                page.Visible = false;
                TabPages.Add(page);
                _pageHost.Controls.Add(page);

                var button = new IconButton
                {
                    Dock = DockStyle.None,
                    Margin = new Padding(ScaleValue(4), ScaleValue(2), ScaleValue(4), ScaleValue(2)),
                    Glyph = glyphs[index],
                    Text = page.Text,
                    Outline = true,
                };
                var selectedIndex = index;
                button.Click += (_, _) => SelectPage(selectedIndex);
                _tabButtons[index] = button;
                _tabHeader.Controls.Add(button);
            }

            SelectPage(0, raiseEvent: false);
            UpdateTabGlyphs();
        }

        public void SetSearchActions(Control actions)
        {
            _searchActions = actions;
            _tabHeader.Controls.Add(actions);
            UpdateTabGlyphs();
        }

        public void SetCompletedActions(Control actions)
        {
            _completedActions = actions;
            _tabHeader.Controls.Add(actions);
            UpdateTabGlyphs();
        }

        public void SetQueueActions(FlowLayoutPanel actions)
        {
            _queueActions = actions;
            _queueActionsWidth = actions.Width;
            _queueActionWidths = actions.Controls.Cast<IconButton>().Select(button => (button, button.Width)).ToArray();
            _tabHeader.Controls.Add(actions);
            UpdateTabGlyphs();
        }

        private void UpdateTabGlyphs()
        {
            if (_arrangingHeader)
                return;
            var buttons = _tabButtons.Where(button => button is not null).ToArray();
            if (buttons.Length == 0)
                return;
            _arrangingHeader = true;
            try
            {
                var scale = DeviceDpi / 96F;
                var textWidths = buttons.Select(button => TextRenderer.MeasureText(button.Text, button.Font, Size.Empty, TextFormatFlags.NoPadding).Width).ToArray();
                var innerWidth = Math.Max(1, _tabHeader.ClientSize.Width - _tabHeader.Padding.Horizontal);
                var margins = buttons.Sum(button => button.Margin.Horizontal);
                var plainPadding = (int)Math.Round(ScaleValue(20) * scale);
                var glyphPadding = (int)Math.Round(ScaleValue(56) * scale);
                var rowHeight = Math.Max(Font.Height + 8, (int)Math.Round(ScaleValue(_compactHeight ? 32 : 42) * scale));
                if (_queueActions is not null)
                {
                    var queueWidth = Math.Min(_queueActionsWidth, innerWidth);
                    _queueActions.Width = queueWidth;
                    var marginsWidth = _queueActionWidths.Sum(item => item.Button.Margin.Horizontal);
                    var originalWidth = Math.Max(1, _queueActionsWidth - marginsWidth);
                    foreach (var (button, originalButtonWidth) in _queueActionWidths)
                    {
                        button.Width = Math.Max(1, (int)Math.Floor(originalButtonWidth * (double)Math.Max(1, queueWidth - marginsWidth) / originalWidth));
                        button.ShowGlyph = button.Width >= originalButtonWidth;
                    }
                }
                var actions = _selectedIndex == 0 ? _searchActions : _selectedIndex == 1 ? _queueActions : _selectedIndex == 2 ? _completedActions : null;
                var showActions = actions is not null;
                var sameRow = showActions && (_selectedIndex == 2 || textWidths.Sum() + plainPadding * buttons.Length + margins + actions!.Width + _tabHeader.Padding.Horizontal <= innerWidth);
                var available = Math.Max(1, innerWidth - margins - (sameRow ? actions!.Width + _tabHeader.Padding.Horizontal : 0));
                var showGlyph = !_compactHeight && textWidths.Sum() + glyphPadding * buttons.Length <= available;
                var padding = showGlyph ? glyphPadding : plainPadding;
                var total = textWidths.Sum() + padding * buttons.Length;
                var left = _tabHeader.Padding.Left;
                for (var index = 0; index < buttons.Length; index++)
                {
                    var button = buttons[index];
                    button.ShowGlyph = showGlyph;
                    var width = textWidths[index] + padding;
                    width = Math.Max(1, total > available ? (int)Math.Floor(width * (double)available / total) : width);
                    button.Bounds = new Rectangle(left + button.Margin.Left, _tabHeader.Padding.Top + button.Margin.Top,
                        width, Math.Max(1, rowHeight - _tabHeader.Padding.Vertical - button.Margin.Vertical));
                    left += width + button.Margin.Horizontal;
                    button.Invalidate();
                }
                var extraHeight = showActions && !sameRow ? actions!.Height + _tabHeader.Padding.Vertical : 0;
                if (_searchActions is not null)
                    _searchActions.Visible = actions == _searchActions;
                if (_completedActions is not null)
                    _completedActions.Visible = actions == _completedActions;
                if (_queueActions is not null)
                    _queueActions.Visible = actions == _queueActions;
                if (actions is not null)
                    actions.Location = new Point(
                        Math.Max(_tabHeader.Padding.Left, _tabHeader.ClientSize.Width - _tabHeader.Padding.Right - actions.Width),
                        sameRow ? Math.Max(_tabHeader.Padding.Top, (rowHeight - actions.Height) / 2) : rowHeight + _tabHeader.Padding.Top);
                if (_tabHeader.Height != rowHeight + extraHeight)
                    _tabHeader.Height = rowHeight + extraHeight;
            }
            finally
            {
                _arrangingHeader = false;
            }
        }

        public void SetCompactHeight(bool compact)
        {
            if (_compactHeight == compact)
                return;
            _compactHeight = compact;
            UpdateTabGlyphs();
        }

        public void RefreshTabLabels()
        {
            for (var index = 0; index < Math.Min(TabPages.Count, _tabButtons.Length); index++)
                _tabButtons[index].Text = TabPages[index].Text;
            UpdateTabGlyphs();
        }

        private void SelectPage(int index, bool raiseEvent = true)
        {
            if (index < 0 || index >= TabPages.Count || _selectedIndex == index)
                return;

            _selectedIndex = index;
            for (var pageIndex = 0; pageIndex < TabPages.Count; pageIndex++)
            {
                TabPages[pageIndex].Visible = pageIndex == index;
                _tabButtons[pageIndex].Selected = pageIndex == index;
                _tabButtons[pageIndex].Outline = pageIndex != index;
                _tabButtons[pageIndex].Invalidate();
            }

            UpdateTabGlyphs();
            if (raiseEvent)
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }

        private int ScaleValue(int value) => Math.Max(1, (int)Math.Round(value * (Font.Size / 10F)));

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            UpdateTabGlyphs();
        }
    }

    private sealed class ThemedTabPage : Panel
    {
        public ThemedTabPage(string text)
        {
            Text = text;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using var background = new SolidBrush(MainForm.CanvasColor);
            e.Graphics.FillRectangle(background, ClientRectangle);
        }
    }

    internal sealed class RoundedFieldPanel : Panel
    {
        public RoundedFieldPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            ControlAdded += (_, _) => Invalidate();
            ControlRemoved += (_, _) => Invalidate();
            Enter += (_, _) => Invalidate();
            Leave += (_, _) => Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.Clear(Parent?.BackColor ?? CanvasColor);
            var bounds = Rectangle.Inflate(ClientRectangle, -1, -1);
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;
            using var path = RoundedCardPanel.CreateRoundedPath(bounds, Scale(7));
            using var fill = new SolidBrush(BackColor);
            e.Graphics.FillPath(fill, path);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var bounds = Rectangle.Inflate(ClientRectangle, -1, -1);
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;
            using var path = RoundedCardPanel.CreateRoundedPath(bounds, Scale(7));
            var focused = ContainsFocus;
            using var border = new Pen(focused ? AccentColor : BorderColor, focused ? Scale(2) : Scale(1));
            e.Graphics.DrawPath(border, path);
        }

        private int Scale(int value) => Math.Max(1, (int)Math.Round(value * (Font.Size / 10F)));
    }

    private sealed class RoundedCardPanel : Panel
    {
        public RoundedCardPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.Clear(Parent?.BackColor ?? CanvasColor);
            var bounds = Rectangle.Inflate(ClientRectangle, -1, -1);
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;
            using var path = CreateRoundedPath(bounds, Scale(8));
            using var fill = new LinearGradientBrush(bounds, CanvasColor, CanvasEndColor, LinearGradientMode.ForwardDiagonal);
            e.Graphics.FillPath(fill, path);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var bounds = Rectangle.Inflate(ClientRectangle, -1, -1);
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;
            using var path = CreateRoundedPath(bounds, Scale(8));
            using var border = new Pen(BorderColor, Scale(1));
            e.Graphics.DrawPath(border, path);
        }

        internal static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
        {
            var diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            var path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private int Scale(int value) => Math.Max(1, (int)Math.Round(value * (Font.Size / 10F)));
    }

    internal class ThemedComboBox : ComboBox
    {
        private const int WmPaint = 0x000F;

        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool CenterText { get; set; }

        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if (message.Msg == WmPaint && IsHandleCreated)
                PaintFace();
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }

        private void PaintFace()
        {
            var bounds = ClientRectangle;
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;

            using var graphics = Graphics.FromHwnd(Handle);
            using var background = new SolidBrush(MainForm.InputColor);
            using var border = new Pen(Focused ? MainForm.AccentColor : MainForm.BorderColor, Focused ? 2F : 1F);
            using var arrow = new Pen(Enabled ? MainForm.SecondaryTextColor : MainForm.BorderColor, 1.6F);
            graphics.FillRectangle(background, bounds);

            var scale = Math.Max(1, (int)Math.Round(Font.Size / 10F * 24));
            var arrowLeft = Math.Max(bounds.Left + scale, bounds.Right - scale);
            var centerY = bounds.Top + bounds.Height / 2;
            graphics.DrawLine(border, bounds.Left, bounds.Top, bounds.Right - 1, bounds.Top);
            graphics.DrawLine(border, bounds.Left, bounds.Bottom - 1, bounds.Right - 1, bounds.Bottom - 1);
            graphics.DrawLine(border, bounds.Left, bounds.Top, bounds.Left, bounds.Bottom - 1);
            graphics.DrawLine(border, bounds.Right - 1, bounds.Top, bounds.Right - 1, bounds.Bottom - 1);
            graphics.DrawLine(arrow, arrowLeft, bounds.Top + 3, arrowLeft, bounds.Bottom - 4);
            graphics.DrawLines(arrow,
            [
                new Point(arrowLeft + scale / 3 - 3, centerY - 2),
                new Point(arrowLeft + scale / 3, centerY + 2),
                new Point(arrowLeft + scale / 3 + 3, centerY - 2),
            ]);

            var textBounds = Rectangle.FromLTRB(bounds.Left + 6, bounds.Top + 1, arrowLeft - 4, bounds.Bottom - 1);
            TextRenderer.DrawText(graphics, UiLanguage.T(Text), Font, textBounds,
                Enabled ? MainForm.PrimaryTextColor : MainForm.SecondaryTextColor,
                (CenterText ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (Focused)
                ControlPaint.DrawFocusRectangle(graphics, Rectangle.Inflate(bounds, -4, -4), MainForm.PrimaryTextColor, MainForm.SurfaceColor);
        }
    }

    private sealed class ThemedCheckedListBox : CheckedListBox
    {
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Action<DrawItemEventArgs>? DrawItemContent { get; set; }

        protected override void OnDrawItem(DrawItemEventArgs e) => DrawItemContent?.Invoke(e);
    }

    private sealed class ThemedResultsGrid : DataGridView
    {
        private bool _darkScrollBars;
        private bool _scrollBarThemeInitialized;
        private IntPtr _verticalScrollBarHandle;
        private IntPtr _horizontalScrollBarHandle;

        public void ApplyScrollBarTheme(bool isDark)
        {
            if (!_scrollBarThemeInitialized || _darkScrollBars != isDark)
            {
                _darkScrollBars = isDark;
                _scrollBarThemeInitialized = true;
                _verticalScrollBarHandle = IntPtr.Zero;
                _horizontalScrollBarHandle = IntPtr.Zero;
            }

            ApplyScrollBarThemes();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _verticalScrollBarHandle = IntPtr.Zero;
            _horizontalScrollBarHandle = IntPtr.Zero;
            ApplyScrollBarThemes();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            ApplyScrollBarThemes();
        }

        protected override void OnRowsAdded(DataGridViewRowsAddedEventArgs e)
        {
            base.OnRowsAdded(e);
            ApplyScrollBarThemes();
        }

        private void ApplyScrollBarThemes()
        {
            if (!_scrollBarThemeInitialized)
                return;

            var theme = _darkScrollBars ? "DarkMode_Explorer" : "Explorer";
            ApplyScrollBarTheme(VerticalScrollBar, ref _verticalScrollBarHandle, theme);
            ApplyScrollBarTheme(HorizontalScrollBar, ref _horizontalScrollBarHandle, theme);
        }

        private static void ApplyScrollBarTheme(ScrollBar scrollBar, ref IntPtr appliedHandle, string theme)
        {
            if (!scrollBar.IsHandleCreated || scrollBar.Handle == appliedHandle)
                return;

            SetWindowTheme(scrollBar.Handle, theme, null);
            appliedHandle = scrollBar.Handle;
        }
    }

    private sealed class ThemedDataGridViewCheckBoxCell : DataGridViewCheckBoxCell
    {
        protected override void Paint(Graphics graphics, Rectangle clipBounds, Rectangle cellBounds, int rowIndex,
            DataGridViewElementStates cellState, object? value, object? formattedValue, string? errorText,
            DataGridViewCellStyle cellStyle, DataGridViewAdvancedBorderStyle advancedBorderStyle, DataGridViewPaintParts paintParts)
        {
            base.Paint(graphics, clipBounds, cellBounds, rowIndex, cellState, value, formattedValue, errorText,
                cellStyle, advancedBorderStyle, paintParts & ~DataGridViewPaintParts.ContentForeground);
            if ((paintParts & DataGridViewPaintParts.ContentForeground) == 0)
                return;

            var isChecked = formattedValue is true || formattedValue is CheckState.Checked || value is true || value is CheckState.Checked;
            var font = cellStyle.Font ?? SystemFonts.DefaultFont;
            var size = Math.Min(Math.Max(14, font.Height - 4), Math.Min(cellBounds.Width - 8, cellBounds.Height - 6));
            if (size <= 0)
                return;

            var checkBox = new Rectangle(cellBounds.Left + (cellBounds.Width - size) / 2,
                cellBounds.Top + (cellBounds.Height - size) / 2, size, size);
            using var fill = new SolidBrush(isChecked ? MainForm.AccentColor : cellStyle.BackColor);
            using var outline = new Pen(isChecked ? MainForm.AccentColor : MainForm.BorderColor);
            graphics.FillRectangle(fill, checkBox);
            graphics.DrawRectangle(outline, checkBox);
            if (isChecked)
            {
                using var check = new Pen(Color.FromArgb(9, 35, 43), Math.Max(1.5F, font.Size / 6F));
                graphics.DrawLines(check,
                [
                    new Point(checkBox.Left + size / 5, checkBox.Top + size / 2),
                    new Point(checkBox.Left + size * 2 / 5, checkBox.Top + size * 3 / 4),
                    new Point(checkBox.Right - size / 5, checkBox.Top + size / 4),
                ]);
            }
        }
    }

    private void DrawResultsEmptyState(object? sender, PaintEventArgs e)
    {
        if (_results.Rows.Count > 0)
            return;

        var top = _results.ColumnHeadersVisible ? _results.ColumnHeadersHeight : 0;
        var body = Rectangle.FromLTRB(0, top, _results.ClientSize.Width, _results.ClientSize.Height);
        if (body.Height <= 0)
            return;

        using var background = new LinearGradientBrush(body, CanvasColor, CanvasEndColor, LinearGradientMode.ForwardDiagonal);
        e.Graphics.FillRectangle(background, body);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var centerX = body.Left + body.Width / 2;
        var centerY = body.Top + body.Height / 2 - Scale(12);
        using (var waveform = new Pen(Color.FromArgb(130, SecondaryTextColor), Scale(3)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            int[] heights = [Scale(14), Scale(26), Scale(40), Scale(55), Scale(40), Scale(26), Scale(14)];
            for (var index = 0; index < heights.Length; index++)
            {
                var offset = Scale(132) + index * Scale(18);
                var halfHeight = heights[index] / 2;
                e.Graphics.DrawLine(waveform, centerX - offset, centerY - halfHeight, centerX - offset, centerY + halfHeight);
                e.Graphics.DrawLine(waveform, centerX + offset, centerY - halfHeight, centerX + offset, centerY + halfHeight);
            }
        }

        var notePen = new Pen(SecondaryTextColor, Scale(4)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using (notePen)
        using (var noteFill = new SolidBrush(SecondaryTextColor))
        {
            var noteX = centerX - Scale(20);
            var noteY = centerY - Scale(28);
            e.Graphics.DrawLine(notePen, noteX + Scale(35), noteY, noteX + Scale(35), noteY + Scale(50));
            e.Graphics.DrawLine(notePen, noteX + Scale(35), noteY, noteX + Scale(68), noteY - Scale(9));
            e.Graphics.DrawLine(notePen, noteX + Scale(68), noteY - Scale(9), noteX + Scale(68), noteY + Scale(40));
            e.Graphics.DrawLine(notePen, noteX + Scale(35), noteY + Scale(15), noteX + Scale(68), noteY + Scale(6));
            e.Graphics.FillEllipse(noteFill, noteX + Scale(19), noteY + Scale(43), Scale(23), Scale(15));
            e.Graphics.FillEllipse(noteFill, noteX + Scale(52), noteY + Scale(34), Scale(23), Scale(15));
        }

        var messageBounds = new Rectangle(body.Left + Scale(24), centerY + Scale(63), body.Width - Scale(48), Math.Max(Scale(38), Font.Height * 2));
        using var messageFont = new Font(Font.FontFamily, Font.Size * 1.12F, FontStyle.Regular);
        TextRenderer.DrawText(e.Graphics, UiLanguage.T(_resultsEmptyMessage), messageFont, messageBounds, SecondaryTextColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private int Scale(int value) => Math.Max(1, (int)Math.Round(value * (Font.Size / 10F)));

    private int DisplayScale(int value) => Math.Max(1, (int)Math.Round(Scale(value) * DeviceDpi / 96F));

    private int ButtonWidth(IconButton button) => TextRenderer.MeasureText(button.Text, button.Font).Width + DisplayScale(56);

    private float ScaleFloat(float value) => value * (Font.Size / 10F);

    private Padding Scale(Padding padding) => new(
        Scale(padding.Left), Scale(padding.Top), Scale(padding.Right), Scale(padding.Bottom));

    private static Image CreateDefaultArtwork()
    {
        var image = new Bitmap(96, 96);
        using var graphics = Graphics.FromImage(image);
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var background = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 96, 96), AccentColor, ControlPaint.Dark(AccentColor), 45F);
        graphics.FillRectangle(background, 0, 0, 96, 96);
        using var discBrush = new SolidBrush(PrimaryTextColor);
        graphics.FillEllipse(discBrush, 17, 17, 62, 62);
        using var groovePen = new Pen(Color.FromArgb(110, SelectionColor.R, SelectionColor.G, SelectionColor.B), 1.2F);
        graphics.DrawEllipse(groovePen, 24, 24, 48, 48);
        graphics.DrawEllipse(groovePen, 29, 29, 38, 38);
        using var labelBrush = new SolidBrush(SelectionColor);
        graphics.FillEllipse(labelBrush, 38, 38, 20, 20);
        using var centerBrush = new SolidBrush(PrimaryTextColor);
        graphics.FillEllipse(centerBrush, 46, 46, 4, 4);
        return image;
    }

    private void AddColumn(string name, string title, int width) =>
        _results.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = name,
            HeaderText = title,
            MinimumWidth = Math.Min(width, 72),
            FillWeight = width,
            ReadOnly = true,
        });

    private void UpdateQueryPlaceholder()
    {
        _query.PlaceholderText = UiLanguage.T(_mode.SelectedIndex == 0 ? "輸入歌曲名稱或關鍵字" : "貼上歌單網址");
        _searchLimit.Enabled = _mode.SelectedIndex == 0;
    }

    private async Task LoadSourcesAsync()
    {
        try
        {
            var response = await _engine.SendAsync(new { action = "sources" });
            EnsureSuccess(response);
            var defaults = new HashSet<string>(["MiguMusicClient", "NeteaseMusicClient", "QQMusicClient", "KuwoMusicClient", "QianqianMusicClient"]);
            var settings = _settings;
            if (!string.IsNullOrWhiteSpace(settings.OutputFolder))
                _outputFolder.Text = settings.OutputFolder;
            if (settings.SearchLimit is int searchLimit && _searchLimit.Items.Contains(searchLimit.ToString()))
                _searchLimit.SelectedItem = searchLimit.ToString();
            var activeCount = 0;
            foreach (var source in response.GetProperty("sources").EnumerateArray())
            {
                var name = Value(source, "name");
                var disabledReason = Value(source, "disabledReason");
                var isChecked = settings.Sources?.Contains(name) ?? defaults.Contains(name);
                var index = _sources.Items.Add(new SourceOption(name, string.IsNullOrWhiteSpace(disabledReason) ? null : disabledReason), isChecked);
                if (string.IsNullOrWhiteSpace(disabledReason))
                    activeCount++;
                else
                    _sources.SetItemChecked(index, false);
            }
            _settingsLoaded = true;
            _sources.ItemCheck += (_, _) => QueueSettingsSave();
            _outputFolder.TextChanged += (_, _) => QueueSettingsSave();
            _searchLimit.SelectedIndexChanged += (_, _) => QueueSettingsSave();
            _status.Text = $"已載入 {_sources.Items.Count} 個平台（可用 {activeCount} 個）。勾選來源後搜尋。";
        }
        catch (Exception ex)
        {
            _status.Text = "引擎尚未就緒";
            AppendLog("無法啟動引擎：" + ex.Message);
        }
    }

    private async Task SearchAsync()
    {
        if (string.IsNullOrWhiteSpace(_query.Text))
        {
            _status.Text = _mode.SelectedIndex == 0 ? "請輸入歌曲名稱或關鍵字。" : "請輸入歌單網址。";
            _query.Focus();
            return;
        }

        if (_sources.CheckedItems.Count == 0)
        {
            UiLanguage.ShowMessage(this, "請先選擇至少一個音樂來源。", "MusicDL", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var isSongSearch = _mode.SelectedIndex == 0;
        var searchSucceeded = false;
        try
        {
            _searchInProgress = isSongSearch;
            _searchProgressReceived = false;
            if (_searchInProgress)
                _searchElapsed.Restart();
            SetSearchBusy(true, "搜尋中…");
            _resultTabs.SelectedIndex = 0;
            _results.Rows.Clear();
            _resultsEmptyMessage = "正在搜尋已選取的音樂來源…";
            _results.Invalidate();
            var sources = _sources.CheckedItems.Cast<SourceOption>().Select(source => source.Name).ToArray();
            if (isSongSearch)
                _searchProgressView.Begin(sources.Select(source => (source, DisplaySourceName(source))));
            else
                _searchProgressView.Visible = false;
            Directory.CreateDirectory(_outputFolder.Text);
            object request = _mode.SelectedIndex == 0
                ? new { action = "search", keyword = _query.Text, sources, outputDir = _outputFolder.Text, searchLimit = int.Parse(_searchLimit.SelectedItem?.ToString() ?? "5") }
                : new { action = "playlist", playlistUrl = _query.Text, sources, outputDir = _outputFolder.Text };
            var response = await _engine.SendAsync(request);
            EnsureSuccess(response);
            searchSucceeded = true;
            var timeoutCount = response.GetProperty("timedOutCount").GetInt32();
            _resultsEmptyMessage = _results.Rows.Count == 0
                ? "沒有找到符合的歌曲，調整關鍵字或音樂來源再試一次。"
                : string.Empty;
            _status.Text = timeoutCount == 0
                ? $"找到 {_results.Rows.Count} 筆結果。勾選要下載的項目。"
                : $"找到 {_results.Rows.Count} 筆結果；{timeoutCount} 個來源逾時，已保留其他結果。";
        }
        catch (Exception ex)
        {
            _resultsEmptyMessage = "搜尋失敗，請查看訊息紀錄後重試。";
            _status.Text = "搜尋失敗";
            AppendLog(ex.Message);
            UiLanguage.ShowMessage(this, ex.Message, "搜尋失敗", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (isSongSearch)
                _searchProgressView.Finish(searchSucceeded, _searchElapsed.Elapsed.TotalSeconds);
            _searchInProgress = false;
            _searchElapsed.Stop();
            SetSearchBusy(false);
            _results.Invalidate();
        }
    }

    private void AddResult(JsonElement item)
    {
        var song = new SongResult(
            Value(item, "id"), Value(item, "title"), Value(item, "artists"), Value(item, "album"),
            Value(item, "format"), Value(item, "duration"), DisplaySourceName(Value(item, "source")), Value(item, "coverUrl"));
        var index = _results.Rows.Add(false,
            song.Title, song.Artists, song.Album, song.Format, song.Duration, song.Source, Value(item, "size"));
        _results.Rows[index].Tag = song;
        if (_results.Rows[index].Selected)
            UpdateSelectionPreview();
    }

    private void SetResultSelection(bool selected)
    {
        foreach (DataGridViewRow row in _results.Rows)
            row.Cells["Selected"].Value = selected;
    }

    private void HandleSearchProgress(JsonElement progress)
    {
        if (IsDisposed || !IsHandleCreated)
            return;
        if (InvokeRequired)
        {
            var snapshot = progress.Clone();
            BeginInvoke(() => HandleSearchProgress(snapshot));
            return;
        }

        var eventType = progress.GetProperty("event").GetString();
        if (eventType == "download-status")
        {
            UpdateDownloadProgress(progress);
            return;
        }

        if (eventType == "search-progress")
        {
            UpdateSearchProgress(progress);
            return;
        }

        if (eventType == "search-source-status")
        {
            if (_searchInProgress)
            {
                _searchProgressView.UpdateSource(Value(progress, "source"), Value(progress, "status"));
                _searchProgressView.Tick(_searchElapsed.Elapsed.TotalSeconds);
                _status.Text = _searchProgressView.SummaryText;
            }
            return;
        }

        if (eventType == "search-results" && _searchInProgress)
        {
            var count = progress.GetProperty("count").GetInt32();
            double? duration = progress.TryGetProperty("durationSeconds", out var seconds) ? seconds.GetDouble() : null;
            _searchProgressView.UpdateSource(Value(progress, "source"), Value(progress, "status"), count, duration);
            _searchProgressView.Tick(_searchElapsed.Elapsed.TotalSeconds);
            _status.Text = _searchProgressView.SummaryText;
        }
        foreach (var item in progress.GetProperty("items").EnumerateArray())
            AddResult(item);
    }

    private void UpdateSearchProgress(JsonElement progress)
    {
        if (!_searchInProgress) return;
        var phase = progress.TryGetProperty("phase", out var phaseValue) ? phaseValue.GetString() : "searching";
        if (phase == "initializing")
        {
            _status.Text = $"正在準備搜尋來源… 已用 {FormatSearchElapsed(_searchElapsed.Elapsed.TotalSeconds)}";
            return;
        }
        _searchProgressReceived = true;
        _searchProgressView.Tick(_searchElapsed.Elapsed.TotalSeconds);
        _status.Text = _searchProgressView.SummaryText;
    }

    private void UpdateSearchProgressClock()
    {
        if (!_searchInProgress || IsDisposed) return;
        _searchProgressView.Tick(_searchElapsed.Elapsed.TotalSeconds);
        _status.Text = _searchProgressReceived
            ? _searchProgressView.SummaryText
            : $"正在準備搜尋來源… 已用 {FormatSearchElapsed(_searchElapsed.Elapsed.TotalSeconds)}";
    }

    private static string FormatSearchElapsed(double seconds)
    {
        var elapsed = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return elapsed.TotalHours >= 1 ? elapsed.ToString(@"hh\:mm\:ss") : elapsed.ToString(@"mm\:ss");
    }

    private async Task DownloadAsync()
    {
        var selectedSongs = _results.Rows.Cast<DataGridViewRow>()
            .Where(row => row.Cells["Selected"].Value is true)
            .Select(row => row.Tag as SongResult)
            .Where(song => song is not null)
            .Select(song => song!)
            .ToArray();
        if (selectedSongs.Length == 0)
        {
            UiLanguage.ShowMessage(this, "請勾選要下載的歌曲。", "MusicDL", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        foreach (var song in selectedSongs)
        {
            var existing = _downloadQueue.Rows.Cast<DataGridViewRow>()
                .FirstOrDefault(row => row.Tag is SongResult item && item.Id == song.Id);
            if (existing is not null)
                _downloadQueue.Rows.Remove(existing);
            var index = _downloadQueue.Rows.Add(song.Title, song.Artists, song.Source, "等待下載", "0 B", "");
            _downloadQueue.Rows[index].Tag = song;
            _downloadQueue.Rows[index].Cells["Pause"].Value = "暫停";
            _downloadQueue.Rows[index].Cells["Cancel"].Value = "取消";
        }
        UpdateQueueToolbarState();
        _resultTabs.SelectedIndex = 1;
        SetDownloadBusy(true, $"下載中（{selectedSongs.Length} 首）…");
        try
        {
            var response = await _engine.SendAsync(new { action = "download", ids = selectedSongs.Select(song => song.Id).ToArray(), outputDir = _outputFolder.Text });
            EnsureSuccess(response);
            var count = response.GetProperty("downloadedCount").GetInt32();
            var musicFolder = Path.Combine(_outputFolder.Text, "音樂");
            _status.Text = $"下載完成：{count} 首。儲存於 {musicFolder}";
            AppendLog($"下載完成：{count} 首，位置：{musicFolder}");
        }
        catch (Exception ex)
        {
            _status.Text = "下載失敗";
            var failedIds = selectedSongs.Select(song => song.Id).ToHashSet(StringComparer.Ordinal);
            foreach (DataGridViewRow row in _downloadQueue.Rows)
            {
                if (row.Tag is not SongResult song || !failedIds.Contains(song.Id))
                    continue;
                row.Cells["Status"].Value = "下載失敗";
                row.Cells["Reason"].Value = ex.Message;
                row.Cells["Cancel"].Value = "移除";
            }
            AppendLog(ex.Message);
            UiLanguage.ShowMessage(this, ex.Message, "下載失敗", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            SetDownloadBusy(false);
            UpdateQueueToolbarState();
            RefreshCompletedDownloads();
        }
    }

    private void UpdateDownloadProgress(JsonElement progress)
    {
        var songId = Value(progress, "songId");
        var row = _downloadQueue.Rows.Cast<DataGridViewRow>()
            .FirstOrDefault(item => item.Tag is SongResult song && song.Id == songId);
        if (row is null)
            return;

        var state = Value(progress, "status");
        var downloadedBytes = progress.TryGetProperty("downloadedBytes", out var bytes) ? bytes.GetInt64() : 0;
        var totalBytes = progress.TryGetProperty("totalBytes", out var total) ? total.GetInt64() : 0;
        if (state == "complete")
        {
            _downloadQueue.Rows.Remove(row);
            UpdateQueueToolbarState();
            if (_resultTabs.SelectedIndex == 2)
                RefreshCompletedDownloads();
            return;
        }

        row.Cells["Status"].Value = state switch
        {
            "downloading" => "下載中",
            "paused" => "已暫停",
            "cancelled" => "已取消",
            "failed" => "下載失敗",
            _ => "等待下載"
        };
        row.Cells["Pause"].Value = state == "paused" ? "繼續" : "暫停";
        row.Cells["Cancel"].Value = state is "failed" or "cancelled" ? "移除" : "取消";
        row.Cells["Size"].Value = totalBytes > 0 ? $"{FormatBytes(downloadedBytes)} / {FormatBytes(totalBytes)}" : FormatBytes(downloadedBytes);
        row.Cells["Reason"].Value = state == "cancelled" ? "已刪除未完成檔案" : Value(progress, "reason");
        UpdateQueueToolbarState();
    }

    private void UpdateQueueToolbarState() =>
        _clearFailedDownloadsButton.Enabled = _downloadQueue.Rows.Cast<DataGridViewRow>()
            .Any(row => Convert.ToString(row.Cells["Status"].Value) == "下載失敗");

    private async Task SendDownloadControlAsync(string command, string[]? songIds = null)
    {
        try
        {
            var response = await _engine.SendAsync(new { action = "download-control", command, songIds = songIds ?? [] });
            EnsureSuccess(response);
        }
        catch (Exception ex)
        {
            _status.Text = ex.Message;
        }
    }

    internal static string FormatBytes(long bytes) => bytes < 1024 * 1024
        ? bytes < 1024 ? $"{bytes} B" : $"{bytes / 1024.0:F0} KB"
        : $"{bytes / 1024.0 / 1024:F2} MB";

    private void RefreshCompletedDownloads()
    {
        _completedDownloads.Rows.Clear();
        try
        {
            var musicFolder = Path.Combine(_outputFolder.Text.Trim(), "音樂");
            if (Directory.Exists(musicFolder))
            {
                foreach (var file in new DirectoryInfo(musicFolder).EnumerateFiles()
                             .Where(file => AudioExtensions.Contains(file.Extension))
                             .OrderBy(file => file.Name, StringComparer.CurrentCultureIgnoreCase))
                {
                    var modified = file.LastWriteTimeUtc;
                    var rowIndex = _completedDownloads.Rows.Add(file.Name, file.Extension.TrimStart('.').ToUpperInvariant(),
                        FormatBytes(file.Length), "待分析", "尚未調整");
                    var row = _completedDownloads.Rows[rowIndex];
                    row.Tag = new CompletedAudioEntry(file.FullName, file.Length, modified);
                    row.Cells["Size"].ToolTipText = "目前檔案大小";
                    if (_completedAudioStatuses.TryGetValue(file.FullName, out var status)
                        && status.Length == file.Length && status.Modified == modified)
                    {
                        row.Cells["Size"].Value = status.SizeText ?? FormatBytes(file.Length);
                        row.Cells["Size"].ToolTipText = status.SizeText is null
                            ? "目前檔案大小"
                            : "調整前 → 調整後";
                        row.Cells["Volume"].Value = status.Integrated is double integrated
                            ? $"{integrated:F1} LUFS" : status.AnalysisError is null ? "待分析" : "分析失敗";
                        row.Cells["Status"].Value = status.Text;
                        row.Cells["Volume"].ToolTipText = status.AnalysisError ?? "以音訊解碼實測的整合響度";
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _status.Text = $"無法讀取下載資料夾：{ex.Message}";
        }
        UpdateTabCounts();
        UpdateCompletedVolumeButtons();
        StartCompletedAudioAnalysis();
    }

    private void UpdateCompletedVolumeButtons()
    {
        var ready = _completedVolumeCancellation is null;
        var selected = _completedDownloads.SelectedRows.Cast<DataGridViewRow>().ToArray();
        _adjustCompletedVolumeButton.Enabled = ready && selected.Any(row => row.Tag is CompletedAudioEntry)
            && selected.All(row => !Equals(row.Cells["Volume"].Value, "分析中…"));
        _cancelCompletedVolumeButton.Enabled = !ready;
        _completedSampleRate.Enabled = ready;
    }

    private void StartCompletedAudioAnalysis()
    {
        if (_shuttingDown || _completedAudioAnalysisCancellation is not null)
            return;

        var entries = _completedDownloads.Rows.Cast<DataGridViewRow>()
            .Where(row => row.Tag is CompletedAudioEntry && Equals(row.Cells["Volume"].Value, "待分析"))
            .Select(row => (CompletedAudioEntry)row.Tag!).ToArray();
        if (entries.Length == 0)
            return;

        var cancellation = new CancellationTokenSource();
        _completedAudioAnalysisCancellation = cancellation;
        foreach (DataGridViewRow row in _completedDownloads.Rows)
        {
            if (row.Tag is CompletedAudioEntry && Equals(row.Cells["Volume"].Value, "待分析"))
                row.Cells["Volume"].Value = "分析中…";
        }
        UpdateCompletedVolumeButtons();
        _status.Text = $"正在分析已完成音訊音量（{entries.Length} 首）…";
        _ = AnalyzeCompletedAudioAsync(entries, cancellation);
    }

    private async Task AnalyzeCompletedAudioAsync(CompletedAudioEntry[] entries, CancellationTokenSource cancellation)
    {
        var analyzed = 0;
        var failed = 0;
        try
        {
            var options = new ParallelOptions
            {
                CancellationToken = cancellation.Token,
                MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount, 2, 4)
            };
            await Parallel.ForEachAsync(entries, options, async (entry, token) =>
            {
                double? integrated = null;
                string? error = null;
                try
                {
                    var current = new FileInfo(entry.Path);
                    if (!current.Exists || current.Length != entry.Length || current.LastWriteTimeUtc != entry.Modified)
                        throw new IOException("檔案已變更，請重新整理完成清單後再分析。");
                    var measurement = await LoudnessService.MeasureAsync(entry.Path, null, false, token);
                    current.Refresh();
                    if (!current.Exists || current.Length != entry.Length || current.LastWriteTimeUtc != entry.Modified)
                        throw new IOException("分析期間檔案已變更，請重新整理完成清單。");
                    integrated = measurement.Integrated;
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { error = ex.Message; }

                await InvokeOnUiAsync(() => ApplyCompletedAudioMeasurement(entry, integrated, error));
                if (error is null) Interlocked.Increment(ref analyzed);
                else Interlocked.Increment(ref failed);
            });
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (!_shuttingDown)
            {
                await InvokeOnUiAsync(() =>
                {
                    if (!ReferenceEquals(_completedAudioAnalysisCancellation, cancellation))
                        return;
                    _completedAudioAnalysisCancellation = null;
                    cancellation.Dispose();
                    _status.Text = $"已分析已完成音訊 {analyzed + failed} / {entries.Length} 首，成功 {analyzed} 首、失敗 {failed} 首。";
                    UpdateCompletedVolumeButtons();
                    StartCompletedAudioAnalysis();
                });
            }
        }
    }

    private Task InvokeOnUiAsync(Action action)
    {
        if (IsDisposed || !IsHandleCreated)
            return Task.CompletedTask;
        if (!InvokeRequired)
        {
            action();
            return Task.CompletedTask;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            BeginInvoke((Action)(() =>
            {
                try { action(); completion.SetResult(); }
                catch (Exception ex) { completion.SetException(ex); }
            }));
        }
        catch (InvalidOperationException) { completion.SetResult(); }
        return completion.Task;
    }

    private void ApplyCompletedAudioMeasurement(CompletedAudioEntry entry, double? integrated, string? error)
    {
        var row = _completedDownloads.Rows.Cast<DataGridViewRow>().FirstOrDefault(item =>
            item.Tag is CompletedAudioEntry current && string.Equals(current.Path, entry.Path, StringComparison.OrdinalIgnoreCase));
        if (row?.Tag is not CompletedAudioEntry currentEntry
            || currentEntry.Length != entry.Length || currentEntry.Modified != entry.Modified)
            return;

        var statusText = Convert.ToString(row.Cells["Status"].Value) ?? "尚未調整";
        row.Cells["Volume"].Value = integrated is double value ? $"{value:F1} LUFS" : "分析失敗";
        row.Cells["Volume"].ToolTipText = error ?? "以音訊解碼實測的整合響度";
        _completedAudioStatuses[entry.Path] = new CompletedAudioStatus(entry.Length, entry.Modified,
            statusText, integrated, error);
        UpdateCompletedVolumeButtons();
    }

    private async Task AdjustCompletedAudioVolumeAsync()
    {
        if (_completedVolumeCancellation is not null) return;
        var rows = _completedDownloads.SelectedRows.Cast<DataGridViewRow>()
            .Where(row => row.Tag is CompletedAudioEntry).ToArray();
        if (rows.Length == 0) return;

        var target = (double)_targetLufs.Value;
        var sampleRateText = _completedSampleRate.SampleRate is int rate
            ? $"輸出取樣率 {rate / 1000.0:0.#} kHz" : "保留原取樣率";
        if (UiLanguage.ShowMessage(this,
            $"將重新編碼所選的 {rows.Length} 個已下載音訊，以整體增益調整至目標 {target:F1} LUFS，{sampleRateText}，完成後替換原檔。是否繼續？",
            "調整已下載音訊音量", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;

        using var cancellation = new CancellationTokenSource();
        _completedVolumeCancellation = cancellation;
        UpdateCompletedVolumeButtons();
        foreach (var row in rows) row.Cells["Status"].Value = "等待調整";
        int achieved = 0, offTarget = 0, failed = 0;
        try
        {
            for (var index = 0; index < rows.Length; index++)
            {
                cancellation.Token.ThrowIfCancellationRequested();
                var row = rows[index];
                var entry = (CompletedAudioEntry)row.Tag!;
                row.Cells["Status"].Value = "調整中…";
                _status.Text = $"調整已下載音訊 {index + 1} / {rows.Length}…";
                try
                {
                    var current = new FileInfo(entry.Path);
                    if (!current.Exists || current.Length != entry.Length || current.LastWriteTimeUtc != entry.Modified)
                        throw new IOException("檔案已變更，請重新整理完成清單後再調整。");
                    var adjustment = await LoudnessService.AdjustVolumeAsync(entry.Path, cancellation.Token,
                        target, _completedSampleRate.SampleRate);
                    var actual = adjustment.After;
                    current.Refresh();
                    var difference = actual.Integrated - target;
                    var withinTarget = Math.Abs(difference) <= 0.5;
                    var result = LoudnessPresentation.AdjustmentResult(adjustment, target);
                    row.Cells["Status"].Value = result;
                    row.Cells["Status"].ToolTipText = result;
                    row.Cells["Volume"].Value = $"{actual.Integrated:F1} LUFS";
                    row.Cells["Volume"].ToolTipText = "重編碼後以輸出音訊實測";
                    var sizeText = $"{FormatBytes(entry.Length)} → {FormatBytes(current.Length)}";
                    row.Cells["Size"].Value = sizeText;
                    row.Cells["Size"].ToolTipText = $"調整前 {FormatBytes(entry.Length)}，調整後 {FormatBytes(current.Length)}";
                    row.Tag = new CompletedAudioEntry(entry.Path, current.Length, current.LastWriteTimeUtc);
                    _completedAudioStatuses[entry.Path] = new CompletedAudioStatus(current.Length,
                        current.LastWriteTimeUtc, result, actual.Integrated, SizeText: sizeText);
                    if (withinTarget) achieved++;
                    else offTarget++;
                }
                catch (OperationCanceledException)
                {
                    row.Cells["Status"].Value = "已取消，原檔保留";
                    failed++;
                    throw;
                }
                catch (Exception ex)
                {
                    var result = "原檔保留：" + ex.Message;
                    row.Cells["Status"].Value = result;
                    var integrated = _completedAudioStatuses.TryGetValue(entry.Path, out var previous)
                        && previous.Length == entry.Length && previous.Modified == entry.Modified ? previous.Integrated : null;
                    _completedAudioStatuses[entry.Path] = new CompletedAudioStatus(entry.Length, entry.Modified,
                        result, integrated, previous?.AnalysisError, previous?.SizeText);
                    failed++;
                }
            }
            _status.Text = $"下載音訊調整完成，達標 {achieved} 個、未達標 {offTarget} 個，失敗 {failed} 個。";
        }
        catch (OperationCanceledException)
        {
            var pending = 0;
            foreach (var row in rows)
            {
                if (!Equals(row.Cells["Status"].Value, "等待調整")) continue;
                row.Cells["Status"].Value = "未處理（已取消）";
                pending++;
            }
            _status.Text = $"已取消下載音訊調整，達標 {achieved} 個、未達標 {offTarget} 個，失敗 {failed} 個。" +
                (pending > 0 ? $"另有 {pending} 個尚未處理。" : "");
        }
        finally
        {
            _completedVolumeCancellation = null;
            UpdateCompletedVolumeButtons();
        }
    }

    private void UpdateTabCounts()
    {
        if (_resultTabs.TabPages.Count < 3)
            return;

        _resultTabs.TabPages[0].Text = $"搜尋結果 ({_results.Rows.Count})";
        _resultTabs.TabPages[1].Text = $"下載列表 ({_downloadQueue.Rows.Count})";
        _resultTabs.TabPages[2].Text = $"已完成 ({_completedDownloads.Rows.Count})";
        _resultTabs.RefreshTabLabels();
    }

    private void OpenDownloadFolder()
    {
        try
        {
            var musicFolder = Path.Combine(_outputFolder.Text.Trim(), "音樂");
            Directory.CreateDirectory(musicFolder);
            Process.Start(new ProcessStartInfo(musicFolder) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            UiLanguage.ShowMessage(this, ex.Message, "無法開啟下載資料夾", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task PlaySelectedAsync()
    {
        var row = _results.SelectedRows.Cast<DataGridViewRow>().FirstOrDefault();
        if (row?.Tag is not SongResult song)
        {
            UiLanguage.ShowMessage(this, "請先選取一筆搜尋結果。", "MusicDL", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _playQueue.Clear();
        _playQueue.AddRange(_results.Rows.Cast<DataGridViewRow>().Select(result => result.Tag).OfType<SongResult>());
        _playingIndex = _playQueue.FindIndex(item => item.Id == song.Id);
        try
        {
            await PlaySongAsync(song, _playingIndex);
        }
        catch (Exception ex) { ShowPlaybackError(ex); }
    }

    private async Task PlayRowAsync(DataGridViewRow row)
    {
        if (row.Tag is not SongResult song)
            return;
        _playQueue.Clear();
        _playQueue.AddRange(_results.Rows.Cast<DataGridViewRow>().Select(result => result.Tag).OfType<SongResult>());
        _playingIndex = _playQueue.FindIndex(item => item.Id == song.Id);
        try { await PlaySongAsync(song, _playingIndex); }
        catch (Exception ex) { ShowPlaybackError(ex); }
    }

    private async Task PlaySongAsync(SongResult song, int queueIndex)
    {
        _playButton.Enabled = false;
        try
        {
            var response = await _engine.SendAsync(new { action = "play", ids = new[] { song.Id } });
            EnsureSuccess(response);
            var headers = response.GetProperty("headers").EnumerateObject()
                .ToDictionary(property => property.Name, property => property.Value.GetString() ?? "", StringComparer.OrdinalIgnoreCase);
            var source = response.GetProperty("url").GetString()!;
            ResetLoudnessAnalysis();
            await _player.PlayAsync(source, headers);
            _localPlayback = false;
            _loudnessEnabled.Text = "自動音量均衡";
            _player.SetVolume(_volume);
            _loudnessSource = source;
            _loudnessHeaders = headers;
            if (_loudnessEnabled.Checked)
                BeginLoudnessAnalysis();
            else
                UpdateLoudnessPlayback();
            _currentSong = song;
            _playingIndex = queueIndex;
            _trackDuration = ParseDuration(song.Duration);
            _seekBar.Value = 0;
            _seekBar.Enabled = _trackDuration > TimeSpan.Zero;
            _totalTime.Text = FormatTime(_trackDuration);
            _elapsedTime.Text = "00:00:00";
            SetPlayGlyph(PlayerGlyph.Pause);
            _playButton.Enabled = true;
            _mainPlayButton.Enabled = true;
            _stopPlaybackButton.Enabled = true;
            UpdateTrackButtons();
            DisplaySong(song);
            ShowPlayerWindow();
        }
        finally
        {
            _playButton.Enabled = _currentSong is not null || _results.SelectedRows.Count > 0;
            _mainPlayButton.Enabled = _playButton.Enabled;
        }
    }

    private async Task PlayLocalAsync(int index)
    {
        if (_localStarting || index < 0 || index >= _localQueue.Count) return;
        _localStarting = true;
        try
        {
            var track = _localQueue[index];
            var duration = await AudioPlayer.GetLocalDurationAsync(track.Path);
            ResetLoudnessAnalysis();
            await _player.PlayAsync(track.Path, new Dictionary<string, string>());
            _player.SetVolume(_volume);
            _localPlayback = true;
            _playingIndex = index;
            _currentSong = new SongResult(track.Path, Path.GetFileNameWithoutExtension(track.Path),
                "", "", Path.GetExtension(track.Path), "", "本機音訊", "");
            _loudnessEnabled.Text = "目標音量（取消為原始）";
            _loudnessSource = track.Path;
            _loudnessHeaders = new Dictionary<string, string>();
            _loudnessMeasurement = track.Measurement;
            if (_loudnessEnabled.Checked && _loudnessMeasurement is null) BeginLoudnessAnalysis();
            else UpdateLoudnessPlayback();
            _trackDuration = duration;
            _seekBar.Value = 0;
            _seekBar.Enabled = duration > TimeSpan.Zero;
            _totalTime.Text = FormatTime(duration);
            _elapsedTime.Text = "00:00:00";
            SetPlayGlyph(PlayerGlyph.Pause);
            _playButton.Enabled = _mainPlayButton.Enabled = _stopPlaybackButton.Enabled = true;
            UpdateTrackButtons();
            DisplaySong(_currentSong);
            ShowPlayerWindow();
        }
        finally { _localStarting = false; }
    }

    private async Task TogglePlaybackAsync()
    {
        try
        {
            if (_player.PlaybackState == NAudio.Wave.PlaybackState.Playing)
            {
                _player.TogglePause();
                SetPlayGlyph(PlayerGlyph.Play);
            }
            else if (_player.PlaybackState == NAudio.Wave.PlaybackState.Paused)
            {
                _player.TogglePause();
                SetPlayGlyph(PlayerGlyph.Pause);
            }
            else if (_localPlayback)
                await PlayLocalAsync(_playingIndex);
            else if (_results.SelectedRows.Cast<DataGridViewRow>().FirstOrDefault()?.Tag is SongResult)
                await PlaySelectedAsync();
            else if (_currentSong is not null)
                await PlaySongAsync(_currentSong, _playingIndex);
            else
                await PlaySelectedAsync();
        }
        catch (Exception ex) { ShowPlaybackError(ex); }
    }

    private async Task PlayRelativeAsync(int offset)
    {
        if (_localPlayback)
        {
            var localIndex = Math.Clamp(_playingIndex + offset, 0, _localQueue.Count - 1);
            if (localIndex != _playingIndex)
                try { await PlayLocalAsync(localIndex); } catch (Exception ex) { ShowPlaybackError(ex); }
            return;
        }
        if (_playQueue.Count == 0)
        {
            await PlaySelectedAsync();
            return;
        }
        var nextIndex = Math.Clamp(_playingIndex + offset, 0, _playQueue.Count - 1);
        if (nextIndex == _playingIndex)
            return;
        try { await PlaySongAsync(_playQueue[nextIndex], nextIndex); }
        catch (Exception ex) { ShowPlaybackError(ex); }
    }

    private async Task SeekToSliderAsync()
    {
        if (_trackDuration <= TimeSpan.Zero)
            return;
        var target = TimeSpan.FromTicks(_trackDuration.Ticks * _seekBar.Value / _seekBar.Maximum);
        var wasPaused = _player.PlaybackState == NAudio.Wave.PlaybackState.Paused;
        try
        {
            await _player.SeekAsync(target);
            SetPlayGlyph(wasPaused ? PlayerGlyph.Play : PlayerGlyph.Pause);
        }
        catch (Exception ex) { ShowPlaybackError(ex); }
    }

    private void UpdatePlaybackPosition()
    {
        if (_currentSong is null || _player.PlaybackState == NAudio.Wave.PlaybackState.Stopped)
            return;
        var position = _player.Position;
        if (_trackDuration > TimeSpan.Zero && position > _trackDuration)
            position = _trackDuration;
        _elapsedTime.Text = FormatTime(position);
        if (!_seeking && _trackDuration > TimeSpan.Zero)
            _seekBar.Value = Math.Clamp((int)(position.TotalMilliseconds / _trackDuration.TotalMilliseconds * _seekBar.Maximum), 0, _seekBar.Maximum);
    }

    private void UpdateTrackButtons()
    {
        _previousButton.Enabled = _playingIndex > 0;
        _nextButton.Enabled = _playingIndex >= 0 && _playingIndex < (_localPlayback ? _localQueue.Count : _playQueue.Count) - 1;
        _mainPreviousButton.Enabled = _previousButton.Enabled;
        _mainNextButton.Enabled = _nextButton.Enabled;
    }

    private void SetPlayGlyph(PlayerGlyph glyph)
    {
        _playButton.Glyph = glyph;
        _mainPlayButton.Glyph = glyph;
        _playButton.Invalidate();
        _mainPlayButton.Invalidate();
    }

    private void UpdateSelectionPreview()
    {
        if (_player.PlaybackState != NAudio.Wave.PlaybackState.Stopped
            || _results.SelectedRows.Cast<DataGridViewRow>().FirstOrDefault()?.Tag is not SongResult song)
            return;

        _localPlayback = false;
        _loudnessEnabled.Text = "自動音量均衡";
        _playQueue.Clear();
        _playQueue.AddRange(_results.Rows.Cast<DataGridViewRow>().Select(row => row.Tag).OfType<SongResult>());
        _playingIndex = _playQueue.FindIndex(item => item.Id == song.Id);
        _trackDuration = ParseDuration(song.Duration);
        _elapsedTime.Text = "00:00:00";
        _totalTime.Text = FormatTime(_trackDuration);
        _seekBar.Value = 0;
        _seekBar.Enabled = false;
        SetPlayGlyph(PlayerGlyph.Play);
        _playButton.Enabled = true;
        _mainPlayButton.Enabled = true;
        _stopPlaybackButton.Enabled = false;
        UpdateTrackButtons();
        DisplaySong(song);
    }

    private void DisplaySong(SongResult song)
    {
        _nowPlayingTitle.Text = song.Title;
        _nowPlayingArtist.Text = $"{song.Artists}　·　{song.Source}";
        if (_displayedSongId == song.Id)
            return;

        _displayedSongId = song.Id;
        var previous = _artwork.Image;
        _artwork.Image = CreateDefaultArtwork();
        previous?.Dispose();
        _ = LoadArtworkAsync(song.CoverUrl, song.Id);
    }

    private async Task LoadArtworkAsync(string coverUrl, string songId)
    {
        Image? image = null;
        try
        {
            if (Uri.TryCreate(coverUrl, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            {
                var bytes = await _artworkClient.GetByteArrayAsync(uri);
                using var stream = new MemoryStream(bytes);
                using var downloaded = Image.FromStream(stream);
                image = new Bitmap(downloaded);
            }
        }
        catch
        {
        }

        if (IsDisposed || _displayedSongId != songId)
        {
            image?.Dispose();
            return;
        }
        var previous = _artwork.Image;
        _artwork.Image = image ?? CreateDefaultArtwork();
        if (previous is not null && !ReferenceEquals(previous, _artwork.Image))
            previous.Dispose();
    }

    private void ShowPlaybackError(Exception error)
    {
        SetPlayGlyph(PlayerGlyph.Play);
        _status.Text = "無法播放此結果。";
        AppendLog("播放失敗：" + error.Message);
        UiLanguage.ShowMessage(this, error.Message, "播放失敗", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private static TimeSpan ParseDuration(string duration) =>
        TimeSpan.TryParse(duration, out var parsed) && parsed > TimeSpan.Zero ? parsed : TimeSpan.Zero;

    private static string FormatTime(TimeSpan time) =>
        $"{(int)time.TotalHours:00}:{time.Minutes:00}:{time.Seconds:00}";

    private async Task StopPlaybackAsync()
    {
        ResetLoudnessAnalysis();
        _loudnessSource = null;
        _loudnessHeaders = null;
        _loudnessStatus.Text = "尚未播放";
        await _player.StopAsync();
        SetPlayGlyph(PlayerGlyph.Play);
        _playButton.Enabled = _currentSong is not null || _results.SelectedRows.Count > 0;
        _mainPlayButton.Enabled = _playButton.Enabled;
        _stopPlaybackButton.Enabled = false;
        _seekBar.Enabled = false;
        _seekBar.Value = 0;
        _elapsedTime.Text = "00:00:00";
    }

    private void ResetLoudnessAnalysis()
    {
        _loudnessCancellation?.Cancel();
        _loudnessCancellation?.Dispose();
        _loudnessCancellation = null;
        _loudnessMeasurement = null;
        _player.SetGainDb(0);
    }

    private async void BeginLoudnessAnalysis()
    {
        if (string.IsNullOrWhiteSpace(_loudnessSource) || !_loudnessEnabled.Checked)
            return;
        _loudnessCancellation?.Cancel();
        _loudnessCancellation?.Dispose();
        var cancellation = new CancellationTokenSource();
        _loudnessCancellation = cancellation;
        var token = cancellation.Token;
        _loudnessStatus.Text = "分析響度中…";
        try
        {
            var measurement = await LoudnessService.MeasureAsync(_loudnessSource, _loudnessHeaders, true, token);
            if (token.IsCancellationRequested || _loudnessCancellation != cancellation)
                return;
            _loudnessMeasurement = measurement;
            UpdateLoudnessPlayback();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested && _loudnessCancellation == cancellation)
            {
                _loudnessStatus.Text = "無法分析響度，維持原音量";
                AppendLog("響度分析失敗：" + ex.Message);
            }
        }
    }

    private void UpdateLoudnessPlayback()
    {
        if (!_loudnessEnabled.Checked)
        {
            _player.SetGainDb(0);
            _loudnessStatus.Text = $"均衡已關閉 · 目標 {LoudnessPresentation.Level(_targetLufs.Value)}";
            return;
        }
        if (_loudnessMeasurement is not { } measurement)
        {
            _player.SetGainDb(0);
            _loudnessStatus.Text = $"目標 {LoudnessPresentation.Level(_targetLufs.Value)} · 尚無音量資料";
            return;
        }
        var target = (double)_targetLufs.Value;
        var gain = measurement.AppliedGain(target);
        _player.SetGainDb(gain);
        _loudnessStatus.Text = $"原音量 {LoudnessPresentation.Original(measurement.Integrated, target)} · {LoudnessPresentation.Adjustment(measurement.Integrated, target)}";
        if (target - measurement.Integrated - gain > 0.1)
            _loudnessStatus.Text += " · 已限制避免破音";
        UiLanguage.SetToolTip(_textToolTip, _loudnessStatus, LoudnessPresentation.Detail(measurement.Integrated, target) + $" · 實際增益 {gain:+0.0;-0.0;0.0} dB");
    }

    private static string Value(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) ? value.GetString() ?? "" : "";

    private static string Value(DataGridViewRow row, string name) =>
        row.Cells[name].Value?.ToString() ?? "";

    private static string DisplaySourceName(string name) =>
        SourceDisplayNames.TryGetValue(name, out var displayName)
            ? displayName
            : name.EndsWith("MusicClient", StringComparison.Ordinal) ? name[..^"MusicClient".Length] : name;

    private static void EnsureSuccess(JsonElement response)
    {
        if (!response.GetProperty("ok").GetBoolean())
            throw new InvalidOperationException(response.TryGetProperty("error", out var error) ? error.GetString() : "musicdl 操作失敗。");
    }

    private void BrowseForFolder()
    {
        using var dialog = new FolderBrowserDialog { SelectedPath = _outputFolder.Text, ShowNewFolderButton = true };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _outputFolder.Text = dialog.SelectedPath;
    }

    private void SetAllSources(bool value)
    {
        for (var i = 0; i < _sources.Items.Count; i++)
        {
            if (_sources.Items[i] is SourceOption { DisabledReason: not null })
                continue;
            _sources.SetItemChecked(i, value);
        }
    }

    private static string SettingsPath => Path.Combine(AppContext.BaseDirectory, "settings.json");

    private AppSettings LoadSettings()
    {
        if (!File.Exists(SettingsPath))
            return new(null, null, null);
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(SettingsPath));
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Array)
                return new(root.Deserialize<string[]>()?.ToHashSet(StringComparer.Ordinal), null, null);
            if (root.ValueKind == JsonValueKind.Object)
            {
                var sources = root.TryGetProperty("sources", out var sourceList)
                    ? sourceList.Deserialize<string[]>()?.ToHashSet(StringComparer.Ordinal)
                    : null;
                var outputFolder = root.TryGetProperty("outputFolder", out var folder) && folder.ValueKind == JsonValueKind.String
                    ? folder.GetString()
                    : null;
                var searchLimit = root.TryGetProperty("searchLimit", out var limit) && limit.TryGetInt32(out var value)
                    ? (int?)value
                    : null;
                var theme = root.TryGetProperty("theme", out var themeValue) && themeValue.ValueKind == JsonValueKind.String
                    ? themeValue.GetString()
                    : null;
                var loudnessEnabled = root.TryGetProperty("loudnessEnabled", out var enabled)
                    && enabled.ValueKind is JsonValueKind.True or JsonValueKind.False ? enabled.GetBoolean() : (bool?)null;
                var targetLufs = root.TryGetProperty("targetLufs", out var target) && target.TryGetDouble(out var lufs) && double.IsFinite(lufs)
                    ? (double?)lufs : null;
                var sampleRate = root.TryGetProperty("sampleRate", out var rate) && rate.TryGetInt32(out var samples)
                    && samples is 44100 or 48000 or 96000 or 192000 ? samples : (int?)null;
                var updateRepositoryUrl = root.TryGetProperty("updateRepositoryUrl", out var updateUrl)
                    && updateUrl.ValueKind == JsonValueKind.String ? updateUrl.GetString() : null;
                return new(sources, outputFolder, searchLimit, theme, loudnessEnabled, targetLufs, sampleRate, updateRepositoryUrl);
            }
            return new(null, null, null);
        }
        catch (Exception ex)
        {
            AppendLog("無法讀取程式設定：" + ex.Message);
            return new(null, null, null);
        }
    }

    private void QueueSettingsSave()
    {
        if (!_settingsLoaded || _sourceSaveQueued || IsDisposed || !IsHandleCreated)
            return;
        _sourceSaveQueued = true;
        BeginInvoke(() =>
        {
            _sourceSaveQueued = false;
            if (!IsDisposed)
                SaveSettings();
        });
    }

    private void SaveSettings()
    {
        if (!_settingsLoaded)
            return;
        try
        {
            var selectedSources = _sources.CheckedItems.Cast<SourceOption>()
                .Where(source => source.DisabledReason is null)
                .Select(source => source.Name)
                .ToArray();
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new
            {
                sources = selectedSources,
                outputFolder = _outputFolder.Text,
                searchLimit = int.Parse(_searchLimit.SelectedItem?.ToString() ?? "5"),
                theme = _themeChoice,
                language = UiLanguage.Choice,
                loudnessEnabled = _loudnessEnabled.Checked,
                targetLufs = (double)_targetLufs.Value,
                sampleRate = _completedSampleRate.SampleRate ?? 0,
                updateRepositoryUrl = _settings.UpdateRepositoryUrl,
            }));
        }
        catch (Exception ex)
        {
            AppendLog("無法儲存程式設定：" + ex.Message);
        }
    }

    private sealed record AppSettings(HashSet<string>? Sources, string? OutputFolder, int? SearchLimit, string? Theme = null,
        bool? LoudnessEnabled = null, double? TargetLufs = null, int? SampleRate = null, string? UpdateRepositoryUrl = null);

    private sealed record ThemePalette(Color Canvas, Color Surface, Color PrimaryText, Color SecondaryText, Color Accent, Color Selection, Color Border, Color CanvasEnd);

    private void SetSearchBusy(bool busy, string? status = null)
    {
        _searchButton.Enabled = !busy;
        _sources.Enabled = !busy;
        _searchButton.Cursor = busy ? Cursors.WaitCursor : Cursors.Arrow;
        _sources.Cursor = busy ? Cursors.WaitCursor : Cursors.Arrow;
        _results.Cursor = Cursors.Arrow;
        _resultTabs.Cursor = Cursors.Arrow;
        _status.Text = status ?? _status.Text;
        if (!busy)
        {
            Cursor = Cursors.Arrow;
            Cursor.Current = Cursors.Arrow;
        }
    }

    private void SetDownloadBusy(bool busy, string? status = null)
    {
        _downloadButton.Enabled = !busy;
        _downloadButton.Cursor = busy ? Cursors.WaitCursor : Cursors.Arrow;
        _status.Text = status ?? _status.Text;
    }

    private void AppendLog(string line)
    {
        if (IsDisposed)
            return;
        if (InvokeRequired)
        {
            BeginInvoke(() => AppendLog(line));
            return;
        }
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {line}{Environment.NewLine}");
    }

    private sealed record SourceOption(string Name, string? DisabledReason)
    {
        public override string ToString() => DisabledReason is null
            ? DisplaySourceName(Name)
            : $"{DisplaySourceName(Name)}（停用）";
    }

    private sealed record SongResult(string Id, string Title, string Artists, string Album, string Format, string Duration, string Source, string CoverUrl);
}
