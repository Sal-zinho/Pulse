namespace Pulso;

internal enum Risk { Low, Moderate, High, Permanent }
internal record Impact(string Area, Risk Risk, string Consequence, string Recovery, string Timing = "")
{
    public string Label => Risk switch
    {
        Risk.Low => "Risco baixo",
        Risk.Moderate => "Risco moderado",
        Risk.High => "Risco alto",
        _ => "Pode ser permanente"
    };
}

internal static class ImpactGuide
{
    public const string Journal = "Desligue o ajuste aqui ou use Histórico e reversão. O Pulso repõe os valores que registrou antes de aplicar.";
    const string Login = "Pode pedir um novo login ou a reabertura do aplicativo.";
    const string System = "Sistema", Privacy = "Privacidade", Experience = "Experiência", Power = "Energia";
    static Impact Low(string area, string impact, string timing = Login) => new(area, Risk.Low, impact, Journal, timing);
    static Impact Medium(string area, string impact, string timing = Login) => new(area, Risk.Moderate, impact, Journal, timing);
    static Impact High(string area, string impact, string timing = Login, string recovery = Journal) => new(area, Risk.High, impact, recovery, timing);

    public static Impact For(Tweak tweak) => Entries[tweak.Id];
    public static readonly Impact Debloat = new("Aplicativos", Risk.Permanent,
        "Remove o aplicativo da sua conta do Windows. Configurações, downloads e dados que existam só no aplicativo podem se perder. A remoção não se estende às outras contas.",
        "A Microsoft Store pode disponibilizar o aplicativo para reinstalação. Reinstalar não restaura dados apagados ou conteúdo que não foi sincronizado.");
    public static readonly Impact Purge = new("Limpeza", Risk.Permanent,
        "Exclui de vez os arquivos já movidos para a quarentena. O espaço em disco é liberado.",
        "O Pulso consegue restaurar arquivos enquanto eles estão na quarentena. Depois de esvaziá-la, a recuperação depende de backup.");
    public static readonly Impact Network = Medium("Rede",
        "A mudança afeta a resolução de nomes no adaptador selecionado. VPNs, redes corporativas, filtros familiares e serviços locais podem depender do DNS atual.",
        "A mudança normalmente é imediata. O teste mede DNS IPv4 em milissegundos, uma métrica diferente do ping do jogo.");
    public static readonly Impact Timer = new("Temporização", Risk.Moderate,
        "Uma resolução menor pode mudar a precisão de esperas curtas. Pode elevar o consumo e a frequência de atividade do processador.",
        "Use o interruptor para encerrar a solicitação ou feche o Pulso. O controle é temporário e, nas versões modernas do Windows, vale para o processo que fez o pedido.",
        "O Windows 11 pode ignorar a solicitação quando o Pulso está minimizado ou encoberto.");

