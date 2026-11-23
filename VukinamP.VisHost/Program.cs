namespace VukinamP.VisHost;

/// <summary>
/// Pomoćni program: <c>VukinamP.VisHost --plugin putanja --module n --memory ime --parent pid --settings folder
/// [--config]</c>. Dodatak radi na posebnoj niti sa velikim stekom (dodaci prave velike nizove na steku; Winamp im daje
/// takvu nit), u DPI-neosetljivom režimu kao u Winampu.
/// </summary>
internal static class Program
{
    private const int PluginThreadStackBytes = 16 * 1024 * 1024;
    private const int BadArgumentsExitCode = 1;

    [STAThread]
    private static int Main(string[] args)
    {
        var options = HostOptions.Parse(args);
        if (options is null)
        {
            return BadArgumentsExitCode;
        }

        HostLog.Start(options.SettingsDirectory);
        Application.SetHighDpiMode(HighDpiMode.DpiUnaware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        using var runner = new VisRunner(options);
        var thread = new Thread(runner.Run, PluginThreadStackBytes) { Name = "Winamp vis", IsBackground = false };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return runner.ExitCode;
    }
}
