using Microsoft.Win32;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Pulso;

internal record Change(string Type, string Name, string Location, string Value, string Kind = "", bool Machine = false);
internal record Saved(Change Change, string? Value, string Kind);
internal record Operation(string Id, string Name, List<Saved> Entries);
internal record Tweak(string Id, string Name, string Description, Change[] Changes, bool Boost = false, bool Advanced = false);

internal sealed class Journal
{
    public static string Data { get; private set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pulso.Windows");
    public static void UseVerificationDirectory(string directory) => Data = Path.GetFullPath(directory);
    readonly string file;
    readonly List<Operation> operations;
    public Journal(string? directory = null)
    {
        directory ??= Data;
        Directory.CreateDirectory(directory);
        file = Path.Combine(directory, "alteracoes.json");
        operations = File.Exists(file) ? JsonSerializer.Deserialize<List<Operation>>(File.ReadAllText(file))
            ?? throw new InvalidDataException("O histórico está ilegível.") : [];
    }

    public IReadOnlyList<Operation> Entries => operations;
    public bool Has(string id) => operations.Any(entry => entry.Id == id);

    void Store()
    {
        string temp = file + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, operations, new JsonSerializerOptions { WriteIndented = true });
            stream.Flush(true);
        }
        File.Move(temp, file, true);
    }

    public int Apply(string id, string title, IEnumerable<Change> changes)
    {
        if (Has(id)) return 0;
        var active = operations.SelectMany(item => item.Entries).Select(item => WindowsOps.Key(item.Change))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var eligible = changes.DistinctBy(WindowsOps.Key).Where(change => !active.Contains(WindowsOps.Key(change))).ToArray();
        if (eligible.Any(change => change.Machine)) WindowsOps.RequireAdmin();
        var entries = eligible.Select(WindowsOps.Read).Where(item => item.Kind != "unavailable" && !WindowsOps.Matches(item)).ToList();
        if (entries.Count == 0) return 0;
        var operation = new Operation(id, title, []);
        operations.Add(operation);
        try
        {
            foreach (var entry in entries)
            {
                operation.Entries.Add(entry);
                Store();
                WindowsOps.Write(entry.Change, entry.Change.Value, entry.Change.Kind);
            }
        }
        catch (Exception applyError)
        {
            try { Undo(id); }
            catch (Exception undoError) { throw new InvalidOperationException($"{applyError.Message} A reversão ficou pendente. {undoError.Message}"); }
            throw;
        }
        return entries.Count;
    }

    public void Undo(string id)
    {
        UndoEntries(id, _ => true);
    }

    public void UndoMatching(string id, IEnumerable<Change> changes)
    {
        var keys = changes.Select(WindowsOps.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        UndoEntries(id, saved => keys.Contains(WindowsOps.Key(saved.Change)));
    }

    void UndoEntries(string id, Func<Saved, bool> select)
    {
        var operation = operations.LastOrDefault(item => item.Id == id);
        if (operation is null) return;
        var errors = new List<string>();
        for (int i = operation.Entries.Count - 1; i >= 0; i--)
        {
            var entry = operation.Entries[i];
            if (!select(entry)) continue;
            try { WindowsOps.Write(entry.Change, entry.Value, entry.Kind); }
            catch (Exception error)
            {
                errors.Add($"{entry.Change.Name} · {error.Message}");
                continue;
            }
            operation.Entries.RemoveAt(i);
            Store();
        }
        if (operation.Entries.Count == 0)
        {
            operations.Remove(operation);
            Store();
        }
        if (errors.Count != 0) throw new InvalidOperationException(string.Join(Environment.NewLine, errors));
    }

    public int Reapply(string id)
    {
        var operation = operations.Single(item => item.Id == id);
        var changes = operation.Entries.Select(item => item.Change).ToArray();
        if (changes.Any(change => change.Machine)) WindowsOps.RequireAdmin();
        int count = 0;
        foreach (var change in changes)
        {
            var now = WindowsOps.Read(change);
            bool matches = change.Type == "power" ? now.Value == change.Value : WindowsOps.Matches(now);
            if (now.Kind == "unavailable" || matches) continue;
            WindowsOps.Write(change, change.Value, change.Kind);
            count++;
        }
        return count;
    }

    public void UndoAll()
    {
        var errors = new List<string>();
        foreach (var entry in operations.ToArray().Reverse())
        {
            try { Undo(entry.Id); }
            catch (Exception error) { errors.Add($"{entry.Name} · {error.Message}"); }
        }
        if (errors.Count != 0) throw new InvalidOperationException(string.Join(Environment.NewLine, errors));
    }
}

internal static partial class WindowsOps
{
    public static bool Admin => new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    public static void RequireAdmin()
    {
        if (!Admin) throw new InvalidOperationException("Use o botão Administrador no topo e autorize a elevação do Windows.");
    }

