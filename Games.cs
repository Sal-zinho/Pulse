using Microsoft.Win32;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace Pulso;

public partial class MainWindow
{
    void Games()
    {
        Heading("Modo de jogo", "Aplique um perfil temporário e acompanhe a análise de partidas com pelo menos um minuto.");
        var session = Section("Sessão", "", Pale);
        activeLabel = Text(game is null ? "Nenhuma sessão ativa." : game.Name, 14, Secondary);
        session.Children.Add(activeLabel);
        var currentGames = GameCandidates();
        var processes = new ComboBox { ItemsSource = currentGames, SelectedIndex = currentGames.Length > 0 ? 0 : -1, MinWidth = 250 };
        System.Windows.Automation.AutomationProperties.SetName(processes, L.T("Jogo em execução"));
        var start = ButtonFor("Iniciar sessão", async () =>
            {
                if (processes.SelectedItem is ProcessUse selected) await BeginGame(selected.Id);
                else Status.Text = "Abra o jogo, cadastre o executável se necessário e atualize a lista.";
            }, true);
        start.IsEnabled = game is null && currentGames.Length > 0;
        var baseline = ButtonFor("Medir sem perfil", async () =>
        {
            if (processes.SelectedItem is ProcessUse chosen) await BeginGame(chosen.Id, true);
        });
        baseline.IsEnabled = start.IsEnabled;
        if (currentGames.Length == 0)
            session.Children.Add(Text("Abra um jogo e atualize a lista. Se ele não aparecer, use Cadastrar executável mais abaixo.", 13, Secondary));
        else
            session.Children.Add(Row(processes));
        session.Children.Add(Row(start, baseline, ButtonFor("Atualizar lista", () => { Refresh("game"); return Task.CompletedTask; }),
            ButtonFor("Encerrar e reverter", () => Act(async () =>
            {
                if (game is not null)
                {
                    dismissedGames.Add(game.Game.Id);
                    await Task.Run(FinishGame);
                }
                else await Task.Run(RestoreGameChanges);
                Status.Text = "Nenhuma alteração de sessão pendente.";
                Refresh("game");
                Refresh("home");
            }))));
        session.Children.Add(Text("Para estimar FPS, jogue por pelo menos um minuto sem perfil e outra vez com perfil. Use a mesma cena, resolução e qualidade gráfica.", 13, Secondary));
        processes.IsEnabled = game is null;
        var auto = Toggle("Detectar jogos automaticamente", preferences.DetectGame);
        auto.Click += (_, _) =>
        {
            preferences.DetectGame = auto.IsChecked == true;
            preferences.Save();
            Status.Text = preferences.DetectGame ? "Detecção de jogos ativada." : "Detecção de jogos desativada.";
        };
        session.Children.Add(OptionRow("Detectar jogos automaticamente", "Inicia o perfil do jogo reconhecido, inclusive com o Pulse na bandeja.", auto));
        PerGameProfiles();
        var profiles = Section("Configurações gerais de jogo", "Essas opções são usadas quando o jogo não tem um perfil próprio. Salve o perfil para as próximas partidas.");
        SwitchButton Choice(string title, string description, bool value, Risk risk, string effect, string timing = "")
        {
            var switchButton = Toggle(title, value);
            profiles.Children.Add(OptionRow(title, description, switchButton, new Impact("Modo de jogo", risk, effect,
                "Desligue esta opção e salve o perfil. Se houver uma sessão em andamento, use Encerrar e reverter para voltar aos valores registrados.", timing)));
            return switchButton;
        }
        var capture = Choice("Medir quadros com PresentMon", "Registra FPS e tempos de quadros quando o Windows permite.", preferences.RecordFrames,
            Risk.Low, "A captura pode usar alguns recursos da máquina. O Windows pode exigir o modo administrador ou o grupo Performance Log Users. O resumo fica nesta máquina.");
        var power = Choice("Usar plano de alto desempenho", "Ativa uma cópia do plano de energia durante a sessão. Requer administrador.", preferences.GamePower,
            Risk.Moderate, "Pode elevar temperatura, ruído e gasto de bateria. O Pulso restaura o plano anterior ao encerrar a sessão.");
        var quiet = Choice("Silenciar notificações", "Oculta avisos na tela durante o jogo.", preferences.GameQuiet,
            Risk.Moderate, "Lembretes, mensagens e avisos de aplicativos podem ficar menos visíveis durante a sessão.");
        var input = Choice("Acelerar início da repetição do teclado", "Uma tecla mantida pressionada começa a repetir mais cedo.", preferences.GameInput,
            Risk.Low, "Isso pode causar letras repetidas quando uma tecla fica pressionada. A latência do primeiro toque não é medida por esta opção.", "A preferência pode pedir novo login para ser adotada pelo Windows.");
        var trim = Choice("Liberar RAM dos apps de fundo escolhidos", "Solicita ao Windows que reduza a memória residente dos apps selecionados.", preferences.GameTrim,
            Risk.Moderate, "Ao voltar para esses apps, eles podem demorar um pouco mais para recarregar a memória. Prioridade abaixo do normal vale somente para os apps selecionados.");
        var background = new TextBox { Text = string.Join(", ", preferences.Background), MaxLength = 300, MinWidth = 280 };
        System.Windows.Automation.AutomationProperties.SetName(background, L.T("Nomes de aplicativos de fundo"));
        profiles.Children.Add(Text("Apps de fundo separados por vírgula. A prioridade deles é reduzida durante a sessão.", 13, Secondary));
        var available = (latest?.Processes ?? []).Where(item => !IsGame(item.Name) && !Catalog.Protected(item.Name) && item.Name.Length > 1)
            .Select(item => item.Name).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(name => name).ToArray();
        if (available.Length > 0)
        {
            var picker = new ComboBox { ItemsSource = available, SelectedIndex = 0, MinWidth = 190 };
            System.Windows.Automation.AutomationProperties.SetName(picker, L.T("Aplicativos de fundo abertos"));
            profiles.Children.Add(Row(picker, ButtonFor("Adicionar app à lista", () =>
            {
                if (picker.SelectedItem is string name)
                    background.Text = string.Join(", ", background.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Append(name).Distinct(StringComparer.OrdinalIgnoreCase));
                return Task.CompletedTask;
            })));
        }
        profiles.Children.Add(Row(background, ButtonFor("Salvar perfil", () =>
        {
            preferences.RecordFrames = capture.IsChecked == true;
            preferences.GamePower = power.IsChecked == true;
            preferences.GameQuiet = quiet.IsChecked == true;
            preferences.GameInput = input.IsChecked == true;
            preferences.GameTrim = trim.IsChecked == true;
            preferences.Background = background.Text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(item => item.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? item[..^4] : item)
                .Where(item => item.Length > 0 && !Catalog.Protected(item)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            preferences.Save();
            Status.Text = "Perfil salvo.";
            return Task.CompletedTask;
        }, true)));
        var known = Section("Jogos adicionais", preferences.Games.Count == 0
            ? "Cadastre um executável para adicioná-lo à detecção automática." : string.Join(" · ", preferences.Games));
        known.Children.Add(Row(ButtonFor("Cadastrar executável", () =>
        {
            var picker = new OpenFileDialog { Filter = "Executável do jogo (*.exe)|*.exe", CheckFileExists = true };
            if (picker.ShowDialog(this) == true)
            {
                string name = Path.GetFileNameWithoutExtension(picker.FileName);
                if (Catalog.Protected(name) || picker.FileName.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Esse executável pertence à lista protegida.");
                if (!IsGame(name)) preferences.Games.Add(name);
                preferences.Save();
                Refresh("game");
            }
            return Task.CompletedTask;
        }), ButtonFor("Remover jogos adicionais", () =>
        {
            preferences.Games.Clear();
            preferences.Save();
            Refresh("game");
            return Task.CompletedTask;
        })));
        if (reports.Count == 0) Section("Análise da partida", "Os relatórios vão aparecer aqui ao encerrar partidas com duração mínima de um minuto.");
        foreach (var report in reports.Take(12))
        {
            var panel = Section($"{DisplayGame(report.Game)} · {report.Date:g}", $"{report.Minutes:N1} min   ·   {L.T(report.Assessment)}");
            panel.Children.Add(Text(report.Mode switch { "reference" => "Referência", "profile" => "Com perfil", _ => "Sessão sem comparação" }, 12, Accent));
            var indicators = new List<string> { $"CPU {report.Cpu:N0}%", $"RAM {report.Ram:N0}%" };
            if (report.Gpu is double gpu) indicators.Add($"GPU 3D {gpu:N0}%");
            indicators.Add(report.Fps is double fps ? $"{fps:N1} FPS" : L.T("Quadros indisponíveis"));
            if (report.Frame95 is double time) indicators.Add(L.T($"Quadro P95 {time:N1} ms"));
            if (report.ClickLatency is double click) indicators.Add(L.T($"Clique à tela {click:N1} ms"));
            panel.Children.Add(Text(string.Join("   ·   ", indicators), 14, Secondary));
        }
    }

    ProcessUse[] GameCandidates()
    {
        if (latest is null) return [];
        return latest.Processes.Where(process => IsGame(process.Name) && !Catalog.Protected(process.Name))
            .OrderByDescending(process => process.Memory).ToArray();
    }

    async Task BeginGame(int id, bool baseline = false)
    {
        if (game is not null || HasGameChanges()) return;
        await Act(async () =>
        {
            if (baseline && journal.Has(RoutineOperation))
                throw new InvalidOperationException("Encerre o perfil de rotina antes de medir a referência.");
            var selected = Process.GetProcessById(id);
            try
            {
                if (!IsGame(selected.ProcessName) || Catalog.Protected(selected.ProcessName) || selected.SessionId != userSession)
                    throw new InvalidOperationException("Escolha um jogo reconhecido da sessão atual do Windows.");
                string name = selected.ProcessName;
                RememberGame(name);
                if (baseline)
                {
                    game = new GameSession(selected, true, "reference");
                    Refresh("game");
                    Refresh("home");
                    Status.Text = "Medição de referência ativa.";
                    return;
                }
                var profile = ResolveProfile(name);
                var plan = new List<Change>();
                var skipped = new List<string>();
                if (profile.Priority)
                {
                    try { _ = selected.PriorityClass; plan.Add(WindowsOps.Priority(selected, ProcessPriorityClass.AboveNormal)); }
                    catch (Win32Exception) { skipped.Add(L.T("prioridade do jogo")); }
                }
                if (profile.Power)
                {
                    if (WindowsOps.Admin && System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus
                        != System.Windows.Forms.PowerLineStatus.Offline) plan.Add(WindowsOps.Power());
                    else skipped.Add(L.T("plano de energia"));
                }
                if (profile.Quiet) plan.Add(Catalog.Notifications);
                if (preferences.GameInput) plan.Add(Catalog.Keyboard);
                var trim = new List<int>();
                foreach (var proc in Process.GetProcesses())
                {
                    using (proc)
                    {
                        try
                        {
                            if (!profile.Background.Contains(proc.ProcessName, StringComparer.OrdinalIgnoreCase) || !SafeBackground(proc, id)) continue;
                            _ = proc.PriorityClass;
                            plan.Add(WindowsOps.Priority(proc, ProcessPriorityClass.BelowNormal));
                            trim.Add(proc.Id);
                        }
                        catch (Exception error) when (error is Win32Exception or InvalidOperationException) { }
                    }
                }
                int count = await Task.Run(() => journal.Apply("game-session", $"Sessão · {name}", plan));
                try
                {
                    foreach (string service in profile.Services.Intersect(WindowsOps.OptionalSessionServices, StringComparer.OrdinalIgnoreCase))
                    {
                        if (!WindowsOps.Admin) { skipped.Add(service); continue; }
                        try
                        {
                            count += await Task.Run(() => journal.Apply("game-service:" + service,
                                $"Sessão · {service}", [WindowsOps.PauseService(service)]));
                        }
                        catch (InvalidOperationException) { skipped.Add(service); }
                        catch (TimeoutException) { skipped.Add(service); }
                    }
                    int closing = await Task.Run(() => CloseSelectedWindows(profile.CloseApps, id));
                    bool appliedTrim = profile.Trim && trim.Count > 0;
                    if (appliedTrim) await Task.Run(() => Monitor.Trim(trim));
                    bool changed = count > 0 || closing > 0 || appliedTrim || journal.Has("game-gpu:" + name.ToUpperInvariant());
                    game = new GameSession(selected, profile.Capture, changed ? "profile" : "unmodified");
                    if (closing > 0) Status.Text = $"{closing} solicitações de fechamento enviadas.";
                }
                catch
                {
                    await Task.Run(RestoreGameChanges);
                    throw;
                }
                Refresh("game");
                Refresh("home");
                string summary = L.T($"{DisplayGame(name)} · {count} ajuste(s) temporário(s).");
                Status.Text = skipped.Count > 0 ? summary + " " + L.T($"Recursos indisponíveis: {string.Join(", ", skipped)}.") : summary;
            }
            finally { if (game is null) selected.Dispose(); }
        }, "Iniciando sessão…");
    }

    void FinishGame()
    {
        var active = game;
        try
        {
            if (active?.Finish() is { } result)
            {
                reports.Insert(0, result);
                if (reports.Count > 40) reports.RemoveAt(reports.Count - 1);
                File.WriteAllText(reportFile + ".tmp", JsonSerializer.Serialize(reports));
                File.Move(reportFile + ".tmp", reportFile, true);
            }
        }
        finally
        {
            game = null;
            try { active?.Dispose(); }
            finally { RestoreGameChanges(); }
        }
    }
}
