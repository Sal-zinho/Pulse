using Microsoft.Win32;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Controls;

namespace Pulso;

internal record GameProfile(bool Priority, bool Power, bool Quiet, bool Trim, bool Capture,
    string[] Background, string[] CloseApps, string[] Services);

internal record FpsComparison(double Reference, double Estimated, int OptimizedRuns, double Difference);

internal static class GameComparison
{
    public static FpsComparison? Estimate(string game, IEnumerable<GameReport> reports)
    {
        var matching = reports.Where(report => string.Equals(report.Game, game, StringComparison.OrdinalIgnoreCase) &&
                report.Fps is double fps && double.IsFinite(fps) && fps > 0 && report.Minutes >= 1)
            .OrderByDescending(report => report.Date).ToArray();
        var baseline = matching.FirstOrDefault(report => report.Mode == "reference");
        if (baseline?.Fps is not double reference) return null;
        var measured = matching.Where(report => report.Mode == "profile").Take(3).Select(report => report.Fps!.Value).ToArray();
        if (measured.Length == 0) return null;
        double estimated = measured.Average();
        return new(reference, estimated, measured.Length, 100 * (estimated / reference - 1));
    }
}

public partial class MainWindow
{
    readonly HashSet<int> dismissedGames = [];
    string? selectedGameProfile;
    [DllImport("user32.dll")]
    static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    static readonly HashSet<string> Competitive = new(StringComparer.OrdinalIgnoreCase)
        { "cs2", "VALORANT-Win64-Shipping", "FortniteClient-Win64-Shipping", "r5apex", "r5apex_dx12", "League of Legends", "Overwatch", "RainbowSix", "RocketLeague", "Marvel-Win64-Shipping" };
    static readonly HashSet<string> Lightweight = new(StringComparer.OrdinalIgnoreCase) { "Minecraft.Windows", "RobloxPlayerBeta" };
    static readonly Dictionary<string, string> GameTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["cs2"] = "Counter-Strike 2", ["VALORANT-Win64-Shipping"] = "VALORANT", ["FortniteClient-Win64-Shipping"] = "Fortnite",
        ["r5apex"] = "Apex Legends", ["r5apex_dx12"] = "Apex Legends (DirectX 12)", ["cod"] = "Call of Duty",
        ["GTA5"] = "Grand Theft Auto V", ["GTA5_Enhanced"] = "Grand Theft Auto V Enhanced", ["Minecraft.Windows"] = "Minecraft",
        ["RobloxPlayerBeta"] = "Roblox", ["RainbowSix"] = "Rainbow Six Siege", ["RocketLeague"] = "Rocket League",
        ["eldenring"] = "Elden Ring", ["ForzaHorizon5"] = "Forza Horizon 5", ["Marvel-Win64-Shipping"] = "Marvel Rivals",
        ["Cyberpunk2077"] = "Cyberpunk 2077"
    };
    record GameChoice(string Exe)
    {
        public override string ToString() => DisplayGame(Exe);
    }

    static string DisplayGame(string exe) => GameTitles.GetValueOrDefault(exe, exe);
    static string GameCategory(string exe) => Competitive.Contains(exe) ? "Competitivo" : Lightweight.Contains(exe) ? "Leve" :
        Catalog.GameNames.Contains(exe, StringComparer.OrdinalIgnoreCase) ? "Gráfico" : "Equilibrado";

    GameProfile DefaultProfile(string exe)
    {
        string category = GameCategory(exe);
        return new(category != "Leve", preferences.GamePower && category != "Leve",
            preferences.GameQuiet, preferences.GameTrim && category != "Competitivo", preferences.RecordFrames,
            [.. preferences.Background], [], []);
    }

    GameProfile ResolveProfile(string exe) =>
        preferences.GameProfiles.FirstOrDefault(item => item.Key.Equals(exe, StringComparison.OrdinalIgnoreCase)).Value ?? DefaultProfile(exe);

    static string[] ParseProcessNames(string input) => input.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(name => name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name)
        .Where(name => name.Length is > 0 and <= 80 && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !Catalog.Protected(name))
        .Distinct(StringComparer.OrdinalIgnoreCase).Take(20).ToArray();

    void PerGameProfiles()
    {
        var panel = Section("Perfis por jogo", "Escolha um jogo para revisar a recomendação automática ou salvar um perfil próprio.");
        var choices = Catalog.GameNames.Concat(preferences.Games).Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(exe => new GameChoice(exe)).OrderBy(choice => choice.ToString()).ToArray();
        var picker = new ComboBox { ItemsSource = choices, SelectedItem = choices.FirstOrDefault(item => item.Exe == selectedGameProfile) ?? choices.FirstOrDefault(), MinWidth = 220 };
        System.Windows.Automation.AutomationProperties.SetName(picker, L.T("Jogo do perfil"));
        panel.Children.Add(Row(picker));
        var form = new StackPanel();
        panel.Children.Add(form);
        picker.SelectionChanged += (_, _) => Draw();
        Draw();

        void Draw()
        {
            form.Children.Clear();
            if (picker.SelectedItem is not GameChoice choice) return;
            string exe = selectedGameProfile = choice.Exe;
            var profile = ResolveProfile(exe);
            string category = GameCategory(exe);
            form.Children.Add(Text($"Perfil recomendado · {L.T(category)}", 14, Accent, true));
            form.Children.Add(Text("Competitivo e gráfico elevam a prioridade quando permitido. Leve mantém a prioridade normal. Captura, energia e notificações podem ser ajustadas por jogo.", 13, Secondary));
            SwitchButton Choice(string label, string detail, bool enabled)
            {
                var control = Toggle(label, enabled);
                form.Children.Add(OptionRow(label, detail, control));
                return control;
            }
            var priority = Choice("Priorizar o processo do jogo", "Usa prioridade Acima do normal. Aplicativos de fundo podem receber menos CPU.", profile.Priority);
            var power = Choice("Usar plano de alto desempenho", "Requer administrador e alimentação externa. O plano anterior é restaurado.", profile.Power);
            var quiet = Choice("Silenciar notificações", "Alguns lembretes podem ficar menos visíveis enquanto o perfil estiver ativo.", profile.Quiet);
            var trim = Choice("Liberar RAM dos apps escolhidos", "Esses aplicativos podem demorar mais para voltar a responder.", profile.Trim);
            var capture = Choice("Medir quadros com PresentMon", "A captura exige permissões do Windows e alimenta a comparação de FPS.", profile.Capture);
            TextBox AppBox(string label, string[] names)
            {
                form.Children.Add(Text(label, 13, Secondary));
                var field = new TextBox { Text = string.Join(", ", names), MaxLength = 400 };
                System.Windows.Automation.AutomationProperties.SetName(field, L.T(label));
                form.Children.Add(field);
                return field;
            }
            var lower = AppBox("Apps para reduzir prioridade · nomes separados por vírgula", profile.Background);
            var close = AppBox("Apps para pedir fechamento · nomes separados por vírgula", profile.CloseApps);
            var serviceToggles = new Dictionary<string, SwitchButton>();
            foreach (string service in WindowsOps.OptionalSessionServices)
            {
                var toggle = Toggle(service, profile.Services.Contains(service, StringComparer.OrdinalIgnoreCase));
                serviceToggles.Add(service, toggle);
                form.Children.Add(OptionRow(service, L.T("Serviço opcional · pausa temporária com administrador"), toggle));
            }
            form.Children.Add(Row(ButtonFor("Salvar perfil do jogo", () =>
            {
                var closes = ParseProcessNames(close.Text);
                var services = serviceToggles.Where(item => item.Value.IsChecked == true).Select(item => item.Key).ToArray();
                if ((closes.Length > 0 || services.Length > 0) && !ReviewChange("Salvar ações automáticas em segundo plano?",
                    new Impact("Jogo", Risk.High,
                        "Pode solicitar o fechamento dos apps indicados quando o jogo iniciar. Alguns apps pedem para salvar o trabalho. O Pulse não força o fechamento. Serviços opcionais podem ficar indisponíveis durante a partida.",
                        "Ao fim da sessão, o Pulse tenta reiniciar os serviços que estavam ativos. Para voltar aos aplicativos fechados, abra-os novamente."), "Salvar perfil do jogo"))
                    return Task.CompletedTask;
                foreach (string old in preferences.GameProfiles.Keys.Where(key => key.Equals(exe, StringComparison.OrdinalIgnoreCase)).ToArray())
                    preferences.GameProfiles.Remove(old);
                preferences.GameProfiles[exe] = new(priority.IsChecked == true, power.IsChecked == true, quiet.IsChecked == true,
                    trim.IsChecked == true, capture.IsChecked == true, ParseProcessNames(lower.Text), closes, services);
                preferences.Save();
                Status.Text = "Perfil do jogo salvo para a próxima sessão.";
                return Task.CompletedTask;
            }, true), ButtonFor("Restaurar recomendação", () =>
            {
                foreach (string old in preferences.GameProfiles.Keys.Where(key => key.Equals(exe, StringComparison.OrdinalIgnoreCase)).ToArray())
                    preferences.GameProfiles.Remove(old);
                preferences.Save();
                Draw();
                return Task.CompletedTask;
            }), ButtonFor("Configurar GPU do jogo", () => ConfigureGameGpu(exe))));
        }
    }

    Task ConfigureGameGpu(string exe)
    {
        string id = "game-gpu:" + exe.ToUpperInvariant();
        if (journal.Has(id))
            return Act(async () =>
            {
                await Task.Run(() => journal.Undo(id));
                Status.Text = "Preferência de GPU do jogo restaurada.";
            });
        var picker = new OpenFileDialog { Filter = L.T("Executável do jogo (*.exe)|*.exe"), CheckFileExists = true };
        if (picker.ShowDialog(this) != true) return Task.CompletedTask;
        if (!Path.GetFileNameWithoutExtension(picker.FileName).Equals(exe, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Escolha o executável correspondente ao jogo selecionado.");
        return Act(async () =>
        {
            await Task.Run(() => journal.Apply(id, $"GPU · {DisplayGame(exe)}", [WindowsOps.Gpu(picker.FileName)]));
            Status.Text = "Preferência de GPU disponível na próxima abertura. Use este botão novamente para reverter.";
        });
    }

    ProcessUse? FindAutomaticGame(ProcessUse[] candidates)
    {
        dismissedGames.RemoveWhere(id => !candidates.Any(process => process.Id == id));
        GetWindowThreadProcessId(GetForegroundWindow(), out uint foreground);
        return candidates.Where(item => IsGame(item.Name) && !Catalog.Protected(item.Name) && !dismissedGames.Contains(item.Id))
            .OrderByDescending(item => item.Id == foreground).ThenByDescending(item => item.Memory).FirstOrDefault();
    }

    void RememberGame(string name)
    {
        if (preferences.LastGame.Equals(name, StringComparison.OrdinalIgnoreCase)) return;
        preferences.LastGame = name;
        preferences.Save();
        Refresh("home");
    }

    static bool IsGameOperation(string id) => id == "game-session" || id.StartsWith("game-service:", StringComparison.Ordinal);
    bool HasGameChanges() => journal.Entries.Any(operation => IsGameOperation(operation.Id));

    void RestoreGameChanges()
    {
        var failures = new List<string>();
        foreach (var operation in journal.Entries.Where(item => IsGameOperation(item.Id)).ToArray().Reverse())
        {
            try { journal.Undo(operation.Id); }
            catch (Exception error) { failures.Add(error.Message); }
        }
        if (failures.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, failures));
    }

    bool SafeBackground(Process process, int gameId)
    {
        if (process.Id == gameId || process.SessionId != userSession || IsGame(process.ProcessName) || Catalog.Protected(process.ProcessName))
            return false;
        string? path = process.MainModule?.FileName;
        return path is not null && !path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\", StringComparison.OrdinalIgnoreCase);
    }

    int CloseSelectedWindows(string[] names, int gameId)
    {
        if (names.Length == 0) return 0;
        int requested = 0;
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (names.Contains(process.ProcessName, StringComparer.OrdinalIgnoreCase) && SafeBackground(process, gameId) && process.CloseMainWindow())
                        requested++;
                }
                catch (Exception error) when (error is Win32Exception or InvalidOperationException or NotSupportedException) { }
            }
        }
        return requested;
    }
}
