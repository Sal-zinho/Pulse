using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Pulso;

public partial class MainWindow
{
    static Brush Rose => Theme.Get("Rose");
    static Brush Teal => Theme.Get("Teal");
    static readonly HashSet<string> DetailedSystemAdjustments =
        ["upgrade-compat", "update-auto", "error-reporting", "fax-service", "hibernate", "store-auto", "wireless-display", "ntfs-access"];
    string tweakArea = "Todas", tweakFilter = "Todos", tweakQuery = "";
    bool sortTweaksByName;
    readonly Dictionary<string, string> observedTweaks = [];

    static SwitchButton Toggle(string title, bool value)
    {
        var button = new SwitchButton { IsChecked = value };
        AutomationProperties.SetName(button, L.T(title));
        return button;
    }

    static Brush RiskColor(Risk risk) => risk switch
    {
        Risk.Low => Teal,
        Risk.Moderate => Amber,
        _ => Rose
    };

    static Border Badge(string label, Brush foreground) => new()
    {
        Background = Theme.Get("Tint"), CornerRadius = new CornerRadius(5), Padding = new Thickness(7, 2, 7, 2),
        Margin = new Thickness(0, 0, 7, 0), Child = Text(label, 11, foreground, true)
    };

    static StackPanel ImpactText(Impact impact)
    {
        var panel = new StackPanel();
        void Add(string heading, string copy)
        {
            if (copy.Length == 0) return;
            panel.Children.Add(Text(heading, 12, null, true));
            var detail = Text(copy, 13, Secondary);
            detail.Margin = new Thickness(0, 2, 0, 8);
            panel.Children.Add(detail);
        }
        Add("O que pode acontecer", impact.Consequence);
        Add("Quando faz efeito", impact.Timing);
        Add("Como desfazer", impact.Recovery);
        return panel;
    }

    static UIElement OptionRow(string title, string description, UIElement control, Impact? impact = null, string extra = "")
    {
        var panel = new StackPanel();
        var head = new DockPanel();
        DockPanel.SetDock(control, Dock.Right);
        head.Children.Add(control);
        var heading = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        heading.Children.Add(Text(title, 15, null, true));
        heading.Children.Add(Text(description, 13, Secondary));
        head.Children.Add(heading);
        panel.Children.Add(head);
        if (impact is not null)
        {
            var details = ImpactText(impact);
            details.Visibility = Visibility.Collapsed;
            details.Margin = new Thickness(0, 9, 0, 0);
            var button = ButtonFor("Ver efeitos e reversão", () => Task.CompletedTask);
            button.Padding = new Thickness(8, 3, 8, 3);
            button.FontSize = 12;
            button.Margin = new Thickness(0);
            button.Click += (_, _) =>
            {
                bool expand = details.Visibility == Visibility.Collapsed;
                details.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;
                ((TextBlock)button.Content).Text = L.T(expand ? "Ocultar detalhes" : "Ver efeitos e reversão");
                AutomationProperties.SetName(button, ((TextBlock)button.Content).Text);
                if (expand) Motion.To(details, OpacityProperty, 1, 170, .25);
            };
            var badges = Row(Badge(impact.Label, RiskColor(impact.Risk)));
            if (extra.Length > 0) badges.Children.Add(Badge(extra, Secondary));
            badges.Children.Add(button);
            panel.Children.Add(badges);
            panel.Children.Add(details);
        }
        var card = Box(panel, Theme.Get("Surface"));
        card.Padding = new Thickness(13, 10, 13, 10);
        return card;
    }

    bool ReviewChange(string title, Impact impact, string action = "Confirmar alteração")
    {
        var window = new Window
        {
            Title = L.T(title), Owner = this, Width = 570, SizeToContent = SizeToContent.Height, MaxHeight = 710,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            Background = Theme.Get("Surface"), FontFamily = FontFamily, FontSize = 14, ShowInTaskbar = false
        };
        var stack = new StackPanel { Margin = new Thickness(22) };
        stack.Children.Add(Text(title, 24, null, true));
        stack.Children.Add(Row(Badge(impact.Label, RiskColor(impact.Risk))));
        var details = ImpactText(impact);
        details.Margin = new Thickness(0, 15, 0, 4);
        stack.Children.Add(details);
        var cancel = ButtonFor("Voltar", () => { window.DialogResult = false; return Task.CompletedTask; });
        cancel.IsCancel = true;
        var approve = ButtonFor(action, () => { window.DialogResult = true; return Task.CompletedTask; }, true);
        stack.Children.Add(Row(cancel, approve));
        window.Content = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        window.Loaded += (_, _) => cancel.Focus();
        return window.ShowDialog() == true;
    }

