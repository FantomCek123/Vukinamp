namespace VukinamP.Sources.Tools;

/// <summary>Događaj pripreme spoljnog alata (naziv alata za poruku korisniku).</summary>
public sealed class ExternalToolEventArgs : EventArgs
{
    public ExternalToolEventArgs(string toolName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolName);
        ToolName = toolName;
    }

    /// <summary>Naziv alata (npr. "FFmpeg").</summary>
    public string ToolName { get; }
}
