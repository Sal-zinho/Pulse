using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Pulso;

internal record ProcessUse(int Id, string Name, double Cpu, long Memory)
{
    public override string ToString() => $"{Name} · PID {Id}";
}
internal record Sample(double Cpu, double Ram, double? Gpu, double UsedGb, double TotalGb, ProcessUse[] Processes);

internal sealed class Monitor : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct MemoryInfo
    {
        public uint Length, Load;
        public ulong Total, Available, PageTotal, PageAvailable, VirtualTotal, VirtualAvailable, ExtendedAvailable;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PdhItem
    {
        public IntPtr Name;
        public uint Status;
        public double Value;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GlobalMemoryStatusEx(ref MemoryInfo memory);
    [DllImport("kernel32.dll")]
    static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("psapi.dll", SetLastError = true)]
    static extern bool EmptyWorkingSet(IntPtr process);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhOpenQuery(string? source, IntPtr data, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr data, out IntPtr counter);
    [DllImport("pdh.dll")]
    static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint bytes, out uint count, IntPtr items);
    [DllImport("pdh.dll")]
    static extern uint PdhCloseQuery(IntPtr query);

    readonly IntPtr gpuQuery, gpuCounter;
    long priorIdle, priorTotal;
    readonly Stopwatch watch = Stopwatch.StartNew();
    double priorSeconds;
    Dictionary<int, (long Start, double Cpu)> priorProcesses = [];

    public Monitor()
    {
        if (PdhOpenQuery(null, IntPtr.Zero, out gpuQuery) == 0)
            PdhAddEnglishCounter(gpuQuery, @"\GPU Engine(*engtype_3D)\Utilization Percentage", IntPtr.Zero, out gpuCounter);
    }

    double? ReadGpu()
    {
        if (gpuCounter == IntPtr.Zero || PdhCollectQueryData(gpuQuery) != 0) return null;
        uint bytes = 0;
        const uint DoubleFormat = 0x00000200;
        PdhGetFormattedCounterArray(gpuCounter, DoubleFormat, ref bytes, out _, IntPtr.Zero);
        if (bytes == 0 || bytes > 16_000_000) return null;
        IntPtr buffer = Marshal.AllocHGlobal((int)bytes);
        try
        {
            if (PdhGetFormattedCounterArray(gpuCounter, DoubleFormat, ref bytes, out var count, buffer) != 0) return null;
            Dictionary<string, double> engines = [];
            for (int i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<PdhItem>(buffer + i * Marshal.SizeOf<PdhItem>());
                string name = Marshal.PtrToStringUni(item.Name) ?? "";
                int engine = name.IndexOf("_luid_", StringComparison.OrdinalIgnoreCase);
                if (item.Status > 1 || engine < 0 || !double.IsFinite(item.Value)) continue;
                var key = name[engine..];
                engines[key] = engines.GetValueOrDefault(key) + item.Value;
            }
            return engines.Count == 0 ? null : Math.Clamp(engines.Values.Max(), 0, 100);
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public Sample Read()
    {
        var memory = new MemoryInfo { Length = (uint)Marshal.SizeOf<MemoryInfo>() };
        GlobalMemoryStatusEx(ref memory);
        GetSystemTimes(out long idle, out long kernel, out long user);
        long total = kernel + user;
        double cpu = total > priorTotal && priorTotal != 0 ? 100d * (1d - (double)(idle - priorIdle) / (total - priorTotal)) : 0;
        (priorTotal, priorIdle) = (total, idle);
        double seconds = watch.Elapsed.TotalSeconds;
        var processes = new List<ProcessUse>();
        var next = new Dictionary<int, (long, double)>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    double time = process.TotalProcessorTime.TotalSeconds;
                    long start = process.StartTime.Ticks;
                    double usage = priorProcesses.TryGetValue(process.Id, out var prior) && prior.Start == start && seconds > priorSeconds
                        ? 100d * (time - prior.Cpu) / ((seconds - priorSeconds) * Environment.ProcessorCount) : 0;
                    next[process.Id] = (start, time);
                    processes.Add(new(process.Id, process.ProcessName, Math.Clamp(usage, 0, 100), process.WorkingSet64));
                }
                catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
            }
        }
        priorProcesses = next;
        priorSeconds = seconds;
        const double Gb = 1024d * 1024 * 1024;
        return new(Math.Clamp(cpu, 0, 100), memory.Load, ReadGpu(), (memory.Total - memory.Available) / Gb, memory.Total / Gb, processes.ToArray());
    }

    public static string Trim(IEnumerable<int> ids)
    {
        int changed = 0;
        long difference = 0;
        foreach (var id in ids.Distinct())
        {
            try
            {
                using var process = Process.GetProcessById(id);
                if (Catalog.Protected(process.ProcessName) || process.SessionId != Process.GetCurrentProcess().SessionId) continue;
                long previous = process.WorkingSet64;
                if (!EmptyWorkingSet(process.Handle)) continue;
                process.Refresh();
                difference += previous - process.WorkingSet64;
                changed++;
            }
            catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception or ArgumentException) { }
        }
        return $"{changed} processo(s) atendido(s) · {Math.Max(0, difference) / 1048576d:N1} MiB liberados naquele instante.";
    }

    public void Dispose()
    {
        if (gpuQuery != IntPtr.Zero) PdhCloseQuery(gpuQuery);
    }
}

internal record GameReport(string Game, DateTime Date, double Minutes, double Cpu, double Ram, double? Gpu,
    double? Fps, double? Frame95, double? ClickLatency, string Assessment, string? Mode = null);

