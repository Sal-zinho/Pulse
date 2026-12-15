using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace Pulso;

public partial class MainWindow
{
    void Boost()
    {
        Heading("PC Boost", "Diagnostique as preferências do Windows e aplique os ajustes recomendados em lote.");
        var summary = Section("Diagnóstico deste computador", boostSummary ?? "O diagnóstico lê as configurações atuais do usuário.", Pale);
        var options = new List<(Tweak, SwitchButton)>();
        summary.Children.Add(Row(ButtonFor("Rodar diagnóstico", () => Act(async () =>
        {
            var candidates = Catalog.Tweaks.Where(tweak => tweak.Boost).ToArray();
            var descriptions = await Task.Run(() => candidates.Select(tweak =>
            {
                bool ready = tweak.Changes.Select(WindowsOps.Read).All(WindowsOps.Matches);
                return $"{(ready ? "Já configurado" : "Disponível")} · {tweak.Name}";
            }).ToArray());
            boostSummary = string.Join(Environment.NewLine, descriptions);
            Refresh("boost");
            Status.Text = "Diagnóstico concluído.";
        }), true)));
        var panel = Section("Ajustes recomendados", "São aplicados apenas os itens selecionados. Alto desempenho é opcional.");
        foreach (var tweak in Catalog.Tweaks.Where(tweak => tweak.Boost || tweak.Id == "power"))
        {
            var choice = Toggle(tweak.Name, tweak.Boost);
            options.Add((tweak, choice));
            panel.Children.Add(OptionRow(tweak.Name, tweak.Description, choice, ImpactGuide.For(tweak)));
        }
        const string id = "pc-boost";
        bool applied = journal.Has(id);
        panel.Children.Add(Row(ButtonFor(applied ? "Reverter PC Boost" : "Aplicar selecionados", () => Act(async () =>
        {
            if (applied)
            {
                await Task.Run(() => journal.Undo(id));
                Status.Text = "PC Boost revertido.";
            }
            else
            {
                var selected = options.Where(option => option.Item2.IsChecked == true).Select(option => option.Item1).ToArray();
                if (selected.Any(tweak => tweak.Id == "power") && !ReviewChange("Incluir plano de alto desempenho?", ImpactGuide.For(selected.Single(tweak => tweak.Id == "power"))))
                {
                    Status.Text = "PC Boost cancelado.";
                    return;
                }
                var changes = selected.SelectMany(tweak => tweak.Changes).ToArray();
                int count = await Task.Run(() => journal.Apply(id, "PC Boost", changes));
                Status.Text = count == 0 ? "Nenhuma mudança nova disponível." : $"{count} alterações aplicadas.";
            }
            Refresh("boost");
        }), true)));
    }

    static Task Open(string destination)
    {
        using var process = Process.Start(new ProcessStartInfo(destination) { UseShellExecute = true });
        return Task.CompletedTask;
    }

    void Network()
    {
        Heading("Rede e DNS", "Compare o tempo de resposta de 10 provedores. O teste envia consultas DNS IPv4 de exemplo para os servidores abaixo.");
        var results = Section("Teste de latência DNS", "Mediana de até quatro respostas por provedor. O resultado pode mudar ao longo do dia.", Pale);
        results.Children.Add(Row(ButtonFor("Testar 10 provedores", () => Act(async () =>
        {
            dnsResults = await DnsTool.Benchmark();
            Refresh("network");
            Status.Text = $"{dnsResults.Count(result => result.Ms.HasValue)} de {dnsResults.Length} provedores responderam.";
        }, "Consultando os servidores DNS…"), true)));
        if (dnsResults is not null)
            foreach (var (provider, ms, responses) in dnsResults)
                results.Children.Add(Text($"{provider.Name}   ·   {(ms.HasValue ? $"{ms:N1} ms ({responses}/4)" : L.T("sem resposta válida"))}", 14, Secondary));
        var panel = Section("DNS IPv4 do adaptador", "Salva a configuração anterior, incluindo o modo automático. A alteração se aplica ao adaptador escolhido.");
        var adapters = DnsTool.Adapters();
        var adapterBox = new ComboBox { ItemsSource = adapters, SelectedIndex = adapters.Length > 0 ? 0 : -1, MinWidth = 180 };
        var providers = (dnsResults?.Select(result => result.Provider) ?? DnsTool.Providers).ToArray();
        var providerBox = new ComboBox { ItemsSource = providers, SelectedIndex = 0, MinWidth = 290 };
        System.Windows.Automation.AutomationProperties.SetName(adapterBox, L.T("Adaptador de rede"));
        System.Windows.Automation.AutomationProperties.SetName(providerBox, L.T("Provedor DNS"));
        if (adapters.Length > 0) panel.Children.Add(Row(adapterBox, providerBox));
        else panel.Children.Add(Text("Nenhum adaptador IPv4 ativo. Conecte o Wi-Fi ou cabo e reabra a página.", 13, Secondary));
        panel.Children.Add(ImpactText(ImpactGuide.Network));
        panel.Children.Add(Row(ButtonFor("Aplicar DNS", () => Act(async () =>
        {
            if (adapterBox.SelectedItem is not Adapter adapter || providerBox.SelectedItem is not DnsProvider provider)
                throw new InvalidOperationException("Selecione um adaptador e um provedor.");
            WindowsOps.RequireAdmin();
            string id = "dns:" + adapter.Id;
            if (journal.Has(id))
                throw new InvalidOperationException("Restaure o DNS anterior deste adaptador no histórico antes de trocar o provedor.");
            int count = await Task.Run(() => journal.Apply(id, $"DNS · {adapter.Name}", [DnsTool.Select(adapter, provider)]));
            Status.Text = count == 0 ? "O DNS selecionado já está configurado ou o adaptador está indisponível." : $"DNS aplicado em {adapter.Name}.";
        }), true)));
    }

