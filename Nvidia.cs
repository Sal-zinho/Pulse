using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace Pulso;

internal static unsafe class Nvidia
{
    const uint PowerSetting = 0x1057EB71;
    const int SettingNotFound = -160, ApplicationNotFound = -166;
    const uint ApplicationLocation = 0, DwordType = 0;
    const int UnicodeCharacters = 2048, BinaryBytes = 4096;

    // Layout and interface identifiers are from NVIDIA's nvapi.h and nvapi_interface.h.
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    struct Setting
    {
        public uint Version;
        public fixed ushort Name[UnicodeCharacters];
        public uint Id, Type, Location, IsPredefined, HasDefault;
        public uint Default;
        public fixed byte DefaultData[BinaryBytes];
        public uint Current;
        public fixed byte CurrentData[BinaryBytes];
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    struct ApplicationInfo
    {
        public uint Version, IsPredefined;
        public fixed ushort AppName[UnicodeCharacters], FriendlyName[UnicodeCharacters], Launcher[UnicodeCharacters];
        public fixed ushort FileInFolder[UnicodeCharacters];
        public uint Flags;
        public fixed ushort CommandLine[UnicodeCharacters];
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    struct ProfileInfo
    {
        public uint Version;
        public fixed ushort Name[UnicodeCharacters];
        public uint GpuSupport, IsPredefined, Apps, Settings;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate nint Query(uint id);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Toggle();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Create(out nint handle);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SessionCall(nint handle);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int ProfileCall(nint session, out nint profile);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
    delegate int Find(nint handle, [MarshalAs(UnmanagedType.LPWStr)] string path, out nint profile, ref ApplicationInfo application);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int ProfileDetails(nint handle, nint profile, ref ProfileInfo info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Get(nint handle, nint profile, uint settingId, ref Setting setting);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Set(nint handle, nint profile, ref Setting setting);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Reset(nint handle, nint profile, uint settingId);

    public static bool DriverPresent => File.Exists(Path.Combine(Environment.SystemDirectory, "nvapi64.dll"));
    public static Change PowerProfile(string path) => new("nvidia", "Energia do perfil", path, "1", "nvidia", true);

    public static Saved Read(Change change)
    {
        using var session = new Driver();
        nint profile = session.FindProfile(change.Location);
        if (profile == 0) return new(change, null, "unavailable");
        var state = session.Read(profile);
        return state is { Location: ApplicationLocation, IsPredefined: 0 }
            ? new(change, state.Value.Current.ToString(CultureInfo.InvariantCulture), "nvidia")
            : new(change, null, "nvidia");
    }

    public static void Write(Change change, string? value)
    {
        using var session = new Driver();
        nint profile = session.FindProfile(change.Location);
        if (profile == 0) throw new InvalidOperationException("Um perfil NVIDIA exclusivo para esse executável não está disponível.");
        if (value is null)
        {
            var state = session.Read(profile);
            if (state is not { Location: ApplicationLocation, IsPredefined: 0 }) return;
            Check(session.Resolve<Reset>(0xe4a26362)(session.Handle, profile, PowerSetting), "restaurar a configuração");
        }
        else
        {
            var setting = new Setting { Version = Version<Setting>(1), Id = PowerSetting, Type = DwordType,
                Current = uint.Parse(value, CultureInfo.InvariantCulture) };
            Check(session.Resolve<Set>(0x577dd202)(session.Handle, profile, ref setting), "ajustar a potência do perfil");
        }
        Check(session.Resolve<SessionCall>(0xfcbc7e14)(session.Handle), "salvar o perfil");
    }

    static uint Version<T>(uint version) where T : unmanaged => (uint)sizeof(T) | (version << 16);
    static void Check(int code, string action)
    {
        if (code != 0) throw new InvalidOperationException($"O driver NVIDIA não conseguiu {action} (NVAPI {code}).");
    }

    sealed class Driver : IDisposable
    {
        readonly nint library;
        readonly Query query;
        public readonly nint Handle;
        bool initialized;

        public Driver()
        {
            if (!DriverPresent) throw new InvalidOperationException("Driver NVIDIA NVAPI indisponível.");
            library = NativeLibrary.Load(Path.Combine(Environment.SystemDirectory, "nvapi64.dll"));
            try
            {
                query = Marshal.GetDelegateForFunctionPointer<Query>(NativeLibrary.GetExport(library, "nvapi_QueryInterface"));
                Check(Resolve<Toggle>(0x0150e828)(), "inicializar o NVAPI");
                initialized = true;
                Check(Resolve<Create>(0x0694d52e)(out Handle), "abrir uma sessão");
                Check(Resolve<SessionCall>(0x375dbd6b)(Handle), "carregar os perfis");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public T Resolve<T>(uint id) where T : Delegate
        {
            nint function = query(id);
            return function != 0 ? Marshal.GetDelegateForFunctionPointer<T>(function)
                : throw new NotSupportedException($"A interface NVAPI {id:X8} está indisponível.");
        }

        public nint FindProfile(string path)
        {
            if (path.Length >= UnicodeCharacters) return 0;
            var application = new ApplicationInfo { Version = Version<ApplicationInfo>(4) };
            int status = Resolve<Find>(0xeee566b2)(Handle, path.Replace('\\', '/'), out nint profile, ref application);
            if (status == ApplicationNotFound) return 0;
            Check(status, "localizar o executável");
            Check(Resolve<ProfileCall>(0xda8466a0)(Handle, out var baseProfile), "identificar o perfil base");
            Check(Resolve<ProfileCall>(0x617bff9f)(Handle, out var globalProfile), "identificar o perfil global");
            var info = new ProfileInfo { Version = Version<ProfileInfo>(1) };
            Check(Resolve<ProfileDetails>(0x61cd6fd6)(Handle, profile, ref info), "consultar o perfil");
            return profile != baseProfile && profile != globalProfile && info.Apps == 1 ? profile : 0;
        }

        public Setting? Read(nint profile)
        {
            var setting = new Setting { Version = Version<Setting>(1) };
            int status = Resolve<Get>(0x73bf8338)(Handle, profile, PowerSetting, ref setting);
            if (status == SettingNotFound) return null;
            Check(status, "consultar o ajuste de potência");
            if (setting.Type != DwordType) throw new InvalidOperationException("O driver retornou um tipo de configuração inesperado.");
            return setting;
        }

        public void Dispose()
        {
            if (Handle != 0) Resolve<SessionCall>(0xdad9cff8)(Handle);
            if (initialized) Resolve<Toggle>(0xd22bdd7e)();
            NativeLibrary.Free(library);
        }
    }
}
