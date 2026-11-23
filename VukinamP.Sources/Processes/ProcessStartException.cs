namespace VukinamP.Sources.Processes;

/// <summary>Spoljni program nije mogao da se pokrene (nema fajla, nije program, blokirao ga je antivirus).</summary>
public class ProcessStartException : Exception
{
    public ProcessStartException()
        : this("Program nije mogao da se pokrene.")
    {
    }

    public ProcessStartException(string message)
        : base(message)
    {
    }

    public ProcessStartException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
