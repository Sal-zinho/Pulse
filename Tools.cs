using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;

namespace Pulso;

internal record DnsProvider(string Name, string Primary, string Secondary)
{
    public override string ToString() => $"{Name} · {Primary} / {Secondary}";
}
internal record Adapter(string Name, string Id)
{
    public override string ToString() => Name;
}

internal static class DnsTool
{
    public static readonly DnsProvider[] Providers =
    [
        new("Cloudflare", "1.1.1.1", "1.0.0.1"), new("Google", "8.8.8.8", "8.8.4.4"),
        new("Quad9", "9.9.9.9", "149.112.112.112"), new("OpenDNS", "208.67.222.222", "208.67.220.220"),
        new("AdGuard", "94.140.14.14", "94.140.15.15"), new("Control D", "76.76.2.0", "76.76.10.0"),
        new("CleanBrowsing", "185.228.168.9", "185.228.169.9"), new("Verisign", "64.6.64.6", "64.6.65.6"),
        new("DNS.WATCH", "84.200.69.80", "84.200.70.40"), new("Alternate DNS", "76.76.19.19", "76.223.122.150")
    ];

    public static Adapter[] Adapters() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(nic => nic.OperationalStatus == OperationalStatus.Up && nic.NetworkInterfaceType != NetworkInterfaceType.Loopback
            && nic.Supports(NetworkInterfaceComponent.IPv4))
        .Select(nic => new Adapter(nic.Name, nic.Id)).ToArray();

    public static async Task<(DnsProvider Provider, double? Ms, int Responses)[]> Benchmark()
    {
        var tests = Providers.Select(async provider =>
        {
            var servers = new[] { provider.Primary, provider.Secondary };
            var values = new List<double>();
            foreach (string server in servers)
                foreach (string host in new[] { "example.com", "iana.org" })
                    if (await Query(server, host) is double ms) values.Add(ms);
            values.Sort();
            return (provider, values.Count == 0 ? (double?)null : (values[(values.Count - 1) / 2] + values[values.Count / 2]) / 2, values.Count);
        });
        return (await Task.WhenAll(tests)).OrderBy(result => result.Item2 ?? double.MaxValue).ToArray();
    }

    static async Task<double?> Query(string server, string hostname)
    {
        byte[] id = RandomNumberGenerator.GetBytes(2);
        List<byte> packet = [id[0], id[1], 1, 0, 0, 1, 0, 0, 0, 0, 0, 0];
        foreach (var label in hostname.Split('.'))
        {
            packet.Add((byte)label.Length);
            packet.AddRange(System.Text.Encoding.ASCII.GetBytes(label));
        }
        packet.AddRange([0, 0, 1, 0, 1]);
        using var client = new UdpClient(AddressFamily.InterNetwork);
        using var timeout = new CancellationTokenSource(1250);
        try
        {
            client.Connect(IPAddress.Parse(server), 53);
            var watch = Stopwatch.StartNew();
            await client.SendAsync(packet.ToArray(), timeout.Token);
            var response = (await client.ReceiveAsync(timeout.Token)).Buffer;
            return response.Length >= 12 && response[0] == id[0] && response[1] == id[1] && (response[2] & 128) != 0
                && (response[3] & 15) == 0 && (response[6] != 0 || response[7] != 0) ? watch.Elapsed.TotalMilliseconds : null;
        }
        catch (Exception error) when (error is SocketException or OperationCanceledException) { return null; }
    }

    public static Change Select(Adapter adapter, DnsProvider provider) =>
        new("dns", "DNS IPv4", adapter.Id, $"{provider.Primary},{provider.Secondary}", "dns", true);
}

