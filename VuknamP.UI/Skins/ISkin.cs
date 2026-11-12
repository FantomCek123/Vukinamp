using System.Drawing;
using VuknamP.Playback.Player;

namespace VuknamP.UI.Skins;

/// <summary>
/// Izgled glavnog prozora: crta pojedinačne delove na mestima koja zadaje raspored
/// (<see cref="MainWindow.MainWindowLayout"/>), u pikselima skina (prozor je 275×116; uvećanje radi pozivalac
/// transformacijom). Skin ne zna za plejer ni za miš, samo crta ono što mu se kaže.
/// </summary>
/// <remarks>
/// Ugrađen je <see cref="DefaultSkin"/> (vektorski, tamni). Delovi odgovaraju sličicama klasičnog Winamp skina
/// (<c>main.bmp</c>, <c>titlebar.bmp</c>, <c>cbuttons.bmp</c>, <c>shufrep.bmp</c>, <c>playpaus.bmp</c>,
/// <c>numbers.bmp</c>, <c>text.bmp</c>, <c>volume.bmp</c>, <c>balance.bmp</c>, <c>posbar.bmp</c>), pa se skin iz
/// <c>.wsz</c> fajla kasnije dodaje kao nova implementacija, bez izmene prozora.
/// </remarks>
public interface ISkin : IDisposable
{
    string Name { get; }

    /// <summary>Pozadina celog prozora, sa okvirima displeja.</summary>
    void DrawBackground(Graphics graphics, Rectangle bounds);

    void DrawTitleBar(Graphics graphics, Rectangle bounds, bool isActive);

    void DrawButton(Graphics graphics, SkinButton button, Rectangle bounds, bool isPressed);

    void DrawToggle(Graphics graphics, SkinToggle toggle, Rectangle bounds, bool isOn, bool isPressed);

    /// <summary>Znak stanja plejera (svira, pauza, stoji, učitava se).</summary>
    void DrawStatus(Graphics graphics, PlayerStatus status, Rectangle bounds);

    /// <summary>
    /// Jedan znak LCD vremena: cifra <c>'0'</c>–<c>'9'</c>, <c>'-'</c> (minus), <c>':'</c> (dvotačka) ili
    /// <c>' '</c> (prazno mesto, kad pesma ne svira).
    /// </summary>
    void DrawTimeGlyph(Graphics graphics, char glyph, Rectangle bounds);

    /// <summary>Širina teksta natpisa u pikselima skina, za pokretni natpis.</summary>
    float MeasureTitle(Graphics graphics, string text);

    /// <summary>Tekst natpisa sa levom ivicom na <paramref name="x"/>; pozivalac ograničava crtanje na <paramref name="bounds"/>.</summary>
    void DrawTitleText(Graphics graphics, string text, Rectangle bounds, float x);

    /// <summary>Slajder sa klizačem; <paramref name="fraction"/> je položaj klizača (0 levo, 1 desno).</summary>
    void DrawSlider(Graphics graphics, SkinSlider slider, Rectangle track, Rectangle thumb, double fraction, bool isPressed);

    /// <summary>Traka pozicije; bez klizača (<see langword="null"/>) kad premotavanje nije moguće.</summary>
    void DrawPositionBar(Graphics graphics, Rectangle track, Rectangle? thumb, bool isPressed);
}