internal sealed class GameSession : IDisposable
{
    public Process Game { get; }
    public string Name { get; }
    public readonly DateTime Start = DateTime.Now;
    readonly List<Sample> samples = [];
    readonly string path = Path.Combine(Journal.Data, $"frames-{Guid.NewGuid():N}.csv");
    readonly string session = "Pulso-" + Guid.NewGuid().ToString("N");
    Process? capture;
    readonly string captureStatus;
    public string CaptureStatus => capture is { HasExited: true } && capture.ExitCode != 0
        ? capture.ExitCode == 6
            ? "Captura bloqueada. Abra o Pulso em Modo administrador ou use uma conta do grupo Performance Log Users."
            : $"Captura de quadros encerrada com código {capture.ExitCode}."
        : captureStatus;
    public bool Active { get { try { return !Game.HasExited; } catch (InvalidOperationException) { return false; } } }

    public string Mode { get; }
    public GameSession(Process game, bool record, string mode = "profile")
    {
        Game = game;
        Mode = mode;
        Name = game.ProcessName;
        string tool = ToolPath;
        if (!record || !File.Exists(tool))
        {
            captureStatus = record ? "PresentMon indisponível." : "Captura de quadros desativada.";
            return;
        }
        try
        {
            capture = Launch(tool, "--process_id", game.Id.ToString(CultureInfo.InvariantCulture), "--output_file", path,
                "--session_name", session, "--terminate_on_proc_exit", "--no_console_stats", "--v2_metrics");
            captureStatus = "Captura de quadros solicitada.";
        }
        catch (Exception error) { captureStatus = error.Message; }
    }

    static string ToolPath => Path.Combine(AppContext.BaseDirectory, "PresentMon.exe");
    static Process? Launch(string tool, params string[] args)
    {
        var info = new ProcessStartInfo(tool) { UseShellExecute = false, CreateNoWindow = true };
        foreach (string arg in args) info.ArgumentList.Add(arg);
        return Process.Start(info);
    }

    public void Add(Sample sample)
    {
        samples.Add(sample with { Processes = [] });
    }

    void StopCapture()
    {
        if (capture is null) return;
        if (!capture.HasExited && !capture.WaitForExit(1200))
        {
            using var stop = Launch(ToolPath, "--session_name", session, "--terminate_existing_session");
            stop?.WaitForExit(2000);
            if (!capture.WaitForExit(2000)) capture.Kill();
        }
        capture.Dispose();
        capture = null;
    }

    public GameReport? Finish()
    {
        StopCapture();
        if (samples.Count == 0) return null;
        var minutes = (DateTime.Now - Start).TotalMinutes;
        if (minutes < 1) return null;
        var (fps, p95, latency) = ReadFrames(path);
        var gpuSamples = samples.Where(sample => sample.Gpu.HasValue).Select(sample => sample.Gpu!.Value).ToArray();
        double? gpu = gpuSamples.Length == 0 ? null : gpuSamples.Average();
        var ram = samples.Average(sample => sample.Ram);
        var cpu = samples.Average(sample => sample.Cpu);
        string assessment = gpu >= 92 ? "Saturação provável da GPU 3D" : ram >= 90 ? "Pressão provável de memória"
            : cpu >= 88 ? "Saturação provável da CPU" : "Amostras do sistema sem saturação média evidente";
        return new(Name, Start, minutes, cpu, ram, gpu, fps, p95, latency, assessment, Mode);
    }

    internal static (double? Fps, double? P95, double? Latency) ReadFrames(string file)
    {
        if (!File.Exists(file)) return (null, null, null);
        using var reader = new StreamReader(file);
        string[] columns = reader.ReadLine()?.Split(',') ?? [];
        int index = Array.FindIndex(columns, key => key.Equals("DisplayedTime", StringComparison.OrdinalIgnoreCase));
        int chainIndex = Array.FindIndex(columns, key => key.Equals("SwapChainAddress", StringComparison.OrdinalIgnoreCase));
        int clickIndex = Array.FindIndex(columns, key => key.Equals("ClickToPhotonLatency", StringComparison.OrdinalIgnoreCase));
        if (index < 0) return (null, null, null);
        var chains = new Dictionary<string, (List<double> Frames, List<double> Clicks)>();
        while (reader.ReadLine() is { } line)
        {
            var values = line.Split(',');
            if (index >= values.Length || !Number(values[index], out double frame)) continue;
            string chain = chainIndex >= 0 && chainIndex < values.Length ? values[chainIndex] : "";
            if (!chains.TryGetValue(chain, out var metrics)) chains[chain] = metrics = ([], []);
            if (metrics.Frames.Count >= 1_000_000) continue;
            metrics.Frames.Add(frame);
            if (clickIndex >= 0 && clickIndex < values.Length && Number(values[clickIndex], out double clicks)) metrics.Clicks.Add(clicks);
        }
        if (chains.Count == 0) return (null, null, null);
        var main = chains.Values.MaxBy(metrics => metrics.Frames.Count);
        main.Frames.Sort();
        return (1000 / main.Frames.Average(), main.Frames[(int)Math.Ceiling(main.Frames.Count * .95) - 1],
            main.Clicks.Count == 0 ? null : main.Clicks.Average());
    }

    static bool Number(string field, out double number) => double.TryParse(field, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
        && double.IsFinite(number) && number > 0;

    public void Dispose()
    {
        try { StopCapture(); }
        finally
        {
            Game.Dispose();
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
