namespace VukinamP.UI.VideoWindow;

/// <summary>Sve od čega zavisi obris titla: kad se ništa od ovoga ne promeni, obris se ne pravi ponovo.</summary>
internal readonly record struct SubtitleLayoutKey(string Text, Rectangle Area, int Bottom, int FontPixels, string FontFamily);
