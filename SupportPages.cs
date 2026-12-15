using System.Windows;
using System.Windows.Controls;

namespace Pulso;

public partial class MainWindow
{
    readonly LocalTimer localTimer = new();
    string timerSummary = "O teste mede quanto tempo o próprio Pulso espera quando pede uma pausa de 1 ms.";
    string? compatibilitySummary;
    Dictionary<string, bool>? installedApps;
    static readonly (string Package, string Name, string Use)[] OptionalApps =
    [
        ("Clipchamp.Clipchamp", "Clipchamp", "Editor de vídeo. Exporte projetos ou confira a sincronização antes de remover."),
        ("Microsoft.549981C3F5F10", "Cortana", "Assistente legado. Pode aparecer em instalações antigas do Windows."),
        ("Microsoft.BingNews", "Microsoft Notícias", "Agregador de notícias. A lista do navegador e os widgets têm configurações separadas."),
        ("Microsoft.BingWeather", "Clima", "Aplicativo de previsão do tempo. O widget pode ter comportamento independente."),
        ("Microsoft.GamingApp", "Xbox", "Loja e biblioteca Xbox no PC. Conserve se usa o Game Pass ou gerencia jogos pelo aplicativo."),
        ("Microsoft.GetHelp", "Obter Ajuda", "Atalho de suporte e solução de problemas da Microsoft. Alguns caminhos de diagnóstico abrem esse aplicativo."),
        ("Microsoft.Getstarted", "Dicas do Windows", "Tutoriais de introdução e dicas da Microsoft."),
        ("Microsoft.MicrosoftSolitaireCollection", "Microsoft Solitaire Collection", "Coleção de jogos. Verifique se o progresso da conta está sincronizado."),
        ("Microsoft.People", "Pessoas", "Aplicativo legado de contatos. Confira onde a lista está sincronizada."),
        ("Microsoft.WindowsFeedbackHub", "Hub de Comentários", "Envia comentários e relatórios à Microsoft."),
        ("Microsoft.WindowsMaps", "Mapas do Windows", "Mapas e rotas. Mapas armazenados offline podem precisar ser baixados novamente."),
        ("Microsoft.YourPhone", "Vincular ao Celular", "Integra chamadas, mensagens e notificações do telefone. Um novo vínculo pode ser necessário depois de reinstalar."),
        ("Microsoft.ZuneVideo", "Filmes e TV", "Reprodutor e acesso ao catálogo de compras da Microsoft. Consulte a conta antes de remover.")
    ];

    void HelpPage()
    {
        Heading("Ajuda", "Entenda o que cada ferramenta altera e escolha por onde começar.");
        var first = Section("Para começar", "Veja o painel e rode o diagnóstico do PC Boost. Depois, compare as opções com os recursos que você usa no dia a dia.", Pale);
        first.Children.Add(Row(ButtonFor("Abrir PC Boost", () => Navigate("boost"), true),
            ButtonFor("Ver histórico e reversão", () => Navigate("undo"))));
        foreach (var item in new[]
        {
            (Risk.Low, "Mudanças pontuais, como animações e sugestões. Em geral podem ser revertidas pelo histórico."),
            (Risk.Moderate, "Pode afetar gravações, rede, bateria ou uma função usada no dia a dia. Leia quando entra em vigor e como restaurar."),
            (Risk.High, "Pode afetar atualizações de segurança, hibernação ou componentes do Windows. O Pulso pede uma confirmação separada."),
            (Risk.Permanent, "Pode apagar arquivos, projetos ou configurações locais. Reinstalar um app não recupera dados que só existiam naquela instalação.")
        })
        {
            var impact = new Impact("", item.Item1, "", "");
            var line = Section(impact.Label, item.Item2);
            line.Children.Add(Badge(impact.Label, RiskColor(item.Item1)));
        }
        var revert = Section("Como voltar atrás", "Desligue o interruptor do ajuste ou abra Histórico e reversão. Para mudanças feitas pelo Windows ou por outros apps, confira a configuração na ferramenta correspondente. O Ponto de Restauração protege configurações do sistema, e um backup protege arquivos pessoais.");
        revert.Children.Add(Row(ButtonFor("Abrir Windows Update", () => Open("ms-settings:windowsupdate")),
            ButtonFor("Ajuda oficial do Windows", () => Open("https://support.microsoft.com/windows"))));
        RestorePointCard();
    }

