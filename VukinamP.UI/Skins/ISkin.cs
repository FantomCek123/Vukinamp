using System.Drawing;
using VukinamP.Playback.Player;

namespace VukinamP.UI.Skins;

/// <summary>
/// Izgled prozora: crta pojedinačne delove na mestima koja zadaje raspored (glavni prozor:
/// <see cref="MainWindow.MainWindowLayout"/>, 275×116; plejlista: <see cref="PlaylistWindow.PlaylistWindowLayout"/>),
/// u pikselima skina (uvećanje radi pozivalac transformacijom). Skin ne zna za plejer ni za miš, samo crta ono što
/// mu se kaže.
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

    /// <summary>Font teksta glavnog prozora i plejlista (podešavanje "Window font"); LCD cifre ga ne koriste.</summary>
    string FontFamily { get; }

    /// <summary>Menja font teksta; prozori posle <see cref="FontChanged"/> mere tekst ponovo i crtaju se.</summary>
    void SetFontFamily(string family);

    /// <summary>Font teksta je promenjen (na UI niti, iz <see cref="SetFontFamily"/>).</summary>
    event EventHandler? FontChanged;

    /// <summary>Boje listi pesama (prozor plejliste).</summary>
    ListStyle List { get; }

    /// <summary>Pozadina celog prozora, sa okvirima displeja.</summary>
    void DrawBackground(Graphics graphics, Rectangle bounds);

    void DrawTitleBar(Graphics graphics, Rectangle bounds, bool isActive);

    void DrawButton(Graphics graphics, SkinButton button, Rectangle bounds, bool isPressed);

    void DrawToggle(Graphics graphics, SkinToggle toggle, Rectangle bounds, bool isOn, bool isPressed);

    /// <summary>
    /// Lampica zvuka u glavnom prozoru: svetli dok se zvuk čuje, ugašena je uz Mute; samo pokazuje stanje (Mute se
    /// menja tasterom M ili iz menija).
    /// </summary>
    void DrawMuteIndicator(Graphics graphics, Rectangle bounds, bool isMuted);

    /// <summary>Znak stanja plejera (svira, pauza, stoji, učitava se).</summary>
    void DrawStatus(Graphics graphics, PlayerStatus status, Rectangle bounds);

    /// <summary>
    /// Jedan znak LCD vremena: cifra <c>'0'</c>–<c>'9'</c>, <c>'-'</c> (minus), <c>':'</c> (dvotačka) ili
    /// <c>' '</c> (prazno mesto, kad pesma ne svira).
    /// </summary>
    void DrawTimeGlyph(Graphics graphics, char glyph, Rectangle bounds);

    /// <summary>
    /// Displej vizuelizacije (spektar ili osciloskop, <c>viscolor.txt</c> u klasičnom skinu); za
    /// <see langword="null"/> (isključena vizuelizacija) ne crta ništa.
    /// </summary>
    void DrawVisualization(Graphics graphics, Rectangle bounds, Visualization.VisualizationFrame? frame);

    /// <summary>Širina teksta natpisa u pikselima skina, za pokretni natpis.</summary>
    float MeasureTitle(Graphics graphics, string text);

    /// <summary>Tekst natpisa sa levom ivicom na <paramref name="x"/>; pozivalac ograničava crtanje na <paramref name="bounds"/>.</summary>
    void DrawTitleText(Graphics graphics, string text, Rectangle bounds, float x);

    /// <summary>
    /// Displej tranzicije (funkcija koje Winamp nema, pa je skin crta sam): <paramref name="weights"/> levo, skraćen
    /// kad ne staje, <paramref name="clock"/> desno. Pauzirana tranzicija je prigušena.
    /// </summary>
    void DrawTransitionDisplay(Graphics graphics, Rectangle bounds, string weights, string clock, bool isPaused, bool isPressed);

    /// <summary>Slajder sa klizačem; <paramref name="fraction"/> je položaj klizača (0 levo, 1 desno).</summary>
    void DrawSlider(Graphics graphics, SkinSlider slider, Rectangle track, Rectangle thumb, double fraction, bool isPressed);

    /// <summary>Traka pozicije; bez klizača (<see langword="null"/>) kad premotavanje nije moguće.</summary>
    void DrawPositionBar(Graphics graphics, Rectangle track, Rectangle? thumb, bool isPressed);

    /// <summary>Pozadina prozora bez prikaza glavnog prozora (prozor plejliste).</summary>
    void DrawWindowFrame(Graphics graphics, Rectangle bounds);

    /// <summary>Naslovna traka sa naslovom prozora.</summary>
    void DrawWindowTitleBar(Graphics graphics, Rectangle bounds, string caption, bool isActive);

    /// <summary>Boja pozadine prozora bez okvira (prostor oko kontrola, npr. iza kartica).</summary>
    void DrawWindowBackground(Graphics graphics, Rectangle bounds);

    /// <summary>Malo dugme sa simbolom (dodaj, ukloni, queue, meni, isprazni).</summary>
    void DrawGlyphButton(Graphics graphics, Rectangle bounds, SkinGlyph glyph, bool isPressed);

    /// <summary>
    /// Kockica tranzicije u prozoru plejliste (funkcija koje Winamp nema, pa je skin crta sam): lice dugmeta sa lampicom
    /// koja svetli dok je tranzicija uključena.
    /// </summary>
    void DrawTransitionToggle(Graphics graphics, Rectangle bounds, bool isOn, bool isPressed);

    /// <summary>Kartica plejliste; izabrana se spaja sa listom ispod sebe.</summary>
    void DrawTab(Graphics graphics, Rectangle bounds, string text, bool isSelected);

    /// <summary>Okvir liste pesama sa pozadinom (<see cref="ListStyle.Background"/>).</summary>
    void DrawListFrame(Graphics graphics, Rectangle bounds);

    /// <summary>Traka za pomeranje liste; bez klizača (<see langword="null"/>) kad je sve vidljivo.</summary>
    void DrawScrollBar(Graphics graphics, Rectangle track, Rectangle? thumb, bool isPressed);

    float MeasureListText(Graphics graphics, string text);

    /// <summary>
    /// Font teksta liste uvećan za <paramref name="zoom"/>, za prave Windows kontrole u prozoru (polje filtera
    /// plejliste); pozivalac ga zatvara.
    /// </summary>
    Font CreateListFont(int zoom);

    /// <summary>Tekst jednog reda; predugačak se skraćuje sa tri tačke.</summary>
    void DrawListText(Graphics graphics, string text, Rectangle bounds, Color color, ListTextAlignment alignment);
}
