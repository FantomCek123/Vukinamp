using VukinamP.Playback.Player;
using VukinamP.Playback.Playlists;
using VukinamP.UI.Settings;
using VukinamP.UI.WinampVisualization;
using VukinamP.WinampVis;

namespace VukinamP.Tests.WinampVis;

public sealed class WinampVisTests
{
    [Fact]
    public void Frame_ConvertsSoundToWinampBytes_InBothChannels()
    {
        var frame = new VisFrame();
        var wave = new float[VisFrame.Samples];
        var spectrum = new float[VisFrame.Samples];
        wave[0] = 1f;
        wave[1] = -1f;
        wave[2] = 0.5f;
        wave[3] = 3f;
        spectrum[0] = 1f;
        spectrum[1] = 0.5f;
        spectrum[2] = -1f;

        frame.SetAudio(wave, spectrum);

        Assert.Equal(127, (sbyte)frame.Waveform[0]);
        Assert.Equal(-127, (sbyte)frame.Waveform[1]);
        Assert.Equal(64, (sbyte)frame.Waveform[2]);
        Assert.Equal(127, (sbyte)frame.Waveform[3]);
        Assert.Equal(255, frame.Spectrum[0]);
        Assert.Equal(128, frame.Spectrum[1]);
        Assert.Equal(0, frame.Spectrum[2]);
        Assert.Equal(frame.Waveform[0], frame.Waveform[VisFrame.Samples]);
        Assert.Equal(frame.Spectrum[1], frame.Spectrum[VisFrame.Samples + 1]);
    }

    [Fact]
    public void Frame_ShortInput_IsPaddedWithSilence()
    {
        var frame = new VisFrame();

        frame.SetAudio([0.5f], [1f]);

        Assert.Equal(0, frame.Waveform[1]);
        Assert.Equal(0, frame.Spectrum[VisFrame.Samples - 1]);
    }

    // VukinamP piše, pomoćni program čita (i obrnuto za komande), kroz istu imenovanu memoriju.
    [Fact]
    public void SharedMemory_RoundTripsFrameQuitAndCommands()
    {
        var name = "VukinamP.Vis.Test." + Guid.NewGuid().ToString("N");
        using var writer = VisSharedMemory.Create(name);
        using var reader = VisSharedMemory.Open(name);
        Assert.NotNull(reader);

        var sent = new VisFrame { PlayState = 3, PositionMilliseconds = 1234, LengthMilliseconds = 240_000, Title = "Ćiribu - Ćiriba" };
        sent.SetAudio([0.25f, -0.5f], [0.75f]);
        var before = reader.Sequence;
        writer.Write(sent);

        var received = new VisFrame();
        reader.Read(received);
        Assert.Equal(before + 1, reader.Sequence);
        Assert.Equal(3, received.PlayState);
        Assert.Equal(1234, received.PositionMilliseconds);
        Assert.Equal(240_000, received.LengthMilliseconds);
        Assert.Equal("Ćiribu - Ćiriba", received.Title);
        Assert.Equal(sent.Waveform, received.Waveform);
        Assert.Equal(sent.Spectrum, received.Spectrum);

        Assert.False(reader.IsQuitRequested);
        writer.RequestQuit();
        Assert.True(reader.IsQuitRequested);

        reader.PostCommand(WinampCommands.Next);
        Assert.Equal(WinampCommands.Next, writer.TakeCommand());
        Assert.Equal(0, writer.TakeCommand());
    }

    [Fact]
    public void SharedMemory_LongTitle_IsCut_AndMissingMemoryIsNull()
    {
        var name = "VukinamP.Vis.Test." + Guid.NewGuid().ToString("N");
        using var writer = VisSharedMemory.Create(name);
        using var reader = VisSharedMemory.Open(name)!;
        writer.Write(new VisFrame { Title = new string('x', 2000) });

        var received = new VisFrame();
        reader.Read(received);

        Assert.Equal(VisFrame.MaxTitleLength, received.Title.Length);
        Assert.Null(VisSharedMemory.Open("VukinamP.Vis.Missing." + Guid.NewGuid().ToString("N")));
        Assert.Equal($"VukinamP.Vis.{Environment.ProcessId}", VisSharedMemory.GetName(Environment.ProcessId));
    }

