using System.Runtime.InteropServices;

namespace VukinamP.VisHost;

/// <summary>
/// Oponašanje Winamp Wasabi servisa koje dodaci traže preko IPC_GET_API_SERVICE (MilkDrop 2: jezik, aplikacija,
/// sistemske povratne poruke; AVS: jezik). Dispatch kodovi i GUID-ovi su iz Winamp SDK zaglavlja (api_service.h,
/// waservicefactory.h, api_language.h, api_application.h, api_syscb.h; Nullsoft BSD licenca).
/// </summary>
/// <remarks>
/// <para>
/// Svaki Wasabi objekat je C++ klasa izvedena iz Dispatchable, čija je jedina virtuelna funkcija
/// <c>int _dispatch(int msg, void *retval, void **params, int nparam)</c> (thiscall, vtable mesto 0). Ovde je svaki
/// objekat blok memorije čiji je prvi podatak pokazivač na zajednički vtable sa jednom funkcijom; objekat se
/// prepoznaje po adresi. Argument i stiže kao <c>params[i]</c> = adresa argumenta; rezultat se piše u <c>retval</c>;
/// povratna vrednost različita od nule znači "obrađeno".
/// </para>
/// <para>
/// Jezik vraća engleske tekstove i dijaloge iz samog dodatka (LoadString, CreateDialogParam...), pa dodatak radi kao
/// u Winampu na engleskom. Tekstovi bez zadatog bafera se čuvaju trajno po ID-ju, jer dodaci čuvaju pokazivače.
/// </para>
/// </remarks>
internal sealed class WasabiServices
{
    private const int StringChars = 2048;

    // api_service, waServiceFactory, api_language, api_application, api_syscb (dispatch kodovi).
    private const int ServiceGetByGuid = 50;
    private const int FactoryGetGuid = 210;
    private const int FactoryGetInterface = 300;
    private const int FactorySupportNonLocking = 301;
    private const int FactoryReleaseInterface = 310;
    private const int SyscbDeregister = 10;
    private const int SyscbRegister = 20;

    private static readonly Guid LanguageGuid = new("30AED4E5-EF10-4277-8D49-27AB5570E891");
    private static readonly Guid ApplicationGuid = new("23B96771-09D7-46D3-9AE2-20DCEA6C86EA");
    private static readonly Guid SyscbGuid = new("57B7A1B6-700E-44FF-9CB0-70B92BAF3959");

    private readonly DispatchFunction _dispatch;
    private readonly IntPtr _vtable;
    private readonly Dictionary<IntPtr, WasabiObject> _objects = [];
    private readonly Dictionary<(IntPtr Owner, uint Id, bool Wide), IntPtr> _strings = [];
    private readonly IntPtr _languageFactory;
    private readonly IntPtr _applicationFactory;
    private readonly IntPtr _syscbFactory;
    private readonly IntPtr _language;
    private readonly IntPtr _application;
    private readonly IntPtr _syscb;
    private readonly IntPtr _appName;
    private readonly IntPtr _version;
    private readonly IntPtr _appPath;
    private readonly IntPtr _settingsPath;
    private readonly IntPtr _empty;
    private readonly IntPtr _languageId;

    public WasabiServices(string winampDirectory, string settingsDirectory)
    {
        _dispatch = Dispatch;
        _vtable = Marshal.AllocHGlobal(IntPtr.Size);
        Marshal.WriteIntPtr(_vtable, Marshal.GetFunctionPointerForDelegate(_dispatch));

        Service = Create(WasabiObject.Service);
        _languageFactory = Create(WasabiObject.LanguageFactory);
        _applicationFactory = Create(WasabiObject.ApplicationFactory);
        _syscbFactory = Create(WasabiObject.SyscbFactory);
        _language = Create(WasabiObject.Language);
        _application = Create(WasabiObject.Application);
        _syscb = Create(WasabiObject.Syscb);

        _appName = Marshal.StringToHGlobalUni("Winamp");
        _version = Marshal.StringToHGlobalUni(WinampHostWindow.VersionText);
        _appPath = Marshal.StringToHGlobalUni(winampDirectory);
        _settingsPath = Marshal.StringToHGlobalUni(settingsDirectory);
        _empty = Marshal.StringToHGlobalUni(string.Empty);
        _languageId = Marshal.StringToHGlobalUni("en-US");
    }

    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    private delegate int DispatchFunction(IntPtr self, int message, IntPtr result, IntPtr parameters, int count);