    static readonly Dictionary<string, Impact> Entries = new()
    {
        ["game-mode"] = Low(Experience, "O Windows passa a usar a preferência de Modo de Jogo. Os efeitos variam por jogo e computador."),
        ["dvr"] = Low(Experience, "A Game Bar pode deixar de manter os últimos segundos gravados. Quem usa o atalho de captura retroativa perde essa função enquanto o ajuste estiver ligado."),
        ["app-capture"] = Medium(Experience, "Desativa a preferência de captura de apps. Gravação manual e atalhos da Game Bar podem deixar de funcionar para esta conta."),
        ["game-dvr"] = Medium(Experience, "Desativa a gravação de jogos desta conta. Os vídeos que já foram salvos ficam na pasta de capturas."),
        ["notifications"] = Medium(Experience, "Avisos em faixa podem sumir, inclusive notificações de calendário, download e mensagens. Reative se depender de lembretes visuais."),
        ["keyboard-delay"] = Low(Experience, "Uma tecla segurada começa a repetir mais cedo. Pode gerar caracteres duplicados se você costuma manter teclas pressionadas. A latência do primeiro toque é uma métrica separada."),
        ["keyboard-speed"] = Low(Experience, "Aumenta a quantidade de caracteres repetidos por segundo quando a tecla fica pressionada."),
        ["mouse"] = Low(Experience, "Deixa a relação entre o movimento do mouse e o ponteiro mais uniforme. O cursor pode parecer mais lento em movimentos rápidos; jogos com entrada bruta podem usar outra configuração."),
        ["menu-delay"] = Low(Experience, "Submenus para os quais o Windows lê essa preferência abrem mais cedo quando você passa o cursor. O efeito é visual."),
        ["min-animation"] = Low(Experience, "A aparência de minimizar e restaurar janelas muda. O conteúdo das janelas é preservado."),
        ["taskbar-animation"] = Low(Experience, "Reduz algumas animações visuais da barra de tarefas. O resultado depende da versão do Explorador."),
        ["transparency"] = Low(Experience, "Elementos translúcidos passam a ter fundo opaco nos componentes do Windows que respeitam a preferência."),
        ["thumbnail"] = Low(Experience, "Pastas de fotos e vídeos exibem ícones genéricos em vez de prévias. Os arquivos continuam disponíveis."),
        ["recent"] = Low(Privacy, "Atalhos para documentos recentes podem desaparecer de listas do Windows. Reverter a preferência pode não recriar entradas antigas."),
        ["launch-tracking"] = Low(Privacy, "Listas de aplicativos mais usados podem perder personalização porque o Explorador reduz o histórico de abertura."),
        ["sync-notifications"] = Low(Experience, "Alguns avisos do provedor de sincronização somem do Explorador, entre eles ofertas e avisos informativos."),
        ["tips"] = Low(Experience, "O Windows exibe menos dicas quando essa preferência é respeitada. Útil se os avisos distraem durante o uso."),
        ["suggestions"] = Low(Experience, "Reduz uma fonte de sugestões de aplicativos no menu Iniciar. O efeito varia conforme a edição e a versão."),
        ["welcome"] = Low(Experience, "Pode ocultar a tela que apresenta recursos novos após uma atualização. A instalação da atualização segue o fluxo normal."),
        ["consumer"] = Low(Experience, "Reduz uma categoria de sugestões do Windows. Alguns anúncios e sugestões usam configurações separadas."),
        ["suggested-content"] = Low(Experience, "Reduz recomendações promocionais numa seção das Configurações. As opções do sistema continuam acessíveis."),
        ["advertising"] = Low(Privacy, "Apps que respeitam essa preferência deixam de usar o identificador de publicidade da conta. Anúncios contextuais podem continuar."),
        ["tailored"] = Low(Privacy, "Reduz a personalização com dados de diagnóstico. O Windows pode continuar coletando os dados exigidos pela configuração e pela edição."),
        ["fullscreen"] = Medium(Experience, "O modo de tela cheia, as sobreposições e a troca de janela podem se comportar de forma diferente. Compare os resultados no mesmo jogo antes de manter.", "Reabra o jogo para testar."),
        ["policy-dvr"] = Medium(System, "Afeta contas de todo o computador. Gravação ou transmissão pela Game Bar pode ficar indisponível até reverter a política."),
        ["retail"] = Low(System, "Interrompe a próxima inicialização do serviço de demonstração de loja. Em unidades que usam o modo de demonstração, conserve o serviço."),
        ["insider"] = Medium(System, "Pode interromper funções do Programa Windows Insider. Deixe desligado no Pulso se você recebe compilações de prévia."),
        ["remote-install"] = Medium(System, "Pode impedir que outro dispositivo acione pela Store uma instalação remota neste PC."),
        ["ceip"] = Low(Privacy, "Desativa apenas a tarefa Consolidator, quando presente. Outras tarefas e canais de diagnóstico continuam sujeitos às suas configurações."),
        ["appraiser"] = Medium(Privacy, "Interrompe uma tarefa que avalia compatibilidade de aplicativos. Reative antes de investigar uma atualização de versão."),
        ["office-telemetry"] = Low(Privacy, "Afeta uma tarefa do Office 2016 quando ela existe. Versões diferentes podem usar mecanismos próprios."),
        ["firefox-telemetry"] = Low(Privacy, "O Firefox pode desativar a telemetria se respeitar a política instalada. O ajuste vale para todos os perfis do navegador no PC.", "Reabra o Firefox."),
        ["power"] = Medium(Power, "Um plano mais agressivo pode elevar consumo, temperatura e ruído. Em notebook, a bateria pode acabar mais rápido.", "O plano é trocado ao aplicar."),
        ["upgrade-compat"] = High(System,
            "A opção legada destinava-se à atualização no próprio Windows com processador incompatível ou TPM 1.2. Instaladores recentes podem ignorá-la. TPM físico, Secure Boot e os demais controles do firmware continuam com o estado atual. Uma instalação em máquina incompatível pode ficar sem suporte e sem garantia de atualizações.",
            "A opção, quando reconhecida, só é consultada pelo instalador. Aplicar no Pulso não instala o Windows.",
            "O Pulso reverte o valor do Registro. Depois de instalar o Windows, o retorno à versão anterior depende da recuperação do Windows ou de um backup."),
        ["update-auto"] = High(System, "Pode impedir que correções de segurança, estabilidade e drivers cheguem automaticamente. As atualizações já instaladas permanecem. Políticas da empresa e a edição do Windows podem prevalecer.",
            "O efeito depende da próxima leitura da política pelo Windows Update. A tela do Windows Update permite conferir a situação."),
        ["error-reporting"] = Medium(Privacy, "O Windows pode enviar menos relatórios de falhas. Isso pode deixar menos material para suporte técnico identificar por que um aplicativo travou. O serviço pode continuar ativo até terminar a sessão atual."),
        ["fax-service"] = Low(System, "Envio ou recebimento de fax pelo componente legado deixa de funcionar quando o serviço parar. Computadores sem esse serviço ignoram o ajuste."),
        ["hibernate"] = High(Power, "Remove o arquivo de hibernação e pode desativar a Inicialização Rápida e a suspensão híbrida. Em notebook, a suspensão comum pode gastar bateria durante períodos longos.",
            "A liberação do arquivo é imediata quando o Windows aceita o comando.",
            "O Pulso tenta restaurar o tipo e o tamanho registrados. É preciso ter espaço em disco. Uma sessão que estava salva não pode ser recuperada pelo Pulso."),
        ["store-auto"] = Medium(System, "Aplicativos da Store podem ficar sem correções automáticas. Atualize pela Biblioteca da Store enquanto a política estiver ativa. Algumas edições podem ignorá-la."),
        ["wireless-display"] = High(System, "Impede a recepção por Projeção sem Fio neste PC quando o componente é removido. O envio para uma TV pela tecla Windows + K é uma função distinta e pode continuar disponível.",
            "O Windows pode pedir reinício. A reinstalação pode baixar arquivos do Windows Update.",
            "Use Histórico e reversão ou reinstale Projeção sem Fio em Recursos opcionais. Uma rede corporativa pode exigir que o administrador forneça os arquivos."),
        ["ntfs-access"] = Medium(System, "Ferramentas que decidem o que mover, compactar ou arquivar pela data do último acesso podem passar a tomar decisões diferentes. O horário da última modificação é independente.",
            "Reinicie o Windows para a mudança ter efeito. A reversão também pode exigir reinício, e os acessos que deixaram de ser registrados não são reconstruídos.")
    };
}