    void Cleaning()
    {
        Heading("Memória e limpeza", "Examine temporários, esvazie o cache DNS ou libere RAM dos processos escolhidos.");
        var temp = Section("Arquivos temporários", cleanSummary ?? "Procura arquivos .tmp e .temp com mais de 7 dias na pasta temporária do usuário.", Pale);
        temp.Children.Add(Row(ButtonFor("Ver arquivos elegíveis", () => Act(async () =>
        {
            var files = await Task.Run(cleaner.Scan);
            cleanSummary = $"{files.Length} arquivo(s) elegível(is) · {files.Sum(file => file.Length) / 1048576d:N1} MiB.";
            Status.Text = cleanSummary;
            Refresh("clean");
        })), ButtonFor("Mover para quarentena", () => Act(async () =>
        {
            var result = await Task.Run(cleaner.Quarantine);
            cleanSummary = $"{result.Files} arquivo(s) na quarentena · {result.Bytes / 1048576d:N1} MiB movidos.";
            Status.Text = cleanSummary;
            Refresh("clean");
        }), true), ButtonFor("Limpar cache DNS", () => Act(async () =>
        {
            await Task.Run(() => WindowsOps.Run("ipconfig.exe", "/flushdns"));
            Status.Text = "Cache do resolvedor DNS limpo.";
        }))));
        if (cleaner.Count > 0)
            temp.Children.Add(Row(ButtonFor("Esvaziar quarentena", () => Act(async () =>
            {
                if (!ReviewChange("Esvaziar a quarentena?", ImpactGuide.Purge, "Excluir definitivamente"))
                {
                    Status.Text = "Quarentena preservada.";
                    return;
                }
                int count = await Task.Run(cleaner.Purge);
                cleanSummary = $"{count} arquivo(s) removido(s) da quarentena.";
                Status.Text = cleanSummary;
                Refresh("clean");
            }))));

        var auto = Section("Limpeza automática", "Funciona enquanto o Pulso estiver aberto e adia a limpeza durante jogos reconhecidos.");
        var enabled = Toggle("Ativar limpeza automática", preferences.AutoClean);
        auto.Children.Add(OptionRow("Executar em intervalos", "Move os temporários elegíveis para a quarentena. A exclusão definitiva é uma ação manual.", enabled,
            new("Limpeza", Risk.Low, "Os arquivos são movidos para a área de quarentena e podem deixar de aparecer na pasta temporária.",
                "Abra Histórico e reversão e escolha Restaurar quarentena.")));
        var minutes = new ComboBox { ItemsSource = new[] { 15, 30, 60, 120, 240 }, SelectedItem = preferences.CleanMinutes, MinWidth = 70 };
        auto.Children.Add(Row(Text("Intervalo em minutos", 13, Secondary), minutes, ButtonFor("Salvar", () =>
        {
            preferences.AutoClean = enabled.IsChecked == true;
            preferences.CleanMinutes = minutes.SelectedItem is int value ? value : 60;
            preferences.Save();
            nextClean = DateTime.Now.AddMinutes(preferences.CleanMinutes);
            Status.Text = preferences.AutoClean ? $"Próxima limpeza às {nextClean:HH:mm}." : "Limpeza automática desativada.";
            return Task.CompletedTask;
        })));
        var memory = Section("Liberar memória residente", "Risco moderado · funciona apenas nos processos escolhidos. As páginas são recarregadas quando o programa precisa delas, o que pode deixar a retomada mais lenta.");
        Processes(memory, true);
    }

