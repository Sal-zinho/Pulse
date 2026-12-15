using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Pulso;

public partial class MainWindow : Window
{
    readonly Journal journal = new();
    readonly Monitor monitor = new();
    readonly Cleaner cleaner = new(Journal.Data);
    readonly Preferences preferences = Preferences.Load();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly Dictionary<string, Button> nav = [];
    readonly List<GameReport> reports;
    readonly string reportFile = Path.Combine(Journal.Data, "partidas.json");
    readonly int userSession = Process.GetCurrentProcess().SessionId;
    readonly List<ActivityPoint> activity = [];
    DateTime nextClean, nextDetection;
    bool running, inTick, updatingAppearance;
    string current = "";
    string? boostSummary, hardwareSummary, cleanSummary, appSummary;
    AppMatch[] appMatches = [];
    (DnsProvider Provider, double? Ms, int Responses)[]? dnsResults;
    Sample? latest;
    GameSession? game;
    TextBlock? activeLabel, processCount;
    PercentMetric? cpuMetric, ramMetric, gpuMetric;
    ActivityChart? chart;
    ListBox? processList;
    static Brush Accent => Theme.Get("Green");
    static Brush Dark => Theme.Get("Sidebar");
    static Brush Secondary => Theme.Get("Muted");
    static Brush Pale => Theme.Get("Tint");
    static Brush Surface => Theme.Get("Surface");
    static Brush Outline => Theme.Get("Border");
    static Brush Amber => Theme.Get("Amber");

    public MainWindow(string? previewLanguage = null, bool? previewLight = null, string page = "home")
    {
        if (previewLanguage is not null) preferences.Language = previewLanguage;
        if (previewLight is bool light) preferences.LightTheme = light;
        L.Select(preferences.Language);
        Theme.Apply(preferences.LightTheme);
        InitializeComponent();
        LanguageMode.ItemsSource = new[] { "Português (Brasil)", "English" };
        ApplyLanguage();
        BuildNavigation();
        ThemeMode.SelectionChanged += (_, _) =>
        {
            if (updatingAppearance || ThemeMode.SelectedIndex < 0) return;
            preferences.LightTheme = ThemeMode.SelectedIndex == 1;
            Theme.Apply(preferences.LightTheme);
            Go(current, true);
            SaveAppearance();
        };
        LanguageMode.SelectionChanged += (_, _) =>
        {
            if (updatingAppearance || LanguageMode.SelectedIndex < 0) return;
            preferences.Language = LanguageMode.SelectedIndex == 1 ? "en-US" : "pt-BR";
            L.Select(preferences.Language);
            ApplyLanguage();
            BuildNavigation();
            Go(current, true);
            Status.Text = "Idioma atualizado.";
            SaveAppearance();
        };
        reports = File.Exists(reportFile) ? JsonSerializer.Deserialize<List<GameReport>>(File.ReadAllText(reportFile)) ?? [] : [];
        nextClean = DateTime.Now.AddMinutes(preferences.CleanMinutes);
        Elevation.IsEnabled = !WindowsOps.Admin;
        Elevation.Click += (_, _) => Elevate();
        timer.Tick += Tick;
        Closing += CloseWindow;
        Loaded += async (_, _) =>
        {
            await Act(async () =>
            {
                await Task.Run(RestoreTemporaryProfiles);
                Status.Text = "Monitoramento ativo";
            }, "Preparando o painel…");
            timer.Start();
            Tick(this, EventArgs.Empty);
        };
        Go(nav.ContainsKey(page) ? page : "home");
        if (previewLanguage is null) StartTray();
    }

