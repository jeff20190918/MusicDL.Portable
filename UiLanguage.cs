using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MusicDL.Portable;

internal static class UiLanguage
{
    public static readonly (string Id, string Name)[] Options =
    [
        ("system", "跟隨系統"), ("zh-TW", "繁體中文"), ("zh-CN", "简体中文"),
        ("en", "English"), ("ja", "日本語"), ("ko", "한국어"), ("ru", "Русский"),
        ("es", "Español"), ("fr", "Français"), ("de", "Deutsch"), ("it", "Italiano"),
        ("pt-BR", "Português (Brasil)")
    ];

    public static string Choice { get; set; } = "system";
    public static string Current { get; private set; } = "zh-TW";
    private static Dictionary<string, string> _strings = new(StringComparer.Ordinal);
    private static Dictionary<string, string> _english = new(StringComparer.Ordinal);
    private static readonly List<(Regex Pattern, string Translation)> Templates = [];
    private static readonly List<(string Prefix, string Translation)> Prefixes = [];
    private static readonly ConditionalWeakTable<Control, object> Bound = new();
    private static readonly Regex Argument = new(@"\{(\d+)\}", RegexOptions.Compiled);

    public static void Initialize()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "settings.json");
            if (File.Exists(path))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (doc.RootElement.ValueKind == JsonValueKind.Object
                    && doc.RootElement.TryGetProperty("language", out var language)
                    && language.ValueKind == JsonValueKind.String
                    && Options.Any(option => option.Id == language.GetString()))
                    Choice = language.GetString()!;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }

        var culture = CultureInfo.CurrentUICulture;
        Current = Choice != "system" ? Choice : culture.TwoLetterISOLanguageName switch
        {
            "zh" => culture.Name.Contains("Hant", StringComparison.OrdinalIgnoreCase)
                || culture.Name is "zh-TW" or "zh-HK" or "zh-MO" ? "zh-TW" : "zh-CN",
            "pt" => "pt-BR",
            var id when Options.Any(option => option.Id == id) => id,
            _ => "en"
        };
        if (Current == "zh-TW") return;
        _english = Load("en");
        _strings = Current == "en" ? _english : Load(Current);
        foreach (var (key, value) in _strings.OrderByDescending(pair => pair.Key.Length))
        {
            var matches = Argument.Matches(key);
            if (matches.Count == 0)
            {
                if (key.EndsWith('：') || key.EndsWith(" · ", StringComparison.Ordinal))
                    Prefixes.Add((key, value));
                continue;
            }
            var pattern = new System.Text.StringBuilder(@"\A");
            var offset = 0;
            foreach (Match match in matches)
            {
                pattern.Append(Regex.Escape(key[offset..match.Index]));
                pattern.Append("(.*?)");
                offset = match.Index + match.Length;
            }
            pattern.Append(Regex.Escape(key[offset..])).Append(@"\z");
            Templates.Add((new Regex(pattern.ToString(), RegexOptions.Singleline | RegexOptions.Compiled), value));
        }
    }

    private static Dictionary<string, string> Load(string id)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"MusicDL.Localization.{id}.json");
        return stream is null ? new(StringComparer.Ordinal)
            : JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? new(StringComparer.Ordinal);
    }

    public static string T(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        if (Current == "zh-TW") return text;
        if (_strings.TryGetValue(text, out var exact)) return exact;
        if (_english.TryGetValue(text, out var fallback)) return fallback;
        foreach (var (pattern, translation) in Templates)
        {
            var match = pattern.Match(text);
            if (!match.Success) continue;
            return Argument.Replace(translation, arg =>
            {
                var index = int.Parse(arg.Groups[1].Value, CultureInfo.InvariantCulture) + 1;
                return index < match.Groups.Count ? match.Groups[index].Value : arg.Value;
            });
        }
        foreach (var (prefix, translation) in Prefixes)
            if (text.StartsWith(prefix, StringComparison.Ordinal))
                return translation + T(text[prefix.Length..]);
        return text;
    }

    public static void Bind(Control control)
    {
        if (Bound.TryGetValue(control, out _)) return;
        Bound.Add(control, new object());
        if (control is Label or Button or Form or TabPage)
        {
            var updating = false;
            void TranslateText()
            {
                if (updating) return;
                var translated = T(control.Text);
                if (translated == control.Text) return;
                updating = true;
                try { control.Text = translated; }
                finally { updating = false; }
            }
            TranslateText();
            control.TextChanged += (_, _) => TranslateText();
        }
        if (!string.IsNullOrEmpty(control.AccessibleName)) control.AccessibleName = T(control.AccessibleName);
        if (control is DataGridView grid)
        {
            foreach (DataGridViewColumn column in grid.Columns) column.HeaderText = T(column.HeaderText);
            grid.ColumnAdded += (_, e) => e.Column.HeaderText = T(e.Column.HeaderText);
            grid.CellFormatting += (_, e) =>
            {
                if (e.Value is string value && e.ColumnIndex >= 0
                    && grid.Columns[e.ColumnIndex].Name is "Status" or "Reason" or "Volume" or "Loudness"
                        or "Target" or "Difference" or "Pause" or "Cancel" or "Control")
                {
                    e.Value = T(value);
                    e.FormattingApplied = true;
                }
            };
        }
        foreach (Control child in control.Controls) Bind(child);
    }

    public static void SetToolTip(ToolTip tip, Control control, string? text) => tip.SetToolTip(control, T(text));

    public static DialogResult ShowMessage(IWin32Window? owner, string text, string caption,
        MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None) =>
        MessageBox.Show(owner, T(text), T(caption), buttons, icon);
}
