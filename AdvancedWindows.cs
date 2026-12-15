using Microsoft.Win32;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Pulso;

internal static partial class WindowsOps
{
    const string WirelessDisplay = "App.WirelessDisplay.Connect~~~~0.0.1.0";

    static Saved ReadService(Change change)
    {
        using var key = Registry.LocalMachine.OpenSubKey(change.Location);
        if (key?.GetValue("Start") is not int start) return new(change, null, "unavailable");
        var delayed = key.GetValue("DelayedAutoStart") is int state ? state.ToString(CultureInfo.InvariantCulture) : "absent";
        return new(change, $"{start}:{delayed}", "service-start");
    }

    static void WriteService(Change change, string value, string kind)
    {
        var values = value.Split(':');
        string service = System.IO.Path.GetFileName(change.Location);
        string mode = values[0] switch
        {
            "0" => "boot",
            "1" => "system",
            "2" when values.Length > 1 && values[1] == "1" => "delayed-auto",
            "2" => "auto",
            "3" => "demand",
            "4" => "disabled",
            _ => throw new InvalidOperationException("Modo de inicialização do serviço inválido.")
        };
        Run("sc.exe", "config", service, "start=", mode);
        if (kind != "service-start" || values.Length != 2) return;
        using var key = Registry.LocalMachine.OpenSubKey(change.Location, true);
        if (values[1] == "absent") key?.DeleteValue("DelayedAutoStart", false);
        else if (int.TryParse(values[1], CultureInfo.InvariantCulture, out int delay)) key?.SetValue("DelayedAutoStart", delay, RegistryValueKind.DWord);
    }

    static Saved ReadAdvanced(Change change)
    {
        switch (change.Type)
        {
            case "hibernate":
                using (var power = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power"))
                {
                    if (power?.GetValue("HibernateEnabled") is not int enabled) return new(change, null, "unavailable");
                    if (enabled == 0) return new(change, "off", change.Kind);
                    int size = power.GetValue("HiberFileSizePercent") is int percent ? percent : 0;
                    if (power.GetValue("HiberFileType") is not int type || type is not (1 or 2) || size is < 0 or > 100)
                        throw new InvalidOperationException("O Windows não informou o tipo ou a configuração da hibernação em formato reconhecido.");
                    return new(change, type == 1 ? "reduced" : $"full:{size}", change.Kind);
                }
            case "ntfs-access":
                string parsed = ParseNtfsMode(Run("fsutil.exe", "behavior", "query", "disablelastaccess"));
                return new(change, parsed, change.Kind);
            case "wireless-display":
                string state = FeatureState();
                return state is "Installed" or "NotPresent" ? new(change, state, change.Kind) : new(change, null, "unavailable");
            default:
                throw new InvalidOperationException("Ajuste avançado desconhecido.");
        }
    }

    internal static string ParseNtfsMode(string output)
    {
        var match = Regex.Match(output, @"=\s*([0-3])\b", RegexOptions.CultureInvariant);
        return match.Success ? match.Groups[1].Value : throw new InvalidOperationException("O Windows não informou o modo de último acesso NTFS.");
    }

    static string FeatureState() => PowerShell($"(Get-WindowsCapability -Online -Name '{WirelessDisplay}').State");

    static void WriteAdvanced(Change change, string value)
    {
        switch (change.Type)
        {
            case "hibernate":
                if (value == "off")
                {
                    Run("powercfg.exe", "/hibernate", "off");
                    break;
                }
                if (value == "reduced")
                {
                    Run("powercfg.exe", "/hibernate", "/size", "0");
                    Run("powercfg.exe", "/hibernate", "/type", "reduced");
                    break;
                }
                if (!value.StartsWith("full:", StringComparison.Ordinal) || !int.TryParse(value.AsSpan(5), out int size) || size is < 0 or > 100)
                    throw new InvalidOperationException("Perfil de hibernação anterior inválido.");
                Run("powercfg.exe", "/hibernate", "on");
                Run("powercfg.exe", "/hibernate", "/type", "full");
                Run("powercfg.exe", "/hibernate", "/size", size.ToString(CultureInfo.InvariantCulture));
                break;
            case "ntfs-access":
                if (value is not ("0" or "1" or "2" or "3")) throw new InvalidOperationException("Modo NTFS inválido.");
                Run("fsutil.exe", "behavior", "set", "disablelastaccess", value);
                break;
            case "wireless-display":
                if (value is not ("Installed" or "NotPresent")) throw new InvalidOperationException("Estado de projeção inválido.");
                if (FeatureState() == value) break;
                string action = value == "Installed" ? "Add-WindowsCapability" : "Remove-WindowsCapability";
                var restart = PowerShell($"({action} -Online -Name '{WirelessDisplay}').RestartNeeded", 600000);
                if (restart.Equals("False", StringComparison.OrdinalIgnoreCase) && FeatureState() != value)
                    throw new InvalidOperationException("O Windows ainda está processando a Projeção sem Fio. Consulte Recursos Opcionais.");
                break;
        }
    }
}

internal sealed class LocalTimer : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds { public uint Min, Max; }
    [DllImport("winmm.dll")] static extern uint timeGetDevCaps(out Bounds bounds, uint length);
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint period);
    [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint period);

    uint period;
    public uint Current => period;
    public (uint Min, uint Max) Range()
    {
        if (timeGetDevCaps(out var bounds, (uint)Marshal.SizeOf<Bounds>()) != 0)
            throw new InvalidOperationException("O Windows não informou as resoluções disponíveis.");
        return (bounds.Min, bounds.Max);
    }

    public void Start()
    {
        if (period != 0) return;
        uint requested = Range().Min;
        if (requested == 0 || timeBeginPeriod(requested) != 0)
            throw new InvalidOperationException("O Windows recusou o pedido de resolução.");
        period = requested;
    }

    public void Stop()
    {
        if (period == 0) return;
        if (timeEndPeriod(period) != 0) throw new InvalidOperationException("O Windows recusou o encerramento da solicitação.");
        period = 0;
    }

    public (double Median, double P95) Measure()
    {
        var times = new double[32];
        for (int i = 0; i < times.Length; i++)
        {
            long stamp = Stopwatch.GetTimestamp();
            Thread.Sleep(1);
            times[i] = Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
        }
        Array.Sort(times);
        return ((times[15] + times[16]) / 2, times[30]);
    }

    public void Dispose() => Stop();
}
