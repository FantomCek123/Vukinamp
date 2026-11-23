using System.Collections.Immutable;

namespace VukinamP.Core.Settings;

/// <summary>
/// Ishod <see cref="ISettings.Apply"/>. Primena je sve ili ništa: ako je bar jedna vrednost neispravna,
/// nijedna se ne primenjuje, a <see cref="Errors"/> navodi koje i zašto.
/// </summary>
public sealed record SettingsApplyResult
{
    public static SettingsApplyResult Success { get; } = new([]);

    public SettingsApplyResult(IEnumerable<SettingError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        Errors = [.. errors];
    }

    public ImmutableArray<SettingError> Errors { get; }

    public bool Succeeded => Errors.IsDefaultOrEmpty;
}