    public static string Run(string executable, params string[] args)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, executable))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage),
            StandardErrorEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage)
        };
        foreach (string arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Falha ao iniciar " + executable);
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(25000))
        {
            process.Kill(true);
            throw new TimeoutException(executable + " excedeu o tempo de espera.");
        }
        if (process.ExitCode != 0)
        {
            string details = (error.GetAwaiter().GetResult() + " " + output.GetAwaiter().GetResult()).Trim();
            throw new InvalidOperationException(details.Length == 0 ? $"{executable} retornou {process.ExitCode}." : details);
        }
        return output.GetAwaiter().GetResult().Trim();
    }

    public static string PowerShell(string command, int timeoutMs = 90000)
    {
        string code = "$ErrorActionPreference='Stop';[Console]::OutputEncoding=[Text.Encoding]::UTF8;" + command;
        string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(code));
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var arg in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand", encoded }) info.ArgumentList.Add(arg);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Falha ao iniciar PowerShell.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(timeoutMs))
        {
            process.Kill(true);
            throw new TimeoutException("O comando do Windows excedeu o tempo de espera.");
        }
        if (process.ExitCode != 0)
            throw new InvalidOperationException(Regex.Replace(error.GetAwaiter().GetResult(), "<[^>]+>", " ").Trim());
        return output.GetAwaiter().GetResult().Trim();
    }

    public static string Key(Change change) => $"{change.Type}|{change.Machine}|{change.Location}|{change.Name}";
    public static bool Matches(Saved entry) => entry.Kind == entry.Change.Kind &&
        (entry.Value == entry.Change.Value || (entry.Change.Type == "ntfs-access" && entry.Change.Value == "1" && entry.Value == "3"))
        || entry is { Change.Type: "service", Kind: "service-start" } && entry.Value?.Split(':')[0] == entry.Change.Value
        || entry.Change.Type == "power" && entry.Change.Kind == "select" && string.Equals(entry.Value, entry.Change.Value, StringComparison.OrdinalIgnoreCase);
    public static string Quote(string input) => "'" + input.Replace("'", "''") + "'";
    static RegistryKey Hive(Change change) => change.Machine ? Registry.LocalMachine : Registry.CurrentUser;
    static string ActivePlan() => Regex.Match(Run("powercfg.exe", "/getactivescheme"), @"[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}", RegexOptions.IgnoreCase).Value is { Length: > 0 } id
        ? id : throw new InvalidOperationException("O Windows não informou o plano ativo.");
    const string Performance = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    public static Change Power() => new("power", "Plano de energia", "", Guid.NewGuid().ToString(), "copy", true);
    public static Change BalancedPower() => new("power", "Plano de energia", "", "381b4222-f694-41f0-9685-ff5bb260df2e", "select", true);
    public static Change BatterySaver() => new("power", "Plano de energia", "", "a1841308-3541-4fab-bc81-f71556f20b4a", "select", true);
    public static Change Gpu(string executable)
    {
        const string path = @"Software\Microsoft\DirectX\UserGpuPreferences";
        using var key = Registry.CurrentUser.OpenSubKey(path);
        string previous = key?.GetValue(executable) as string ?? "";
        string[] settings = previous.Split(';', StringSplitOptions.RemoveEmptyEntries);
        var preserved = settings.Where(setting => !setting.StartsWith("GpuPreference=", StringComparison.OrdinalIgnoreCase));
        return Reg(path, executable, string.Join(";", preserved.Append("GpuPreference=2")) + ";", "String");
    }
    public static Change Reg(string path, string name, string value, string kind = "DWord", bool machine = false) =>
        new("registry", name, path, kind == "String" ? JsonSerializer.Serialize(value) : value, kind, machine);

    public static Saved Read(Change change)
    {
        switch (change.Type)
        {
            case "service":
                return ReadService(change);
            case "session-service":
                return ReadSessionService(change);
            case "registry":
                using (var key = Hive(change).OpenSubKey(change.Location))
                {
                    var value = key?.GetValue(change.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (value is null) return new(change, null, "");
                    return new(change, JsonSerializer.Serialize(value), key!.GetValueKind(change.Name).ToString());
                }
            case "power":
                return new(change, ActivePlan(), "original");
            case "priority":
                using (var process = MatchingProcess(change) ?? throw new InvalidOperationException("O processo saiu."))
                    return new(change, process.PriorityClass.ToString(), "priority");
            case "dns":
                using (var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\{change.Location}"))
                {
                    if (key is null) return new(change, null, "unavailable");
                    string stored = key.GetValue("NameServer")?.ToString() ?? "";
                    string[] servers = stored.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries);
                    if (servers.Any(server => !IPAddress.TryParse(server, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork))
                        throw new InvalidOperationException("O DNS IPv4 anterior tem um formato que não pode ser restaurado.");
                    return new(change, string.Join(",", servers), "dns");
                }
            case "task":
                string state = PowerShell($"$t=Get-ScheduledTask -TaskPath {Quote(change.Location)} -TaskName {Quote(change.Name)} -ErrorAction SilentlyContinue;if($null -ne $t){{if($t.Settings.Enabled){{'enabled'}}else{{'disabled'}}}}");
                return new(change, state, state.Length == 0 ? "unavailable" : "task");
            case "nvidia":
                return Nvidia.Read(change);
            case "hibernate":
            case "wireless-display":
            case "ntfs-access":
                return ReadAdvanced(change);
            default:
                throw new InvalidOperationException("Tipo de alteração desconhecido.");
        }
    }

    public static void Write(Change change, string? value, string kind)
    {
        if (change.Machine) RequireAdmin();
        switch (change.Type)
        {
            case "service":
                WriteService(change, value ?? throw new InvalidOperationException("A inicialização anterior do serviço não foi registrada."), kind);
                break;
            case "session-service":
                WriteSessionService(change, value);
                break;
            case "registry":
                using (var key = value is null ? Hive(change).OpenSubKey(change.Location, true) : Hive(change).CreateSubKey(change.Location))
                {
                    if (value is null) { key?.DeleteValue(change.Name, false); return; }
                    var type = Enum.Parse<RegistryValueKind>(kind);
                    object data = type switch
                    {
                        RegistryValueKind.DWord => JsonSerializer.Deserialize<int>(value),
                        RegistryValueKind.QWord => JsonSerializer.Deserialize<long>(value),
                        RegistryValueKind.Binary or RegistryValueKind.None => JsonSerializer.Deserialize<byte[]>(value)!,
                        RegistryValueKind.MultiString => JsonSerializer.Deserialize<string[]>(value)!,
                        _ => JsonSerializer.Deserialize<string>(value)!
                    };
                    key!.SetValue(change.Name, data, type);
                }
                break;
            case "power":
                if (kind == "copy")
                {
                    if (!Run("powercfg.exe", "/list").Contains(value!, StringComparison.OrdinalIgnoreCase))
                        Run("powercfg.exe", "/duplicatescheme", Performance, value!);
                    Run("powercfg.exe", "/changename", value!, "Pulso · Alto desempenho");
                    Run("powercfg.exe", "/setactive", value!);
                }
                else
                {
                    Run("powercfg.exe", "/setactive", value!);
                    if (change.Kind == "copy" && Run("powercfg.exe", "/list").Contains(change.Value, StringComparison.OrdinalIgnoreCase))
                        Run("powercfg.exe", "/delete", change.Value);
                }
                break;
            case "priority":
                using (var process = MatchingProcess(change))
                    if (process is not null) process.PriorityClass = Enum.Parse<ProcessPriorityClass>(value!);
                break;
            case "dns":
                var adapter = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(nic => nic.Id.Equals(change.Location, StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidOperationException("O adaptador de rede original está indisponível.");
                var index = adapter.GetIPProperties().GetIPv4Properties()?.Index
                    ?? throw new InvalidOperationException("O adaptador não tem IPv4.");
                string name = "name=" + index;
                var servers = (value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
                if (servers.Length == 0)
                    Run("netsh.exe", "interface", "ipv4", "set", "dnsservers", name, "source=dhcp");
                else
                {
                    Run("netsh.exe", "interface", "ipv4", "set", "dnsservers", name, "source=static", "address=" + servers[0], "validate=no");
                    for (int i = 1; i < servers.Length; i++)
                        Run("netsh.exe", "interface", "ipv4", "add", "dnsservers", name, "address=" + servers[i], $"index={i + 1}", "validate=no");
                }
                break;
            case "task":
                string command = value == "enabled" ? "Enable-ScheduledTask" : "Disable-ScheduledTask";
                PowerShell($"{command} -TaskPath {Quote(change.Location)} -TaskName {Quote(change.Name)} | Out-Null");
                break;
            case "nvidia":
                Nvidia.Write(change, value);
                break;
            case "hibernate":
            case "wireless-display":
            case "ntfs-access":
                WriteAdvanced(change, value ?? throw new InvalidOperationException("A configuração anterior não foi registrada."));
                break;
        }
    }

    static Process? MatchingProcess(Change change)
    {
        Process? process = null;
        try
        {
            process = Process.GetProcessById(int.Parse(change.Location, CultureInfo.InvariantCulture));
            if (process.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture) == change.Name) return process;
        }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
        process?.Dispose();
        return null;
    }

    public static Change Priority(Process process, ProcessPriorityClass priority) => new("priority",
        process.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture),
        process.Id.ToString(CultureInfo.InvariantCulture), priority.ToString(), "priority");
}
