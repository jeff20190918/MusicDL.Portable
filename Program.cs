namespace MusicDL.Portable;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        UiLanguage.Initialize();
        var systemFont = SystemFonts.MessageBoxFont ?? Control.DefaultFont;
        Application.SetDefaultFont(new Font(systemFont, systemFont.Style));
        Application.Run(new MainForm());
    }
}
