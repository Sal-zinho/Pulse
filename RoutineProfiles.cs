using System.Windows.Controls;

namespace Pulso;

internal record Routine(string Id, string Name, string Detail, Change[] Changes)
{
    public override string ToString() => L.T(Name);
}

public partial class MainWindow
{
    const string RoutineOperation = "routine-profile";
    DateTime? routineEnds;

    static Routine[] Routines() =>
    [
        new("study", "Estudo", "Silencia avisos na tela para reduzir distrações. Lembretes visuais podem passar despercebidos.", [Catalog.Notifications]),
        new("work", "Trabalho", "Ativa o plano equilibrado e reduz capturas de jogos em segundo plano. A Game Bar pode deixar de gravar os últimos segundos.",
            [WindowsOps.BalancedPower(), Catalog.Tweaks.Single(tweak => tweak.Id == "dvr").Changes[0]]),
        new("battery", "Economia de energia", "Solicita o plano econômico e desativa a transparência. O computador pode responder mais devagar.",
            [WindowsOps.BatterySaver(), Catalog.Tweaks.Single(tweak => tweak.Id == "transparency").Changes[0]]),
        new("render", "Renderização", "Usa alto desempenho e reduz capturas em segundo plano. Pode aumentar calor, ruído e consumo.",
            [WindowsOps.Power(), Catalog.Tweaks.Single(tweak => tweak.Id == "dvr").Changes[0]])
    ];

    void RoutineProfiles()
    {
        Heading("Perfis", "Aplique configurações temporárias para estudar, trabalhar ou renderizar. Os perfis continuam ativos na bandeja.");
        var active = journal.Entries.FirstOrDefault(item => item.Id == RoutineOperation);
        var info = Section("Perfil ativo", active is null ? "Nenhum perfil de rotina ativo." :
            routineEnds is DateTime end ? $"{L.T(active.Name)} · até {end.ToLocalTime():HH:mm}" : L.T(active.Name), Pale);
        info.Children.Add(Row(ButtonFor("Encerrar perfil e reverter", () => Act(EndRoutine))));

        var options = Section("Escolher perfil", "Os ajustes de energia exigem administrador. O Pulse mantém o estado anterior para reverter ao encerrar, atingir o prazo ou sair.");
        var duration = new ComboBox { ItemsSource = new[] { L.T("Até eu encerrar"), "30 min", "60 min", "120 min" }, SelectedIndex = 1, MinWidth = 170 };
        System.Windows.Automation.AutomationProperties.SetName(duration, L.T("Duração do perfil"));
        options.Children.Add(Row(Text("Duração do perfil", 13, Secondary), duration));
        foreach (var preset in Routines())
        {
            var impact = new Impact("Rotina", Risk.Moderate, preset.Detail,
                "Encerrar o perfil restaura os valores registrados. Um ajuste já usado por outro perfil fica com o primeiro perfil que o aplicou.",
                "Algumas interfaces do Windows podem ler a configuração na próxima abertura.");
            var button = ButtonFor("Ativar perfil", () => Act(async () =>
            {
                if (!ReviewChange(preset.Name, impact, "Ativar perfil")) return;
                int minutes = duration.SelectedIndex switch { 1 => 30, 2 => 60, 3 => 120, _ => 0 };
                var changes = preset.Changes.Where(change => (WindowsOps.Admin || !change.Machine) &&
                    (preset.Id != "render" || change.Type != "power" ||
                        System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus != System.Windows.Forms.PowerLineStatus.Offline)).ToArray();
                await Task.Run(() => journal.Undo(RoutineOperation));
                routineEnds = null;
                int count = await Task.Run(() => journal.Apply(RoutineOperation, $"Perfil · {preset.Name}", changes));
                if (count > 0 && minutes > 0) routineEnds = DateTime.UtcNow.AddMinutes(minutes);
                Status.Text = count == 0 ? "Nenhuma mudança nova foi necessária para esse perfil." : $"{count} ajustes temporários de rotina aplicados.";
                Refresh("profiles");
                Refresh("home");
            }), true);
            Page.Children.Add(OptionRow(preset.Name, preset.Detail, button, impact));
        }
    }

    async Task EndRoutine()
    {
        routineEnds = null;
        await Task.Run(() => journal.Undo(RoutineOperation));
        Status.Text = "Perfil de rotina encerrado.";
        Refresh("profiles");
        Refresh("home");
    }

    void RestoreTemporaryProfiles()
    {
        var errors = new List<string>();
        foreach (var operation in journal.Entries.Where(item => item.Id == RoutineOperation || IsGameOperation(item.Id)).ToArray().Reverse())
        {
            try { journal.Undo(operation.Id); }
            catch (Exception error) { errors.Add(error.Message); }
        }
        if (errors.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, errors));
    }
}
