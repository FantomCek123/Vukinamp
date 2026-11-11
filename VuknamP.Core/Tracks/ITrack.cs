namespace VuknamP.Core.Tracks;

/// <summary>Jedna pesma koju plejer može da pusti, bez obzira na to odakle dolazi.</summary>
public interface ITrack
{
    string Id { get; }

    string Title { get; }

    /// <summary>Lokalna putanja (file URI) ili YouTube URL.</summary>
    Uri Source { get; }
}
