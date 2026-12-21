namespace MusicDL.Portable;

internal sealed class AudioSampleRateSelector : MainForm.ThemedComboBox
{
    private static readonly int?[] Rates = [null, 44100, 48000, 96000, 192000];
    private bool _updating;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int? SampleRate
    {
        get => SelectedIndex >= 0 && SelectedIndex < Rates.Length ? Rates[SelectedIndex] : null;
        set
        {
            var index = Array.IndexOf(Rates, value);
            if (index < 0) index = 0;
            if (SelectedIndex == index) return;
            _updating = true;
            SelectedIndex = index;
            _updating = false;
        }
    }

    public event EventHandler? SampleRateChanged;

    public AudioSampleRateSelector()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        MainForm.ConfigureThemeCombo(this);
        Items.AddRange(["原取樣率", "44.1 kHz", "48 kHz", "96 kHz", "192 kHz"]);
        SelectedIndex = 0;
        SelectionChangeCommitted += (_, _) =>
        {
            if (!_updating) SampleRateChanged?.Invoke(this, EventArgs.Empty);
        };
    }
}