    private enum WasabiObject
    {
        Service,
        LanguageFactory,
        ApplicationFactory,
        SyscbFactory,
        Language,
        Application,
        Syscb,
    }

    /// <summary>api_service* koji se vraća na IPC_GET_API_SERVICE.</summary>
    public IntPtr Service { get; }

    private static IntPtr Parameter(IntPtr parameters, int index) => Marshal.ReadIntPtr(Marshal.ReadIntPtr(parameters, index * IntPtr.Size));

    private static int IntParameter(IntPtr parameters, int index) => Marshal.ReadInt32(Marshal.ReadIntPtr(parameters, index * IntPtr.Size));

    private static int Return(IntPtr result, IntPtr value)
    {
        if (result != IntPtr.Zero)
        {
            Marshal.WriteIntPtr(result, value);
        }

        return 1;
    }

    private IntPtr Create(WasabiObject kind)
    {
        var instance = Marshal.AllocHGlobal(IntPtr.Size * 4);
        Marshal.WriteIntPtr(instance, _vtable);
        _objects[instance] = kind;
        return instance;
    }

    // Izuzetak ne sme da izađe u kod dodatka; neobrađen poziv vraća 0, pa dodatak dobija podrazumevanu vrednost.
    private int Dispatch(IntPtr self, int message, IntPtr result, IntPtr parameters, int count)
    {
        try
        {
            if (!_objects.TryGetValue(self, out var kind))
            {
                return 0;
            }

            return kind switch
            {
                WasabiObject.Service => ServiceCall(message, result, parameters),
                WasabiObject.LanguageFactory => FactoryCall(message, result, _language, LanguageGuid),
                WasabiObject.ApplicationFactory => FactoryCall(message, result, _application, ApplicationGuid),
                WasabiObject.SyscbFactory => FactoryCall(message, result, _syscb, SyscbGuid),
                WasabiObject.Language => LanguageCall(message, result, parameters),
                WasabiObject.Application => ApplicationCall(message, result, parameters),
                _ => Return(result, message is SyscbRegister or SyscbDeregister ? 1 : 0),
            };
        }
#pragma warning disable CA1031 // Izuzetak ne sme da prođe kroz C++ kod dodatka.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            HostLog.Write($"Wasabi greška ({message}): {exception.Message}");
            return 0;
        }
    }

    private int ServiceCall(int message, IntPtr result, IntPtr parameters)
    {
        if (message != ServiceGetByGuid)
        {
            return Return(result, IntPtr.Zero);
        }

        var guid = Marshal.PtrToStructure<Guid>(Marshal.ReadIntPtr(parameters));
        var factory = guid == LanguageGuid ? _languageFactory
            : guid == ApplicationGuid ? _applicationFactory
            : guid == SyscbGuid ? _syscbFactory
            : IntPtr.Zero;
        if (factory == IntPtr.Zero)
        {
            HostLog.Write($"Dodatak traži nepoznat Wasabi servis {guid}.");
        }

        return Return(result, factory);
    }

    private static int FactoryCall(int message, IntPtr result, IntPtr api, Guid guid)
    {
        switch (message)
        {
            case FactoryGetInterface:
                return Return(result, api);
            case FactoryGetGuid:
                Marshal.StructureToPtr(guid, result, false);
                return 1;
            case FactorySupportNonLocking:
            case FactoryReleaseInterface:
                return Return(result, 1);
            default:
                return Return(result, IntPtr.Zero);
        }
    }

    private int LanguageCall(int message, IntPtr result, IntPtr parameters)
    {
        switch (message)
        {
            case 30: // StartLanguageSupport(hinstance, guid): engleski iz samog dodatka.
                return Return(result, Parameter(parameters, 0));
            case 10: // GetString(hinst, owner, id, str, maxlen)
            case 11: // GetStringW
            case 12: // GetStringFromGUID(guid, owner, id, str, maxlen)
            case 13: // GetStringFromGUIDW
                return Return(result, LoadText(parameters, wide: message is 11 or 13));
            case 40: // GetLanguageFolder
                return Return(result, _empty);
            case 50: // CreateLDialogParam(localised, original, id, parent, proc, param)
            case 53:
                return Return(result, NativeMethods.CreateDialogParamW(Parameter(parameters, 1), Parameter(parameters, 2), Parameter(parameters, 3), Parameter(parameters, 4), Parameter(parameters, 5)));
            case 51: // LDialogBoxParam
            case 54:
                return Return(result, NativeMethods.DialogBoxParamW(Parameter(parameters, 1), Parameter(parameters, 2), Parameter(parameters, 3), Parameter(parameters, 4), Parameter(parameters, 5)));
            case 52: // LoadLMenu(localised, original, id)
            case 55:
                return Return(result, NativeMethods.LoadMenuW(Parameter(parameters, 1), Parameter(parameters, 2)));
            case 60: // GetLanguageIdentifier
                return Return(result, _languageId);
            case 80: // LoadAccelerators(hinst, owner, name)
            case 81:
                return Return(result, NativeMethods.LoadAcceleratorsW(Parameter(parameters, 1), Parameter(parameters, 2)));
            default: // FindDllHandle*, LoadResourceFromFile*, UseUserNumericLocale, Get_C_NumericLocale (null: tekuća C lokala)...
                return Return(result, IntPtr.Zero);
        }
    }

    // Tekst iz resursa dodatka: u bafer dodatka, ili (bez bafera) u trajnu kopiju po ID-ju.
    private IntPtr LoadText(IntPtr parameters, bool wide)
    {
        var owner = Parameter(parameters, 1);
        var id = (uint)IntParameter(parameters, 2);
        var buffer = Parameter(parameters, 3);
        var length = IntParameter(parameters, 4);

        if (buffer == IntPtr.Zero || length <= 0)
        {
            if (_strings.TryGetValue((owner, id, wide), out var cached))
            {
                return cached;
            }

            buffer = Marshal.AllocHGlobal(StringChars * sizeof(char));
            length = wide ? StringChars : StringChars * sizeof(char);
            _strings[(owner, id, wide)] = buffer;
        }

        var loaded = wide ? NativeMethods.LoadStringW(owner, id, buffer, length) : NativeMethods.LoadStringA(owner, id, buffer, length);
        if (loaded == 0)
        {
            Marshal.WriteInt16(buffer, 0);
        }

        return buffer;
    }

    private int ApplicationCall(int message, IntPtr result, IntPtr parameters) => message switch
    {
        10 => Return(result, _appName),                         // main_getAppName
        20 or 21 => Return(result, _version),                   // main_getVersionString
        30 => Return(result, WinampHostWindow.BuildNumber),     // main_getBuildNumber
        60 => Return(result, NativeMethods.GetModuleHandleW(IntPtr.Zero)),
        110 or 190 => Return(result, _appPath),                 // path_getAppPath, path_getWorkingPath
        120 or 330 => Return(result, _settingsPath),            // path_getUserSettingsPath, path_getSkinSettingsPath
        400 => Return(result, _empty),                          // getATFString
        500 or 510 => Return(result, IntParameter(parameters, 0)), // getScaleX/Y: bez uvećanja
        _ => Return(result, IntPtr.Zero),
    };
}