    Operation? ThroughPulso(Tweak tweak)
    {
        string id = "tweak:" + tweak.Id;
        var keys = tweak.Changes.Select(WindowsOps.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return journal.Entries.FirstOrDefault(operation => operation.Id == id)
            ?? journal.Entries.FirstOrDefault(operation => operation.Id == "pc-boost" &&
                operation.Entries.Any(entry => keys.Contains(WindowsOps.Key(entry.Change))));
    }

    void Tweaks()
    {
        Heading("Ajustes do Windows", "Escolha uma categoria e leia os efeitos antes de ligar um ajuste. Os interruptores mostram o que foi aplicado pelo Pulso.");
        var filters = Section("Encontrar ajustes");
        var categories = new[] { "Sistema", "Privacidade", "Experiência", "Energia", "Todas" };
        var categoryRow = Row();
        filters.Children.Add(categoryRow);
        var search = new TextBox { Text = tweakQuery, MinWidth = 250, ToolTip = L.T("Busque por nome, função ou risco.") };
        AutomationProperties.SetName(search, L.T("Buscar ajustes"));
        var searchField = new Grid();
        searchField.Children.Add(search);
        var searchHint = Text("Buscar ajustes", 13, Secondary);
        searchHint.IsHitTestVisible = false;
        searchHint.Margin = new Thickness(9, 8, 0, 0);
        searchHint.Visibility = tweakQuery.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        searchField.Children.Add(searchHint);
        var filterRow = Row(searchField);
        filters.Children.Add(filterRow);
        var results = new StackPanel();
        Page.Children.Add(results);
        var categoryButtons = new Dictionary<string, Button>();
        var stateButtons = new Dictionary<string, Button>();
        var sort = ButtonFor("Ordem · catálogo", () => Task.CompletedTask);
        sort.Click += (_, _) => { sortTweaksByName = !sortTweaksByName; Draw(); };
        foreach (var category in categories)
        {
            var button = ButtonFor(category, () => { tweakArea = category; Draw(); return Task.CompletedTask; });
            categoryButtons.Add(category, button);
            categoryRow.Children.Add(button);
        }
        foreach (var filter in new[] { "Todos", "Ligados", "Desligados" })
        {
            var button = ButtonFor(filter, () => { tweakFilter = filter; Draw(); return Task.CompletedTask; });
            stateButtons.Add(filter, button);
            filterRow.Children.Add(button);
        }
        filterRow.Children.Add(sort);
        filterRow.Children.Add(ButtonFor("Conferir no Windows", () => Act(async () =>
        {
            var area = tweakArea;
            var candidates = Catalog.Tweaks.Where(tweak => area == "Todas" || ImpactGuide.For(tweak).Area == area).ToArray();
            var states = await Task.Run(() => candidates.ToDictionary(tweak => tweak.Id, InspectTweak));
            foreach (var (id, state) in states) observedTweaks[id] = state;
            Draw();
            Status.Text = "Consulta concluída. Os interruptores continuam mostrando as mudanças gerenciadas pelo Pulso.";
        }, "Lendo as configurações sem alterá-las…")));
        search.TextChanged += (_, _) =>
        {
            tweakQuery = search.Text;
            searchHint.Visibility = tweakQuery.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Draw();
        };
        Draw();

        void Draw()
        {
            foreach (var (key, button) in categoryButtons) SetFilter(button, key == tweakArea);
            foreach (var (key, button) in stateButtons) SetFilter(button, key == tweakFilter);
            var sortLabel = sortTweaksByName ? "Ordem · nome" : "Ordem · catálogo";
            ((TextBlock)sort.Content).Text = L.T(sortLabel);
            AutomationProperties.SetName(sort, L.T(sortLabel));
            results.Children.Clear();
            var entries = Catalog.Tweaks.Where(tweak =>
            {
                var detail = ImpactGuide.For(tweak);
                var matchesArea = tweakArea == "Todas" || detail.Area == tweakArea || !string.IsNullOrWhiteSpace(tweakQuery);
                var matchesText = CultureInfo.CurrentCulture.CompareInfo.IndexOf(
                    $"{L.T(tweak.Name)} {L.T(tweak.Description)} {L.T(detail.Label)} {tweak.Name}", tweakQuery.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
                bool active = ThroughPulso(tweak) is not null;
                return matchesArea && matchesText && (tweakFilter == "Todos" || (tweakFilter == "Ligados") == active);
            });
            entries = sortTweaksByName ? entries.OrderBy(tweak => tweak.Name, StringComparer.CurrentCultureIgnoreCase)
                : entries.OrderByDescending(tweak => DetailedSystemAdjustments.Contains(tweak.Id));
            var visible = entries.ToArray();
            var count = Text(visible.Length == 0 ? "Nenhum ajuste corresponde à busca." : $"{visible.Length} ajustes · {visible.Count(tweak => ThroughPulso(tweak) is not null)} ligados pelo Pulso", 13, Secondary);
            count.Margin = new Thickness(2, 4, 0, 10);
            results.Children.Add(count);
            foreach (var tweak in visible) results.Children.Add(BuildTweak(tweak, Draw));
        }
    }

    static void SetFilter(Button button, bool active)
    {
        button.Background = active ? Accent : Surface;
        button.Foreground = active ? Theme.Get("OnAccent") : Theme.Get("Ink");
        AutomationProperties.SetHelpText(button, active ? L.T("Selecionado") : "");
    }

    UIElement BuildTweak(Tweak tweak, Action redraw)
    {
        var current = ThroughPulso(tweak);
        var impact = ImpactGuide.For(tweak);
        var toggle = Toggle(tweak.Name, current is not null);
        var extra = tweak.Id == "ntfs-access" ? "Requer reinício" : tweak.Changes.Any(change => change.Machine) ? "Administrador" : "";
        var description = observedTweaks.TryGetValue(tweak.Id, out var state) ? $"{tweak.Description}\nWindows · {state}" : tweak.Description;
        var row = OptionRow(tweak.Name, description, toggle, impact, extra);
        toggle.Click += async (_, _) =>
        {
            toggle.IsChecked = current is not null;
            if (current is null && impact.Risk >= Risk.High && !ReviewChange(tweak.Name, impact, "Aplicar ajuste")) return;
            await Act(async () =>
            {
                if (current is not null)
                {
                    await Task.Run(() => journal.UndoMatching(current.Id, tweak.Changes));
                    Status.Text = "Ajuste revertido.";
                }
                else
                {
                    int applied = await Task.Run(() => journal.Apply("tweak:" + tweak.Id, tweak.Name, tweak.Changes));
                    Status.Text = applied == 0
                        ? "Nenhuma mudança registrada. O ajuste já estava configurado, está indisponível nesta máquina ou pertence a outra operação."
                        : tweak.Id == "ntfs-access" ? "Ajuste registrado. Reinicie o Windows para ativá-lo." : "Ajuste registrado. Veja os detalhes para saber quando fará efeito.";
                }
                observedTweaks.Remove(tweak.Id);
                redraw();
            }, "Atualizando o ajuste do Windows…");
        };
        return row;
    }

    static string InspectTweak(Tweak tweak)
    {
        if (tweak.Id == "power") return "consulte o plano de energia ativo nas Configurações";
        try
        {
            var states = tweak.Changes.Select(WindowsOps.Read).Where(item => item.Kind != "unavailable").ToArray();
            if (states.Length == 0) return "recurso indisponível";
            int matching = states.Count(WindowsOps.Matches);
            if (matching == states.Length) return "preferência configurada";
            return matching == 0 ? "preferência não configurada" : "configuração parcial";
        }
        catch (Exception error) when (error is UnauthorizedAccessException or InvalidOperationException or TimeoutException or System.ComponentModel.Win32Exception)
        {
            return tweak.Changes.Any(change => change.Machine) && !WindowsOps.Admin ? "a consulta pode exigir administrador" : "consulta indisponível";
        }
    }

    void RestorePointCard()
    {
        var restore = Section("Ponto de restauração", "O ponto de restauração pode recuperar arquivos de sistema e o Registro. Para arquivos pessoais, use um backup separado. A Proteção do Sistema precisa estar habilitada.");
        restore.Children.Add(Row(ButtonFor("Abrir proteção do sistema", () => Open("SystemPropertiesProtection.exe")),
            ButtonFor("Criar ponto de restauração", () => Act(async () =>
            {
                WindowsOps.RequireAdmin();
                Status.Text = await Task.Run(() => WindowsOps.PowerShell(
                    "$before=(Get-ComputerRestorePoint | Sort-Object SequenceNumber -Descending | Select-Object -First 1).SequenceNumber;" +
                    "Checkpoint-Computer -Description 'Pulso - antes dos ajustes' -RestorePointType MODIFY_SETTINGS;" +
                    "$after=Get-ComputerRestorePoint | Sort-Object SequenceNumber -Descending | Select-Object -First 1;" +
                    "if($after.SequenceNumber -eq $before){throw 'O Windows não criou um novo ponto.'};'Ponto de restauração criado.'"));
            }, "Solicitando um ponto de restauração…"))));
    }
}