    Task Navigate(string page)
    {
        Go(page);
        return Task.CompletedTask;
    }

    void DebloatPage()
    {
        Heading("Debloat", "Revise aplicativos opcionais instalados na sua conta e libere espaço removendo só os que você escolher.");
        var summary = Section("Aplicativos opcionais",
            "A lista exclui componentes centrais como Microsoft Store e Segurança do Windows. A remoção pode apagar dados locais do app. Faça backup de projetos e confira a sincronização antes de confirmar.", Pale);
        summary.Children.Add(Row(ButtonFor("Ver o que está instalado", () => Act(async () =>
        {
            installedApps = await Task.Run(ScanOptionalApps);
            Status.Text = $"{installedApps.Count(item => item.Value)} aplicativos opcionais reconhecidos nesta conta.";
            Refresh("debloat");
        }, "Consultando os aplicativos da sua conta…"), true),
            ButtonFor("Abrir configurações de aplicativos", () => Open("ms-settings:appsfeatures"))));
        foreach (var app in OptionalApps)
        {
            string state = installedApps is null ? "Aguardando verificação" : installedApps.ContainsKey(app.Package)
                ? installedApps[app.Package] ? "Instalado nesta conta" : "Protegido nesta instalação" : "Ausente nesta conta";
            var actions = Row();
            if (installedApps?.GetValueOrDefault(app.Package) == true)
                actions.Children.Add(ButtonFor("Remover", () => Act(async () =>
                {
                    if (!ReviewChange($"Remover {app.Name}?", ImpactGuide.Debloat, "Remover da minha conta"))
                    {
                        Status.Text = "Remoção cancelada.";
                        return;
                    }
                    await Task.Run(() => RemoveOptionalApp(app.Package));
                    installedApps = await Task.Run(ScanOptionalApps);
                    Refresh("debloat");
                    Status.Text = installedApps.ContainsKey(app.Package) ? "O Windows ainda mostra o aplicativo nesta conta." : "Aplicativo removido da conta atual.";
                })));
            if (installedApps is not null && !installedApps.ContainsKey(app.Package))
                actions.Children.Add(ButtonFor("Buscar na Store", () => Open($"ms-windows-store://search/?query={Uri.EscapeDataString(app.Name)}")));
            Page.Children.Add(OptionRow(app.Name, app.Use, actions, ImpactGuide.Debloat, state));
        }
    }