    void SaveAppearance()
    {
        try { preferences.Save(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Status.Text = "A preferência vale nesta sessão. " + error.Message;
        }
    }

    void ApplyLanguage()
    {
        updatingAppearance = true;
        LanguageMode.SelectedIndex = L.Language == "en-US" ? 1 : 0;
        ThemeMode.ItemsSource = new[] { L.T("Tema escuro"), L.T("Tema claro") };
        ThemeMode.SelectedIndex = preferences.LightTheme ? 1 : 0;
        System.Windows.Automation.AutomationProperties.SetName(ThemeMode, L.T("Tema"));
        System.Windows.Automation.AutomationProperties.SetName(LanguageMode, L.T("Idioma"));
        Language = System.Windows.Markup.XmlLanguage.GetLanguage(L.Language);
        Title = L.T("Pulse · Desempenho do Windows");
        ProductLine.Text = L.T("Desempenho do Windows");
        ProductPolicy.Text = L.T("Gratuito · Dados locais");
        Elevation.Content = Text(WindowsOps.Admin ? "Administrador ativo" : "Modo administrador");
        ExitActions.Children.Clear();
        var exit = ButtonFor("Sair do Pulse", () => { ExitPulse(); return Task.CompletedTask; });
        exit.Padding = new Thickness(8, 4, 8, 4);
        ExitActions.Children.Add(exit);
        UpdateTray();
        Machine.Text = $"{Environment.MachineName}  /  Windows build {Environment.OSVersion.Version.Build}";
        updatingAppearance = false;
    }

    void BuildNavigation()
    {
        nav.Clear();
        Navigation.Children.Clear();
        foreach (var (key, label) in new[]
        {
            ("home", "Visão geral"), ("help", "Ajuda"), ("heading", "FERRAMENTAS"),
            ("boost", "PC Boost"), ("game", "Modo de jogo"), ("profiles", "Perfis"), ("apps", "App Tuner"),
            ("heading", "WINDOWS"),
            ("tweaks", "Ajustes"), ("debloat", "Debloat"), ("clean", "Memória e limpeza"),
            ("network", "Rede e DNS"), ("timer", "Timer"), ("bios", "Hardware e BIOS"), ("undo", "Histórico e reversão")
        })
        {
            if (key == "heading")
            {
                var section = Text(label, 10, Secondary, true);
                section.Margin = new Thickness(12, 12, 0, 5);
                Navigation.Children.Add(section);
                continue;
            }
            var button = ButtonFor(label, () => { Go(key); return Task.CompletedTask; });
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.Padding = new Thickness(12, 7, 4, 7);
            button.Margin = new Thickness(0, 0, 0, 3);
            button.BorderBrush = Brushes.Transparent;
            nav[key] = button;
            Navigation.Children.Add(button);
        }
    }

    void Elevate()
    {
        if (running || inTick || game is not null)
        {
            Status.Text = "Aguarde o trabalho atual e encerre a sessão de jogo antes de elevar.";
            return;
        }
        try
        {
            var request = new ProcessStartInfo(Environment.ProcessPath!) { Verb = "runas", UseShellExecute = true };
            using var elevated = Process.Start(request);
            if (elevated is not null) ExitPulse();
        }
        catch (Win32Exception error) { Status.Text = error.Message; }
    }

    void CloseWindow(object? sender, CancelEventArgs args)
    {
        if (KeepInTray(args)) return;
        if (running && !closingForWindows)
        {
            args.Cancel = true;
            exitPending = true;
            Status.Text = "Aguarde a operação atual terminar.";
            return;
        }
        timer.Stop();
        DisposeTray();
        if (running && closingForWindows) return;
        try { localTimer.Dispose(); } catch (InvalidOperationException error) { Status.Text = error.Message; }
        try { if (game is not null) FinishGame(); }
        catch (Exception error)
        {
            if (!closingForWindows) MessageBox.Show(L.T("Reversão pendente.") + " " + L.T(error.Message), "Pulse");
        }
        try { journal.Undo(RoutineOperation); }
        catch (Exception error)
        {
            if (!closingForWindows) MessageBox.Show(L.T("Reversão pendente.") + " " + L.T(error.Message), "Pulse");
        }
        if (!inTick) monitor.Dispose();
    }

    async void Tick(object? sender, EventArgs args)
    {
        if (inTick || running) return;
        inTick = true;
        try
        {
            latest = await Task.Run(monitor.Read);
            activity.Add(new(DateTime.Now, latest.Cpu, latest.Ram));
            bool discardedOldest = activity.Count > ActivityChart.Capacity;
            if (discardedOldest) activity.RemoveAt(0);
            if (running) return;
            if (IsVisible) UpdateLive(true, discardedOldest);
            if (IsVisible && current == "home") _ = RefreshOverview();
            if (routineEnds is DateTime until && DateTime.UtcNow >= until)
                await Act(EndRoutine);
            if (game is { Active: false })
            {
                await Act(async () => { await Task.Run(FinishGame); Refresh("game"); Refresh("home"); Status.Text = "Sessão encerrada."; }, "Salvando e revertendo a sessão…");
            }
            else
            {
                game?.Add(latest);
                if (game is null && DateTime.Now >= nextDetection)
                {
                    nextDetection = DateTime.Now.AddSeconds(10);
                    if (FindAutomaticGame(latest.Processes) is { } candidate)
                    {
                        if (preferences.DetectGame && !HasGameChanges()) await BeginGame(candidate.Id);
                        else
                        {
                            GetWindowThreadProcessId(GetForegroundWindow(), out uint foreground);
                            if (candidate.Id == foreground) RememberGame(candidate.Name);
                        }
                    }
                }
            }
            if (preferences.AutoClean && DateTime.Now >= nextClean && game is null && !latest.Processes.Any(item => IsGame(item.Name)))
            {
                nextClean = DateTime.Now.AddMinutes(preferences.CleanMinutes);
                await Act(async () =>
                {
                    var result = await Task.Run(cleaner.Quarantine);
                    cleanSummary = $"Limpeza automática · {result.Files} arquivo(s) movido(s) para a quarentena.";
                    Status.Text = cleanSummary;
                    Refresh("clean");
                }, "Executando a limpeza automática…");
            }
        }
        catch (Exception error) { Status.Text = error.Message; }
        finally { inTick = false; }
    }

    bool IsGame(string name) => preferences.Games.Contains(name, StringComparer.OrdinalIgnoreCase)
        || Catalog.GameNames.Contains(name, StringComparer.OrdinalIgnoreCase);

    async Task Act(Func<Task> action, string message = "Processando…")
    {
        if (running) return;
        running = true;
        Page.IsEnabled = false;
        Navigation.IsEnabled = false;
        Status.Text = message;
        BusySpinner.Visibility = Visibility.Visible;
        UpdateBusyMotion();
        try { await action(); }
        catch (Exception error)
        {
            Status.Text = error.Message.Split('\r', '\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "A operação falhou.";
            if (error.Message.Length > 200) MessageBox.Show(error.Message, "Pulso", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        finally
        {
            running = false;
            Page.IsEnabled = true;
            Navigation.IsEnabled = true;
            BusySpinner.Visibility = Visibility.Collapsed;
            UpdateBusyMotion();
            Motion.To(Status, OpacityProperty, 1, 220, .5);
            if (exitPending) _ = Dispatcher.BeginInvoke(ExitPulse);
        }
    }

    void UpdateBusyMotion() => SpinnerRotation.BeginAnimation(RotateTransform.AngleProperty, running
        ? new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(810)) { RepeatBehavior = RepeatBehavior.Forever }
        : null);

    static TextBlock Text(string value, double size = 14, Brush? color = null, bool bold = false)
    {
        var text = new TextBlock { Text = L.T(value), FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
        if (color is not null) text.Foreground = color;
        return text;
    }

    static Button ButtonFor(string label, Func<Task> click, bool primary = false)
    {
        var button = new MotionButton();
        var caption = new TextBlock { Text = L.T(label) };
        caption.SetBinding(TextBlock.ForegroundProperty, new Binding(nameof(Control.Foreground)) { Source = button });
        button.Content = caption;
        System.Windows.Automation.AutomationProperties.SetName(button, L.T(label));
        if (primary)
        {
            button.Background = Accent;
            button.Foreground = Theme.Get("OnAccent");
            button.BorderBrush = Accent;
        }
        button.Click += async (_, _) =>
        {
            try { await click(); }
            catch (Exception error) { MessageBox.Show(L.T(error.Message), "Pulse", MessageBoxButton.OK, MessageBoxImage.Information); }
        };
        return button;
    }

    static WrapPanel Row(params UIElement[] children)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        foreach (var child in children) row.Children.Add(child);
        return row;
    }

    static Border Box(UIElement child, Brush? background = null) => new()
    {
        Child = child, Background = background ?? Surface, BorderBrush = Outline, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(13),
        Padding = new Thickness(17), Margin = new Thickness(0, 0, 0, 11)
    };

    void Heading(string title, string subtitle)
    {
        var head = Text(title, 37, null, true);
        Page.Children.Add(head);
        var sub = Text(subtitle, 14, Secondary);
        sub.Margin = new Thickness(0, 4, 0, 20);
        Page.Children.Add(sub);
    }

    StackPanel Section(string title, string description = "", Brush? background = null)
    {
        var panel = new StackPanel();
        panel.Children.Add(Text(title, 18, null, true));
        if (description.Length > 0)
        {
            var detail = Text(description, 14, Secondary);
            detail.Margin = new Thickness(0, 5, 0, 0);
            panel.Children.Add(detail);
        }
        Page.Children.Add(Box(panel, background));
        return panel;
    }

    void Refresh(string page)
    {
        if (current == page) Go(page, true);
    }

    void Go(string page, bool keepScroll = false)
    {
        bool transition = current != page && current.Length != 0 && !keepScroll;
        current = page;
        Page.Children.Clear();
        cpuMetric = ramMetric = gpuMetric = null;
        overviewDisk = null;
        overviewPing = overviewDns = overviewHardware = overviewUsage = null;
        activeLabel = processCount = null;
        processList = null;
        chart = null;
        foreach (var (key, button) in nav)
        {
            button.Background = key == page ? Accent : Dark;
            button.Foreground = key == page ? Theme.Get("OnAccent") : Theme.Get("Ink");
            System.Windows.Automation.AutomationProperties.SetHelpText(button, key == page ? L.T("Página atual") : "");
        }
        if (!keepScroll) Scroll.ScrollToTop();
        switch (page)
        {
            case "home": Home(); break;
            case "help": HelpPage(); break;
            case "boost": Boost(); break;
            case "game": Games(); break;
            case "profiles": RoutineProfiles(); break;
            case "tweaks": Tweaks(); break;
            case "apps": AppTuner(); break;
            case "network": Network(); break;
            case "clean": Cleaning(); break;
            case "debloat": DebloatPage(); break;
            case "timer": TimerPage(); break;
            case "bios": Hardware(); break;
            case "undo": Recovery(); break;
        }
        UpdateLive();
        if (transition)
        {
            Motion.To(Page, OpacityProperty, 1, 185, .35);
            Motion.To(PageOffset, TranslateTransform.YProperty, 0, 255, 11);
        }
    }

    void Home()
    {
        Heading("Visão geral", "Veja o estado do seu PC, acompanhe o consumo e revise os próximos ajustes.");
        BuildOverview();
        var grid = new Grid();
        for (int i = 0; i < 5; i++) grid.ColumnDefinitions.Add(new());
        foreach (var (key, caption, column) in new[]
        {
            ("CPU", "Processador", 0), ("RAM", "Memória em uso", 1), ("GPU 3D", "Motor 3D mais ocupado", 2),
            ("REDE", "Ping ao gateway", 3), ("DISCO", "Volume do Windows", 4)
        })
        {
            var content = new StackPanel();
            content.Children.Add(Text(key, 12, Accent, true));
            var number = Text("—", 28, null, true);
            number.Margin = new Thickness(0, 3, 0, 4);
            content.Children.Add(number);
            content.Children.Add(Text(caption, 12, Secondary));
            var meter = new ProgressBar
            {
                Style = (Style)FindResource("MetricMeter"), Maximum = 100, Foreground = column == 1 ? Amber : Accent,
                Focusable = false
            };
            System.Windows.Automation.AutomationProperties.SetName(meter, L.T(caption));
            if (column != 3) content.Children.Add(meter);
            var metric = new PercentMetric(number, meter);
            var box = Box(content, column == 0 ? Pale : Surface);
            box.Padding = new Thickness(12);
            box.Margin = new Thickness(0, 0, column == 4 ? 0 : 8, 11);
            Grid.SetColumn(box, column);
            grid.Children.Add(box);
            if (column == 0) cpuMetric = metric;
            if (column == 1) ramMetric = metric;
            if (column == 2) gpuMetric = metric;
            if (column == 3) overviewPing = number;
            if (column == 4) overviewDisk = metric;
        }
        Page.Children.Add(grid);
        var history = Section("Atividade recente");
        const string hint = "Passe o cursor ou use as setas para consultar uma amostra.";
        var reading = Text(hint, 12, Secondary);
        var legendCpu = Text("● CPU", 12, Accent, true);
        legendCpu.Margin = new Thickness(0, 0, 12, 0);
        var legendRam = Text("● RAM", 12, Amber, true);
        legendRam.Margin = new Thickness(0, 0, 18, 0);
        history.Children.Add(Row(legendCpu, legendRam, reading));
        chart = new ActivityChart(activity, point => reading.Text = L.T(point is null
            ? hint : $"{point.Time:HH:mm:ss}   ·   CPU {point.Cpu:N0}%   ·   RAM {point.Ram:N0}%"), Outline, Accent, Amber)
        {
            Height = 122, Margin = new Thickness(0, 8, 0, 0)
        };
        history.Children.Add(chart);
        Processes(Section("Processos"), false);
        UpdateOverview();
    }

    void Processes(StackPanel section, bool select)
    {
        processCount = Text(select ? "Selecione os processos cujo conjunto de trabalho você quer aparar." : "Ordenados por memória residente.", 13, Secondary);
        processCount.Margin = new Thickness(0, 4, 0, 8);
        section.Children.Add(processCount);
        processList = new ListBox
        {
            Height = 148, SelectionMode = select ? SelectionMode.Extended : SelectionMode.Single,
            BorderBrush = Outline, FontFamily = new FontFamily("Consolas"), FontSize = 13
        };
        section.Children.Add(processList);
        if (select)
            section.Children.Add(Row(ButtonFor("Liberar RAM dos selecionados", () => Act(async () =>
            {
                var ids = processList?.SelectedItems.OfType<ProcessRow>().Select(row => row.Id).ToArray() ?? [];
                Status.Text = ids.Length == 0 ? "Selecione ao menos um processo da lista." : await Task.Run(() => Monitor.Trim(ids));
            }), true)));
    }

    sealed record ProcessRow(int Id, string Line)
    {
        public override string ToString() => Line;
    }

    void UpdateLive(bool newReading = false, bool discardedOldest = false)
    {
        if (latest is null) return;
        cpuMetric?.Set(latest.Cpu, newReading);
        ramMetric?.Set(latest.Ram, newReading);
        gpuMetric?.Set(latest.Gpu, newReading);
        UpdateOverview();
        if (activeLabel is not null)
            activeLabel.Text = game is null ? L.T("Nenhuma sessão ativa.") : $"{game.Name} · {DateTime.Now - game.Start:mm\\:ss} · {L.T(game.CaptureStatus)}";
        if (newReading) chart?.Advance(discardedOldest);
        if (processList is null || processList.IsKeyboardFocusWithin) return;
        var selected = processList.SelectedItems.OfType<ProcessRow>().Select(row => row.Id).ToHashSet();
        int limit = current == "clean" ? 35 : 9;
        var rows = latest.Processes.Where(item => current != "clean" || !Catalog.Protected(item.Name)).OrderByDescending(item => item.Memory)
            .Take(limit).Select(item =>
            {
                string name = item.Name.Length > 32 ? item.Name[..31] + "…" : item.Name;
                return new ProcessRow(item.Id, $"{name,-33} {item.Memory / 1048576d,7:N0} MiB   {item.Cpu,5:N1}% CPU   PID {item.Id}");
            }).ToArray();
        processList.ItemsSource = rows;
        foreach (var row in rows.Where(row => selected.Contains(row.Id))) processList.SelectedItems.Add(row);
    }

}