    void AppTuner()
    {
        Heading("App Tuner", "Escaneie 15 perfis conhecidos e configure a preferência de GPU de alto desempenho por aplicativo.");
        var panel = Section("Aplicativos encontrados", appSummary ?? "A busca consulta processos, caminhos registrados e diretórios comuns.", Pale);
        panel.Children.Add(ImpactText(new("GPU", Risk.Moderate,
            "A preferência de alto desempenho pode elevar calor e consumo. Num PC com uma única GPU, o Windows pode manter a mesma GPU. Os ajustes NVIDIA se aplicam apenas a um perfil exclusivo que já exista.",
            "Use o botão Reverter no perfil ou abra Histórico e reversão.", "Reabra o aplicativo depois da alteração.")));
        panel.Children.Add(Row(ButtonFor("Escanear aplicativos", () => Act(async () =>
        {
            appMatches = await Task.Run(Apps.Scan);
            appSummary = $"{appMatches.Length} executável(is) localizado(s) em 15 perfis conhecidos.";
            Status.Text = appSummary;
            Refresh("apps");
        }), true), ButtonFor("Escolher executável", () =>
        {
            var picker = new OpenFileDialog { Filter = "Aplicativos Windows (*.exe)|*.exe", CheckFileExists = true };
            if (picker.ShowDialog(this) == true)
            {
                var match = new AppMatch(Path.GetFileNameWithoutExtension(picker.FileName), picker.FileName);
                appMatches = appMatches.Append(match).DistinctBy(app => app.Path.ToUpperInvariant()).ToArray();
                Refresh("apps");
            }
            return Task.CompletedTask;
        })));
        foreach (var match in appMatches)
        {
            var card = Section(match.Title, match.Path);
            string id = "app:" + match.Path.ToUpperInvariant();
            bool applied = journal.Has(id);
            card.Children.Add(Row(ButtonFor(applied ? "Reverter" : "Preferir GPU de alto desempenho", () => Act(async () =>
            {
                if (applied)
                {
                    await Task.Run(() => journal.Undo(id));
                    Status.Text = "Preferência restaurada.";
                }
                else
                {
                    int count = await Task.Run(() => journal.Apply(id, $"GPU · {match.Title}", [WindowsOps.Gpu(match.Path)]));
                    Status.Text = count == 0 ? "A preferência já está ativa ou pertence a outra operação." : "Preferência aplicada para a próxima abertura.";
                }
                Refresh("apps");
            }))));
            if (Nvidia.DriverPresent)
            {
                string driverId = "nvidia:" + match.Path.ToUpperInvariant();
                bool tuned = journal.Has(driverId);
                card.Children.Add(Row(ButtonFor(tuned ? "Reverter perfil NVIDIA" : "NVIDIA · preferir desempenho máximo", () => Act(async () =>
                {
                    WindowsOps.RequireAdmin();
                    if (tuned)
                    {
                        await Task.Run(() => journal.Undo(driverId));
                        Status.Text = "Perfil NVIDIA restaurado.";
                    }
                    else
                    {
                        int count = await Task.Run(() => journal.Apply(driverId, $"NVIDIA · {match.Title}", [Nvidia.PowerProfile(match.Path)]));
                        Status.Text = count == 0 ? "Perfil exclusivo indisponível ou preferência já configurada." : "Preferência do driver NVIDIA aplicada.";
                    }
                    Refresh("apps");
                }))));
            }
        }
        var driver = Section("Painéis de GPU", "Abra as preferências gráficas do Windows ou ajuste o perfil no Painel NVIDIA.");
        driver.Children.Add(Row(ButtonFor("Gráficos do Windows", () => Open("ms-settings:display-advancedgraphics")),
            ButtonFor("Painel NVIDIA", () => Open("nvcplui.exe"))));
        Section("Perfis reconhecidos", string.Join(" · ", Catalog.Apps.Select(app => app.Label)));
    }