    [Fact]
    public void Plugins_AreFoundInWinampPluginsFolder_WithFriendlyNames()
    {
        var winamp = Path.Combine(Path.GetTempPath(), "VukinamP.WinampTest." + Guid.NewGuid().ToString("N"));
        var plugins = Path.Combine(winamp, WinampVisPlugins.PluginsFolder);
        Directory.CreateDirectory(plugins);
        try
        {
            File.WriteAllText(Path.Combine(plugins, "vis_milk2.dll"), string.Empty);
            File.WriteAllText(Path.Combine(plugins, "vis_avs.dll"), string.Empty);
            File.WriteAllText(Path.Combine(plugins, "vis_Other.dll"), string.Empty);
            File.WriteAllText(Path.Combine(plugins, "in_mp3.dll"), string.Empty);

            var found = WinampVisPlugins.Find(winamp);

            Assert.Equal(3, found.Count);
            Assert.Contains(found, plugin => plugin.Name == "MilkDrop 2" && plugin.FileName == "vis_milk2.dll");
            Assert.Contains(found, plugin => plugin.Name == "Advanced Visualization Studio (AVS)");
            Assert.Contains(found, plugin => plugin.Name == "Other");
            Assert.All(found, plugin => Assert.True(File.Exists(plugin.FilePath)));
        }
        finally
        {
            Directory.Delete(winamp, recursive: true);
        }

        Assert.Empty(WinampVisPlugins.Find(null));
        Assert.Empty(WinampVisPlugins.Find(Path.Combine(winamp, "missing")));
        Assert.Equal("G-Force", WinampVisPlugins.GetName("vis_G-Force.dll"));
    }

    [Fact]
    public void PluginSetting_OffersFoundPlugins_AndKeepsMissingChoice()
    {
        var setting = new VisualizationPluginSetting(() =>
        [
            new WinampVisPlugin("vis_avs.dll", @"C:\Winamp\Plugins\vis_avs.dll", "AVS"),
            new WinampVisPlugin("vis_milk2.dll", @"C:\Winamp\Plugins\vis_milk2.dll", "MilkDrop 2"),
        ]);

        var choices = setting.GetChoices("vis_milk2.dll");
        Assert.Equal(["vis_avs.dll", "vis_milk2.dll"], choices.Select(choice => (string)choice.Value));

        var withMissing = setting.GetChoices("vis_gone.dll");
        Assert.Equal("vis_gone.dll", withMissing[0].Value);
        Assert.EndsWith(VisualizationPluginSetting.NotFoundSuffix, withMissing[0].DisplayName, StringComparison.Ordinal);
        Assert.Equal(WinampVisPlugins.DefaultFileName, setting.DefaultValue);
        Assert.Contains(VisualizationPluginSetting.Instance, VisualizationSettings.All);
    }

    // Bez pomoćnog programa (ili bez Winampa) ništa se ne pokreće, a plejer radi dalje.
    [Fact]
    public async Task Controller_WithoutHost_DoesNotStart()
    {
        await using var settings = new VukinamP.Infrastructure.Settings.SettingsService(
            new VukinamP.Core.Settings.SettingsCatalog([.. UiSettings.All]),
            new VukinamP.Tests.Settings.FakeSettingsStore(),
            new Microsoft.Extensions.Time.Testing.FakeTimeProvider());
        var player = new VukinamP.Tests.UI.RecordingPlayer(PlaylistSet.Empty, new TransitionSnapshot(TimeSpan.Zero, TimeSpan.FromHours(1), IsPaused: false, IsRunning: false, []));
        var directory = Path.Combine(Path.GetTempPath(), "VukinamP.VisTest." + Guid.NewGuid().ToString("N"));
        using var controller = new WinampVisController(player, settings, directory, _ => { }, hostPath: Path.Combine(directory, "missing.exe"));

        var result = controller.Start();

        Assert.NotEqual(WinampVisStartResult.Started, result);
        Assert.False(controller.IsRunning);
        controller.Stop();
        Assert.False(controller.IsRunning);
    }

    [Fact]
    public void WinampCommands_ArePlayerButtons()
    {
        Assert.True(WinampCommands.IsPlayerCommand(WinampCommands.Previous));
        Assert.True(WinampCommands.IsPlayerCommand(WinampCommands.Next));
        Assert.False(WinampCommands.IsPlayerCommand(40001));
        Assert.Equal(40048, WinampCommands.Next);
    }
}
