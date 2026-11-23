namespace VukinamP.UI.Saving;

/// <summary>Fajl koji Ctrl+S kopira: gde je na disku i pod kojim imenom se čuva.</summary>
/// <param name="SourcePath">Puna putanja fajla (lokalni fajl ili fajl u YouTube kešu).</param>
/// <param name="FileName">Predloženo ime kopije (za YouTube "Izvođač - Naslov.m4a", ne ime iz keša).</param>
public sealed record SavableFile(string SourcePath, string FileName);
