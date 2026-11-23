namespace VukinamP.Core.Settings;

/// <summary>Ishod provere vrednosti podešavanja. <c>default</c> je ispravna vrednost.</summary>
public readonly record struct SettingValidation
{
    public static SettingValidation Valid => default;

    /// <summary>Poruka za korisnika (engleski) kad vrednost nije ispravna; inače <see langword="null"/>.</summary>
    public string? Error { get; private init; }

    public bool IsValid => Error is null;

    public static SettingValidation Invalid(string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        return new SettingValidation { Error = error };
    }
}
