namespace MusicDL.Portable;

internal sealed class LoudnessLevelSelector : MainForm.ThemedComboBox
{
    private static readonly decimal[] Levels = [-23, -18, -14];
    private decimal _value = -18;
    private bool _updating;
    public event EventHandler? ValueChanged;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public decimal Value
    {
        get => _value;
        set
        {
            value = Math.Clamp(value, -36, -10);
            var changed = _value != value;
            _value = value;
            _updating = true;
            var index = Array.IndexOf(Levels, value);
            SelectedIndex = index >= 0 ? index : 3;
            _updating = false;
            if (changed) ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public LoudnessLevelSelector()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        DropDownWidth = 220;
        MainForm.ConfigureThemeCombo(this);
        Items.AddRange(["較小（-23 LUFS）", "接近（-18 LUFS）", "較大（-14 LUFS）", "自訂…"]);
        SelectedIndex = 1;
        SelectionChangeCommitted += (_, _) =>
        {
            if (_updating) return;
            if (SelectedIndex is >= 0 and < 3) Value = Levels[SelectedIndex];
            else
            {
                using var dialog = new Form
                {
                    Text = "自訂目標音量", StartPosition = FormStartPosition.CenterParent,
                    FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
                    ClientSize = new Size(340, 130), Font = Font
                };
                var label = new Label { Text = "自訂響度（LUFS，越接近 0 越大聲）", AutoSize = true, Location = new Point(12, 12) };
                var number = new NumericUpDown { Minimum = -36, Maximum = -10, DecimalPlaces = 1, Increment = 0.5M,
                    Value = _value, Location = new Point(12, 40), Width = 110 };
                var ok = new Button { Text = "確定", DialogResult = DialogResult.OK, Location = new Point(160, 86) };
                var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Location = new Point(245, 86) };
                dialog.Controls.AddRange([label, number, ok, cancel]);
                dialog.AcceptButton = ok;
                dialog.CancelButton = cancel;
                UiLanguage.Bind(dialog);
                if (dialog.ShowDialog(FindForm()) == DialogResult.OK) Value = number.Value;
                else Value = _value;
            }
        };
    }
}

internal static class LoudnessPresentation
{
    public static string Level(decimal target) => target switch
    {
        -23 => "較小（-23 LUFS）", -18 => "接近（-18 LUFS）", -14 => "較大（-14 LUFS）", _ => $"自訂（{target:F1} LUFS）"
    };

    public static string Original(double measured, double target) =>
        measured - target > 1 ? "偏大" : measured - target < -1 ? "偏小" : "接近目標";

    public static string Adjustment(double measured, double target)
    {
        var difference = target - measured;
        if (Math.Abs(difference) <= 1) return "接近目標";
        if (difference > 0) return difference >= 4 ? "明顯提高" : "稍微提高";
        return difference <= -4 ? "明顯降低" : "稍微降低";
    }

    public static string Detail(double measured, double target) =>
        $"原始 {measured:F1} LUFS · 目標 {target:F1} LUFS · " +
        (Math.Abs(target - measured) <= 1 ? "差距很小" :
            $"需{(target > measured ? "提高" : "降低")}約 {Math.Abs(target - measured):F1} dB");

    public static string AdjustmentResult(LoudnessAdjustmentResult result, double target)
    {
        var difference = result.After.Integrated - target;
        var outcome = Math.Abs(difference) <= 0.5 ? "達標" : "未達目標";
        return $"原始 {result.Before.Integrated:F1} → 實測 {result.After.Integrated:F1} LUFS · " +
            $"增益 {result.AppliedGainDb:+0.00;-0.00;0.00} dB · 距目標 {difference:+0.0;-0.0;0.0} LUFS · {outcome}";
    }
}
