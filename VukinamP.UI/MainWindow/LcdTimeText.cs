namespace VukinamP.UI.MainWindow;

/// <summary>
/// Vreme za LCD: četiri cifre (<c>MMSS</c>, a od 100 minuta <c>HHMM</c>) i da li ispred stoji minus (preostalo vreme).
/// </summary>
/// <param name="IsNegative">Preostalo vreme (minus ispred).</param>
/// <param name="Digits">Tačno četiri cifre.</param>
/// <param name="IsHours">Cifre su sati i minuti, ne minuti i sekunde.</param>
public readonly record struct LcdTimeText(bool IsNegative, string Digits, bool IsHours);
