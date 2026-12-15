using Microsoft.Win32;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;

namespace Pulso;

public partial class MainWindow
{
    TextBlock? overviewPing, overviewDns, overviewHardware, overviewUsage;
    PercentMetric? overviewDisk;
    string? hardwareLine;
    double? diskPercentage;
    long? gatewayLatency;
    string? activeDns;
    DateTime overviewRefreshAt;
    bool overviewLoading;

    void BuildOverview()
    {
        int tracked = journal.Entries.Where(operation => !IsGameOperation(operation.Id)).Sum(operation => operation.Entries.Count);
        var hero = Section("Estado do computador", "", Pale);
        var split = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        split.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        split.ColumnDefinitions.Add(new() { Width = new GridLength(1.35, GridUnitType.Star) });
        var left = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        left.Children.Add(Text(tracked.ToString(), 41, Accent, true));
        left.Children.Add(Text(tracked == 1 ? "alteração com histórico" : "alterações com histórico", 14, null, true));
        left.Children.Add(Text("O painel contabiliza as alterações feitas pelo Pulso que podem ser restauradas.", 13, Secondary));
        left.Children.Add(Row(ButtonFor("Abrir histórico", () => Navigate("undo"))));
        split.Children.Add(left);
        var facts = new StackPanel();
        void Fact(string label, string value, out TextBlock detail)
        {
            var content = new StackPanel();
            content.Children.Add(Text(label, 13, null, true));
            detail = Text(value, 12, Secondary);
            content.Children.Add(detail);
            var box = Box(content, Surface);
            box.Padding = new Thickness(11, 7, 11, 7);
            box.Margin = new Thickness(0, 0, 0, 6);
            facts.Children.Add(box);
        }
        Fact("Uso agora", "Aguardando amostras…", out var usage);
        Fact("DNS do adaptador", "Carregando…", out var dns);
        Fact("Hardware", "Consultando o Windows…", out var hardware);
        (overviewUsage, overviewDns, overviewHardware) = (usage, dns, hardware);
        Fact("Estimativa de FPS do último jogo", LastGameEstimate(), out _);
        Grid.SetColumn(facts, 1);
        split.Children.Add(facts);
        hero.Children.Add(split);

        var actions = Section("Ações rápidas");
        actions.Children.Add(Row(ButtonFor("Diagnosticar no PC Boost", () => Navigate("boost"), true),
            ButtonFor("Limpar temporários", () => Navigate("clean")),
            ButtonFor("Testar DNS", () => Navigate("network")),
            ButtonFor("Preparar modo de jogo", () => Navigate("game")),
            ButtonFor("Abrir perfis", () => Navigate("profiles"))));
        var monitorCaption = Text("Monitoramento ao vivo", 18, null, true);
        monitorCaption.Margin = new Thickness(0, 4, 0, 10);
        Page.Children.Add(monitorCaption);
        _ = RefreshOverview();
    }

    string LastGameEstimate()
    {
        string last = preferences.LastGame.Length > 0 ? preferences.LastGame : reports.FirstOrDefault()?.Game ?? "";
        if (last.Length == 0) return L.T("Nenhum jogo registrado ainda. Abra o Modo de jogo para iniciar uma sessão.");
        string name = DisplayGame(last);
        var comparison = GameComparison.Estimate(last, reports);
        if (comparison is not null)
            return L.T($"{name} · cerca de {comparison.Estimated:N0} FPS com perfil. Referência: {comparison.Reference:N0} FPS. Diferença observada: {comparison.Difference:+0.0;-0.0;0.0}%.");
        var previous = reports.OrderByDescending(report => report.Date).FirstOrDefault(report =>
            report.Game.Equals(last, StringComparison.OrdinalIgnoreCase) && report.Fps is > 0);
        return previous?.Fps is double fps
            ? L.T($"{name} · última medição: {fps:N0} FPS. Falta uma medição comparável com ou sem perfil.")
            : L.T($"{name} · sem FPS medido. Registre uma referência e uma sessão com perfil no Modo de jogo.");
    }

    async Task RefreshOverview()
    {
        if (overviewLoading || DateTime.Now < overviewRefreshAt) return;
        overviewLoading = true;
        overviewRefreshAt = DateTime.Now.AddSeconds(9);
        try
        {
            var snapshot = await Task.Run(ReadDriveAndNetwork);
            diskPercentage = snapshot.Disk;
            activeDns = snapshot.Dns;
            gatewayLatency = snapshot.Latency;
            if (hardwareLine is null)
            {
                hardwareLine = await Task.Run(() =>
                {
                    using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                    string cpu = key?.GetValue("ProcessorNameString")?.ToString()?.Trim() ?? $"{Environment.ProcessorCount} processadores lógicos";
                    var gpu = WindowsOps.PowerShell("(Get-CimInstance Win32_VideoController | Select-Object -First 1).Name", 8000);
                    return gpu.Length == 0 ? cpu : $"{cpu} · {gpu}";
                });
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NetworkInformationException
            or InvalidOperationException or TimeoutException or PingException or System.ComponentModel.Win32Exception)
        {
            hardwareLine ??= "Abra Hardware e BIOS para consultar o inventário.";
        }
        finally
        {
            overviewLoading = false;
            UpdateOverview();
        }
    }

    static async Task<(double? Disk, string? Dns, long? Latency)> ReadDriveAndNetwork()
    {
        var root = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        var drive = root is null ? null : new DriveInfo(root);
        double? disk = drive is { IsReady: true, TotalSize: > 0 } ? 100d * (drive.TotalSize - drive.AvailableFreeSpace) / drive.TotalSize : null;
        var candidates = NetworkInterface.GetAllNetworkInterfaces()
            .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up && adapter.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .OrderByDescending(adapter => adapter.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet)
            .Select(adapter => adapter.GetIPProperties());
        var network = candidates.Select(properties => (properties, gateway: properties.GatewayAddresses.Select(item => item.Address)
            .FirstOrDefault(address => address.AddressFamily == AddressFamily.InterNetwork && !address.Equals(IPAddress.Any))))
            .FirstOrDefault(item => item.gateway is not null);
        if (network.gateway is null) return (disk, null, null);
        string dns = string.Join(" · ", network.properties.DnsAddresses.Where(address => address.AddressFamily == AddressFamily.InterNetwork).Take(2));
        using var ping = new Ping();
        try
        {
            var result = await ping.SendPingAsync(network.gateway, 650);
            return (disk, dns, result.Status == IPStatus.Success ? result.RoundtripTime : null);
        }
        catch (PingException) { return (disk, dns, null); }
    }

    void UpdateOverview()
    {
        if (overviewPing is not null) overviewPing.Text = gatewayLatency is long ms ? $"{ms} ms" : "—";
        overviewDisk?.Set(diskPercentage, true);
        if (overviewDns is not null) overviewDns.Text = L.T(string.IsNullOrWhiteSpace(activeDns) ? "DNS IPv4 ativo indisponível." : activeDns);
        if (overviewHardware is not null)
        {
            string ram = latest is { TotalGb: > 0 } sample ? $" · {sample.TotalGb:N0} GiB de RAM" : "";
            overviewHardware.Text = L.T(hardwareLine ?? "Consultando o Windows…") + ram;
        }
        if (overviewUsage is not null && latest is { } now)
        {
            var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
            overviewUsage.Text = L.T($"CPU {now.Cpu:N0}% · RAM {now.Ram:N0}% · ligado há {uptime.TotalHours:N0} h");
        }
    }
}
