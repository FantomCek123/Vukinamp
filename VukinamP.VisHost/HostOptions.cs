namespace VukinamP.VisHost;

/// <summary>Argumenti komandne linije pomoćnog programa (VukinamP ih zadaje pri pokretanju).</summary>
internal sealed record HostOptions
{
    public required string PluginPath { get; init; }

    public int ModuleIndex { get; init; }

    /// <summary>Ime deljene memorije sa zvukom (VisSharedMemory); prazno kad se samo podešava dodatak.</summary>
    public string MemoryName { get; init; } = string.Empty;

    /// <summary>Proces VukinamP-a: kad se on ugasi, gasi se i dodatak.</summary>
    public int ParentProcessId { get; init; }

    /// <summary>Folder za podešavanja dodatka (njegov "Winamp ini" folder) i dnevnik.</summary>
    public required string SettingsDirectory { get; init; }

    /// <summary>Samo prozor podešavanja dodatka (Winamp: Configure plug-in), bez vizualizacije.</summary>
    public bool Configure { get; init; }

    /// <summary>
    /// Čita argumente: <c>--plugin putanja --module n --memory ime --parent pid --settings folder [--config]</c>.
    /// Vraća null kad nedostaje dodatak ili folder podešavanja.
    /// </summary>
    public static HostOptions? Parse(IReadOnlyList<string> args)
    {
        string? plugin = null;
        string? settings = null;
        string memory = string.Empty;
        var module = 0;
        var parent = 0;
        var configure = false;

        for (var i = 0; i < args.Count; i++)
        {
            var next = i + 1 < args.Count ? args[i + 1] : null;
            switch (args[i])
            {
                case "--plugin":
                    plugin = next;
                    i++;
                    break;
                case "--module":
                    _ = int.TryParse(next, out module);
                    i++;
                    break;
                case "--memory":
                    memory = next ?? string.Empty;
                    i++;
                    break;
                case "--parent":
                    _ = int.TryParse(next, out parent);
                    i++;
                    break;
                case "--settings":
                    settings = next;
                    i++;
                    break;
                case "--config":
                    configure = true;
                    break;
            }
        }

        return string.IsNullOrWhiteSpace(plugin) || string.IsNullOrWhiteSpace(settings)
            ? null
            : new HostOptions
            {
                PluginPath = plugin,
                ModuleIndex = Math.Max(0, module),
                MemoryName = memory,
                ParentProcessId = parent,
                SettingsDirectory = settings,
                Configure = configure,
            };
    }
}
