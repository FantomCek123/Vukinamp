using VukinamP.UI.Tray;

namespace VukinamP.Tests.UI.Tray;

public sealed class TrayTextTests
{
    [Fact]
    public void Fit_ShortText_IsUnchanged() =>
        Assert.Equal("Đorđe Balašević - Ćaletova pesma - VukinamP", TrayText.Fit("Đorđe Balašević - Ćaletova pesma - VukinamP"));

    [Fact]
    public void Fit_LongText_IsCutWithEllipsis()
    {
        var text = TrayText.Fit(new string('a', 300));

        Assert.Equal(TrayText.MaxLength, text.Length);
        Assert.EndsWith("…", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Fit_DoesNotSplitSurrogatePair()
    {
        var text = new string('a', TrayText.MaxLength - 2) + "😀" + new string('b', 10);

        var fitted = TrayText.Fit(text);

        Assert.True(fitted.Length <= TrayText.MaxLength);
        Assert.False(char.IsHighSurrogate(fitted[^2]));
    }

    [Fact]
    public void Fit_ExactlyMaxLength_IsUnchanged()
    {
        var text = new string('x', TrayText.MaxLength);

        Assert.Same(text, TrayText.Fit(text));
    }
}
