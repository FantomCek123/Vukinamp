using System.Diagnostics;
using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>
/// Prioritet procesa programa (Task Manager > Details > Set priority). Viši prioritet smanjuje šanse da zvuk zastane
/// dok je računar zauzet. Važi odmah i primenjuje se pri svakom pokretanju.
/// </summary>
public sealed class ProcessPrioritySetting : ChoiceSetting<ProcessPriorityClass>
{
    private const int DisplayOrder = 10;

    private ProcessPrioritySetting()
        : base(
            key: "other.processPriority",
            group: SettingGroups.Other,
            displayName: "Process priority",
            defaultValue: ProcessPriorityClass.Normal,
            choices:
            [
                SettingChoice.Of(ProcessPriorityClass.Normal, "Normal"),
                SettingChoice.Of(ProcessPriorityClass.AboveNormal, "Above normal"),
                SettingChoice.Of(ProcessPriorityClass.High, "High"),
            ],
            description: "A higher priority helps the sound play without dropouts while the computer is busy. "
                + "\"High\" can slow down other programs.",
            order: DisplayOrder)
    {
    }

    public static ProcessPrioritySetting Instance { get; } = new();
}