internal record Quarantined(string Source, string Destination);
internal sealed class Cleaner(string data, string? tempDirectory = null)
{
    readonly string bin = Path.Combine(data, "quarentena");
    readonly string manifest = Path.Combine(data, "quarentena.json");
    readonly string temp = Path.GetFullPath(tempDirectory ?? Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

    List<Quarantined> Read() => File.Exists(manifest)
        ? JsonSerializer.Deserialize<List<Quarantined>>(File.ReadAllText(manifest)) ?? throw new InvalidDataException("Histórico de limpeza ilegível.") : [];
    void Save(List<Quarantined> entries)
    {
        File.WriteAllText(manifest + ".tmp", JsonSerializer.Serialize(entries));
        File.Move(manifest + ".tmp", manifest, true);
    }

    bool IsSafe(string directory) =>
        directory.StartsWith(temp, StringComparison.OrdinalIgnoreCase)
        && (File.GetAttributes(temp) & FileAttributes.ReparsePoint) == 0;

    public FileInfo[] Scan()
    {
        if (WindowsOps.Admin && !temp.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\\", StringComparison.OrdinalIgnoreCase))
            return [];
        if (!IsSafe(temp)) return [];
        DateTime cutoff = DateTime.UtcNow.AddDays(-7);
        return new DirectoryInfo(temp).EnumerateFiles("*", new EnumerationOptions
            {
                RecurseSubdirectories = false,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System | FileAttributes.ReadOnly
            })
            .Where(file => file.LastWriteTimeUtc < cutoff && file.Extension is ".tmp" or ".temp")
            .Take(2000).ToArray();
    }

    public (int Files, long Bytes) Quarantine()
    {
        Directory.CreateDirectory(bin);
        if ((File.GetAttributes(bin) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("A pasta de quarentena foi redirecionada.");
        var entries = Read();
        int count = 0;
        long bytes = 0;
        foreach (var file in Scan())
        {
            var item = new Quarantined(file.FullName, Path.Combine(bin, Guid.NewGuid().ToString("N")));
            long length = file.Length;
            entries.Add(item);
            Save(entries);
            try { File.Move(item.Source, item.Destination); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                entries.RemoveAt(entries.Count - 1);
                Save(entries);
                continue;
            }
            count++;
            bytes += length;
        }
        return (count, bytes);
    }

    public int Restore()
    {
        var entries = Read();
        int restored = 0;
        foreach (var item in entries.ToArray())
        {
            if (!IsSafe(item.Source) || !string.Equals(Path.GetDirectoryName(item.Source)?.TrimEnd('\\'), temp.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
                || !string.Equals(Path.GetDirectoryName(item.Destination), bin, StringComparison.OrdinalIgnoreCase))
                throw new IOException("O histórico de limpeza contém um caminho inválido.");
            if (!File.Exists(item.Destination))
            {
                entries.Remove(item);
                Save(entries);
                continue;
            }
            if (File.Exists(item.Source)) continue;
            File.Move(item.Destination, item.Source);
            entries.Remove(item);
            Save(entries);
            restored++;
        }
        return restored;
    }

    public int Purge()
    {
        var entries = Read();
        if (Directory.Exists(bin) && (File.GetAttributes(bin) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("A pasta de quarentena foi redirecionada.");
        int deleted = 0;
        foreach (var item in entries.ToArray())
        {
            if (!string.Equals(Path.GetDirectoryName(item.Destination), bin, StringComparison.OrdinalIgnoreCase)
                || !Guid.TryParseExact(Path.GetFileName(item.Destination), "N", out _))
                throw new IOException("O histórico de limpeza contém um caminho inválido.");
            if (File.Exists(item.Destination))
            {
                File.Delete(item.Destination);
                deleted++;
            }
            entries.Remove(item);
            Save(entries);
        }
        return deleted;
    }
    public int Count => Read().Count;
}

internal record AppMatch(string Title, string Path);
internal static class Apps
{
    public static AppMatch[] Scan()
    {
        var known = Catalog.Apps.ToDictionary(item => item.Executable, item => item.Label, StringComparer.OrdinalIgnoreCase);
        var results = new List<AppMatch>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (known.TryGetValue(process.ProcessName + ".exe", out var name) && process.MainModule?.FileName is string path)
                        results.Add(new(name, path));
                }
                catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException) { }
            }
        }
        foreach (RegistryKey root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            foreach (string prefix in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\App Paths\" })
            {
                foreach (var (exe, name) in known)
                {
                    using var key = root.OpenSubKey(prefix + exe);
                    if (key?.GetValue(null) is string path && File.Exists(path.Trim('"')))
                        results.Add(new(name, path.Trim('"')));
                }
            }
        }
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) }.Where(root => !string.IsNullOrWhiteSpace(root)).Distinct())
        {
            foreach (var relative in new[] { @"Google\Chrome\Application\chrome.exe", @"Microsoft\Edge\Application\msedge.exe", @"Mozilla Firefox\firefox.exe",
                @"BraveSoftware\Brave-Browser\Application\brave.exe", @"Programs\Opera\opera.exe", @"Vivaldi\Application\vivaldi.exe",
                @"obs-studio\bin\64bit\obs64.exe", @"VideoLAN\VLC\vlc.exe", @"Programs\Zoom\bin\zoom.exe", @"NVIDIA Corporation\Control Panel Client\nvcplui.exe" })
            {
                string path = Path.Combine(root, relative);
                if (File.Exists(path)) results.Add(new(known[Path.GetFileName(path)], path));
            }
        }
        return results.DistinctBy(match => match.Path.ToUpperInvariant()).OrderBy(match => match.Title).ToArray();
    }
}

internal sealed class Preferences
{
    static string PathName => Path.Combine(Journal.Data, "preferencias.json");
    public bool AutoClean { get; set; }
    public int CleanMinutes { get; set; } = 60;
    public bool DetectGame { get; set; }
    public bool RecordFrames { get; set; } = true;
    public bool GamePower { get; set; }
    public bool GameQuiet { get; set; }
    public bool GameInput { get; set; }
    public bool GameTrim { get; set; }
    public string Language { get; set; } = "pt-BR";
    public bool LightTheme { get; set; }
    public List<string> Games { get; set; } = [];
    public List<string> Background { get; set; } = [];
    public string LastGame { get; set; } = "";
    public Dictionary<string, GameProfile> GameProfiles { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public static Preferences Load() => File.Exists(PathName)
        ? JsonSerializer.Deserialize<Preferences>(File.ReadAllText(PathName)) ?? new() : new();
    public void Save()
    {
        File.WriteAllText(PathName + ".tmp", JsonSerializer.Serialize(this));
        File.Move(PathName + ".tmp", PathName, true);
    }
}