    static Dictionary<string, bool> ScanOptionalApps()
    {
        var output = WindowsOps.PowerShell("Get-AppxPackage | ForEach-Object { $_.Name + '|' + (-not ($_.NonRemovable -or $_.IsFramework -or $_.IsResourcePackage)) }");
        var found = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split('|');
            if (parts.Length == 2 && OptionalApps.Any(app => app.Package.Equals(parts[0], StringComparison.OrdinalIgnoreCase))
                && bool.TryParse(parts[1], out bool removable))
                found[parts[0]] = removable && (!found.TryGetValue(parts[0], out bool prior) || prior);
        }
        return found;
    }

    static void RemoveOptionalApp(string name)
    {
        if (!OptionalApps.Any(app => app.Package == name)) throw new InvalidOperationException("O aplicativo não pertence ao catálogo do Pulso.");
        string quoted = WindowsOps.Quote(name);
        WindowsOps.PowerShell($"$p=@(Get-AppxPackage -Name {quoted} | Where-Object Name -EQ {quoted});" +
            "if($p.Count -eq 0){return};if($p | Where-Object {$_.NonRemovable -or $_.IsFramework -or $_.IsResourcePackage})" +
            "{throw 'O Windows protege um dos pacotes deste aplicativo.'};" +
            "$p | ForEach-Object { Remove-AppxPackage -Package $_.PackageFullName | Out-Null }");
    }

    void TimerPage()
    {
        Heading("Timer do Windows", "Teste a precisão de esperas curtas. É um diagnóstico do Pulso, separado da latência de entrada e dos FPS de um jogo.");
        var result = Section("Teste de temporização", timerSummary, Pale);
        result.Children.Add(Row(ButtonFor("Medir esperas de 1 ms", () => Act(async () =>
        {
            var range = localTimer.Range();
            var measurement = await Task.Run(localTimer.Measure);
            timerSummary = $"Intervalo aceito pela API: {range.Min} a {range.Max} ms. Em 32 esperas, a mediana foi {measurement.Median:N2} ms e o percentil 95 foi {measurement.P95:N2} ms.";
            Status.Text = "Medição concluída.";
            Refresh("timer");
        }), true)));
        var toggle = Toggle("Solicitar maior resolução de timer", localTimer.Current != 0);
        var note = localTimer.Current == 0 ? "A solicitação fica ativa enquanto o Pulso estiver aberto." : $"O Pulso está solicitando {localTimer.Current} ms.";
        var timerImpact = Environment.OSVersion.Version.Build < 19041
            ? ImpactGuide.Timer with { Risk = Risk.High, Consequence = "Nesta versão antiga do Windows, a solicitação pode afetar o timer de outros processos e aumentar o consumo de energia." }
            : ImpactGuide.Timer;
        Page.Children.Add(OptionRow("Solicitar maior resolução", note, toggle, timerImpact));
        toggle.Click += async (_, _) =>
        {
            if (toggle.IsChecked == true && timerImpact.Risk == Risk.High && !ReviewChange("Mudar a resolução do timer?", timerImpact))
            {
                toggle.IsChecked = false;
                return;
            }
            await Act(() =>
            {
                if (toggle.IsChecked == true) localTimer.Start();
                else localTimer.Stop();
                Refresh("timer");
                Status.Text = localTimer.Current == 0 ? "Solicitação de resolução encerrada." : $"Resolução de {localTimer.Current} ms solicitada.";
                return Task.CompletedTask;
            });
            toggle.IsChecked = localTimer.Current != 0;
        };
    }

    void CompatibilityCard()
    {
        var panel = Section("Compatibilidade com Windows 11", compatibilitySummary ?? "Verifica a geração do TPM e o estado do Secure Boot informados pelo Windows. Processador, armazenamento e outros requisitos precisam de verificação própria.");
        panel.Children.Add(Row(ButtonFor("Verificar TPM e Secure Boot", () => Act(async () =>
        {
            compatibilitySummary = await Task.Run(() => WindowsOps.PowerShell(
                "try{$t=Get-CimInstance -Namespace 'root/CIMV2/Security/MicrosoftTpm' -ClassName Win32_Tpm;" +
                "if($null -eq $t){'TPM: não detectado.'}else{'TPM: especificação '+$t.SpecVersion+' · habilitado '+$t.IsEnabled_InitialValue}}" +
                "catch{'TPM: o Windows não disponibilizou a consulta nesta conta.'};" +
                "try{if(Confirm-SecureBootUEFI){'Secure Boot: ativo.'}else{'Secure Boot: inativo.'}}" +
                "catch{'Secure Boot: estado não confirmado. A consulta pode exigir administrador e firmware UEFI.'}"));
            Refresh("bios");
            Status.Text = "Verificação de compatibilidade concluída.";
        }), true), ButtonFor("Requisitos oficiais do Windows 11", () => Open("https://support.microsoft.com/en-us/windows/experience/compatibility/windows-11-system-requirements"))));
    }
}