    void Hardware()
    {
        Heading("Hardware e BIOS", "Consulte o firmware e compare a velocidade configurada da memória com a velocidade declarada pela placa.");
        var summary = Section("Inventário de hardware", hardwareSummary ?? "A consulta usa os dados SMBIOS expostos pelo Windows.", Pale);
        summary.Children.Add(Row(ButtonFor("Consultar hardware", () => Act(async () =>
        {
            hardwareSummary = await Task.Run(() => WindowsOps.PowerShell(
                "$b=Get-CimInstance Win32_BIOS;$s=Get-CimInstance Win32_BaseBoard;" +
                "'Placa-mãe · '+$s.Manufacturer+' '+$s.Product;'Firmware · '+$b.SMBIOSBIOSVersion;" +
                "Get-CimInstance Win32_VideoController | ForEach-Object {'Vídeo · '+$_.Name};" +
                "Get-CimInstance Win32_PhysicalMemory | ForEach-Object {$c=$_.ConfiguredClockSpeed;$n=$_.Speed;$r=if($c -and $n -and $c -lt $n){' · abaixo da velocidade declarada'}else{''};" +
                "'Memória '+$_.DeviceLocator+' · configurada '+$c+' / declarada '+$n+' (valores SMBIOS)'+$r}"));
            Status.Text = "Inventário atualizado.";
            Refresh("bios");
        }), true)));
        CompatibilityCard();
        var guide = Section("Abrir as opções de firmware",
            "Nas opções de recuperação do Windows, escolha Inicialização avançada, Solução de problemas, Opções avançadas e Configurações de Firmware UEFI. " +
            "Na UEFI, consulte o manual da placa para XMP, EXPO ou DOCP. Compare a configuração e a compatibilidade antes de decidir se deseja alterar.");
        guide.Children.Add(Row(ButtonFor("Abrir recuperação do Windows", () => Open("ms-settings:recovery"))));
        guide.Children.Add(ImpactText(new("Firmware", Risk.High,
            "Alterações em TPM, Secure Boot, ordem de inicialização ou memória podem causar falha de boot ou pedir a chave de recuperação do BitLocker.",
            "Consulte o manual da placa e confirme que a chave de recuperação está disponível antes de modificar o firmware. O histórico do Pulso cobre alterações feitas no Windows pelo próprio aplicativo.")));
    }

    void Recovery()
    {
        Heading("Histórico e reversão", "Restaure os valores registrados antes das mudanças feitas pelo Pulso.");
        var panel = Section("Reverter tudo", $"{journal.Entries.Count} operação(ões) no histórico · {cleaner.Count} arquivo(s) na quarentena.", Pale);
        panel.Children.Add(Row(ButtonFor("Reverter todas as alterações", () => Act(async () =>
        {
            var errors = new List<string>();
            await Task.Run(() =>
            {
                try { if (game is not null) FinishGame(); } catch (Exception error) { errors.Add(error.Message); }
                try { journal.UndoAll(); } catch (Exception error) { errors.Add(error.Message); }
                try { cleaner.Restore(); } catch (Exception error) { errors.Add(error.Message); }
            });
            Refresh("undo");
            if (errors.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, errors));
            Status.Text = cleaner.Count == 0 ? "Histórico restaurado." : "Alguns arquivos ficaram na quarentena porque o destino já está ocupado.";
        }), true), ButtonFor("Restaurar quarentena", () => Act(async () =>
        {
            int restored = await Task.Run(cleaner.Restore);
            Status.Text = $"{restored} arquivo(s) restaurado(s) · {cleaner.Count} pendente(s).";
            Refresh("undo");
        }))));
        foreach (var entry in journal.Entries.Reverse())
        {
            var card = Section(entry.Name, $"{entry.Entries.Count} valor(es) guardado(s)");
            var controls = Row(ButtonFor("Reverter", () => Act(async () =>
            {
                if (IsGameOperation(entry.Id) && game is not null)
                {
                    dismissedGames.Add(game.Game.Id);
                    await Task.Run(FinishGame);
                }
                else await Task.Run(() => journal.Undo(entry.Id));
                Status.Text = "Operação revertida.";
                Refresh("undo");
            })));
            if (!IsGameOperation(entry.Id) && entry.Id != RoutineOperation)
                controls.Children.Add(ButtonFor("Conferir e reaplicar", () => Act(async () =>
                {
                    foreach (var tweak in Catalog.Tweaks.Where(tweak => entry.Id == "tweak:" + tweak.Id && ImpactGuide.For(tweak).Risk >= Risk.High))
                        if (!ReviewChange(tweak.Name, ImpactGuide.For(tweak), "Reaplicar ajuste")) return;
                    int count = await Task.Run(() => journal.Reapply(entry.Id));
                    Status.Text = count == 0 ? "Nenhuma alteração disponível para reaplicar." : $"{count} alteração(ões) reaplicada(s).";
                })));
            card.Children.Add(controls);
        }
    }
}
