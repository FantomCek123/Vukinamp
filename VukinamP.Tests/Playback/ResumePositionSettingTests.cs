using VukinamP.Core.Settings;
using VukinamP.Playback.Player;
using VukinamP.Playback.Selection;
using VukinamP.Playback.Session;
using VukinamP.Playback.Settings;

namespace VukinamP.Tests.Playback;

public sealed class ResumePositionSettingTests
{
    [Fact]
    public void Definition_PlayerGroupOnByDefault()
    {
        var setting = ResumePositionSetting.Instance;

        Assert.Equal("player.resumePosition", setting.Key);
        Assert.Equal(SettingGroups.Player, setting.Group);
        Assert.True(setting.DefaultValue);
        Assert.Contains(setting, PlaybackSettings.All);
    }

    [Fact]
    public void WithoutResumePosition_StartsFromBeginning_RestKept()
    {
        var session = PlaybackSessionState.Initial with
        {
            ResumePosition = TimeSpan.FromSeconds(95),
            Volume = 0.4f,
            Modes = new PlaybackModes(Shuffle: true, Repeat: false),
        };
        var startup = new PlayerStartup(PlayerStartup.Empty.Playlists, session);

        var changed = startup.WithoutResumePosition();

        Assert.Equal(TimeSpan.Zero, changed.Session.ResumePosition);
        Assert.Equal(session with { ResumePosition = TimeSpan.Zero }, changed.Session);
        Assert.Same(startup.Playlists, changed.Playlists);
    }

    [Fact]
    public void WithoutResumePosition_AlreadyZero_Same()
    {
        Assert.Same(PlayerStartup.Empty, PlayerStartup.Empty.WithoutResumePosition());
    }
}
