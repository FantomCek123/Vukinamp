namespace VukinamP.Audio.Output;

/// <summary>Izlazni audio uređaj: Id koji Windows ne menja (pamti se u podešavanjima) i naziv za prikaz.</summary>
public sealed record AudioDeviceInfo(string Id, string Name);
