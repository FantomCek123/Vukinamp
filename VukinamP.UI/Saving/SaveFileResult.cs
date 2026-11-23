namespace VukinamP.UI.Saving;

/// <summary>Ishod čuvanja na jedno mesto.</summary>
/// <param name="TargetPath">Gde je kopija (ili gde je trebalo da bude).</param>
/// <param name="Outcome">Šta se desilo.</param>
/// <param name="Error">Razlog neuspeha (za log); null kad je uspelo.</param>
public sealed record SaveFileResult(string TargetPath, SaveFileOutcome Outcome, Exception? Error = null);
