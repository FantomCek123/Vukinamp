namespace VukinamP.Sources.Tools;

/// <summary>Spoljni alat nije mogao da se pripremi: preuzimanje, provera sume, raspakivanje ili provera verzije.</summary>
public class ToolInstallException : Exception
{
    public ToolInstallException()
        : this("Alat nije mogao da se pripremi.")
    {
    }

    public ToolInstallException(string message)
        : base(message)
    {
    }

    public ToolInstallException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
