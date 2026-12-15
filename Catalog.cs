namespace Pulso;

internal static class Catalog
{
    const string Explorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    const string Delivery = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    public static readonly Change Notifications = WindowsOps.Reg(
        @"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", "0");
    public static readonly Change Keyboard = WindowsOps.Reg(@"Control Panel\Keyboard", "KeyboardDelay", "0", "String");
    public static readonly Change GameMode = WindowsOps.Reg(@"Software\Microsoft\GameBar", "AutoGameModeEnabled", "1");

    static Change Reg(string path, string name, string value = "0", bool machine = false) =>
        WindowsOps.Reg(path, name, value, machine: machine);
    static Change Service(string name) => new("service", "Start", $@"SYSTEM\CurrentControlSet\Services\{name}", "4", "DWord", true);
    static Change Task(string path, string name) => new("task", name, path, "disabled", "task", true);
    static Tweak Setting(string id, string title, string description, Change change, bool boost = false, bool advanced = false) =>
        new(id, title, description, [change], boost, advanced);

    public static readonly Tweak[] Tweaks =
    [
        Setting("game-mode", "Modo de Jogo do Windows", "Ativa a preferência de otimização de jogos do Windows.", GameMode, true),
        Setting("dvr", "Captura de jogos em segundo plano", "Desliga a captura em segundo plano da Game Bar.", Reg(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled"), true),
        Setting("app-capture", "Captura pela Xbox Game Bar", "Desativa a captura de aplicativos pela Game Bar.", Reg(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled")),
        Setting("game-dvr", "Gravação do Game DVR", "Desabilita a configuração de gravação do usuário.", Reg(@"System\GameConfigStore", "GameDVR_Enabled")),
        Setting("notifications", "Silenciar notificações", "Desativa os avisos em forma de toast para este usuário.", Notifications),
        Setting("keyboard-delay", "Repetição do teclado · início", "Reduz o tempo até começar a repetir uma tecla mantida pressionada.", Keyboard),
        Setting("keyboard-speed", "Repetição do teclado · velocidade", "Ajusta a taxa de repetição do teclado para o valor máximo.", WindowsOps.Reg(@"Control Panel\Keyboard", "KeyboardSpeed", "31", "String")),
        new("mouse", "Aceleração do mouse", "Desativa a aceleração do ponteiro no Windows.",
            [WindowsOps.Reg(@"Control Panel\Mouse", "MouseSpeed", "0", "String"), WindowsOps.Reg(@"Control Panel\Mouse", "MouseThreshold1", "0", "String"),
             WindowsOps.Reg(@"Control Panel\Mouse", "MouseThreshold2", "0", "String")]),
        Setting("menu-delay", "Tempo dos menus", "Abre submenus do Windows depois de 150 ms.", WindowsOps.Reg(@"Control Panel\Desktop", "MenuShowDelay", "150", "String")),
        Setting("min-animation", "Animação ao minimizar", "Desativa animações de minimizar e restaurar janelas.", WindowsOps.Reg(@"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0", "String")),
        Setting("taskbar-animation", "Animações da barra de tarefas", "Desliga animações da barra de tarefas.", Reg(Explorer, "TaskbarAnimations")),
        Setting("transparency", "Transparência", "Desativa os efeitos de transparência da interface.", Reg(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency"), true),
        Setting("thumbnail", "Miniaturas no Explorador", "Mostra ícones no lugar de miniaturas para evitar sua geração.", Reg(Explorer, "IconsOnly", "1")),
        Setting("recent", "Arquivos recentes", "Desativa o histórico de documentos recentes nas listas do Windows.", Reg(Explorer, "Start_TrackDocs")),
        Setting("launch-tracking", "Histórico de abertura de apps", "Desativa o rastreamento de abertura de aplicativos pelo Explorador.", Reg(Explorer, "Start_TrackProgs")),
        Setting("sync-notifications", "Promoções no Explorador", "Oculta avisos de sincronização, incluindo algumas ofertas da Microsoft.", Reg(Explorer, "ShowSyncProviderNotifications"), true),
        Setting("tips", "Dicas do Windows", "Desativa sugestões e dicas do sistema.", Reg(Delivery, "SoftLandingEnabled"), true),
        Setting("suggestions", "Sugestões no menu Iniciar", "Desativa sugestões de aplicativos do provedor de conteúdo.", Reg(Delivery, "SystemPaneSuggestionsEnabled")),
        Setting("welcome", "Boas-vindas após atualizações", "Desativa a experiência de boas-vindas após atualizações.", Reg(Delivery, "SubscribedContent-310093Enabled")),
        Setting("consumer", "Sugestões personalizadas", "Desativa uma categoria de sugestões promocionais do Windows.", Reg(Delivery, "SubscribedContent-338388Enabled")),
        Setting("suggested-content", "Conteúdo sugerido nas Configurações", "Desativa recomendações comerciais nas Configurações.", Reg(Delivery, "SubscribedContent-338393Enabled")),
        Setting("advertising", "Identificador de publicidade", "Desliga o identificador de publicidade para o usuário.", Reg(@"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled")),
        Setting("tailored", "Experiências personalizadas", "Desativa experiências personalizadas baseadas em dados de diagnóstico.", Reg(@"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled")),
        Setting("fullscreen", "Otimizações de tela cheia", "Altera a preferência FSE do usuário. Compare por jogo antes de manter.", Reg(@"System\GameConfigStore", "GameDVR_FSEBehaviorMode", "2"), advanced: true),
        Setting("policy-dvr", "Política de gravação", "Aplica a política de gravação no computador inteiro.", Reg(@"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", machine: true), advanced: true),
        Setting("retail", "Serviço de demonstração", "Desabilita a inicialização futura do modo de demonstração de loja.", Service("RetailDemo"), advanced: true),
        Setting("insider", "Serviço Windows Insider", "Desabilita a inicialização futura do serviço Insider. Use somente se não participar do programa.", Service("wisvc"), advanced: true),
        Setting("remote-install", "Instalação remota da Store", "Desabilita a inicialização futura do serviço PushToInstall.", Service("PushToInstall"), advanced: true),
        Setting("ceip", "Telemetria · CEIP", "Desabilita o agendamento Consolidator quando a tarefa existe.", Task(@"\Microsoft\Windows\Customer Experience Improvement Program\", "Consolidator"), advanced: true),
        Setting("appraiser", "Telemetria · Appraiser", "Pausa a tarefa de compatibilidade. Reative antes de avaliar uma atualização de versão.", Task(@"\Microsoft\Windows\Application Experience\", "Microsoft Compatibility Appraiser"), advanced: true),
        Setting("office-telemetry", "Telemetria · Office", "Desabilita a tarefa de telemetria do Office 2016 quando instalada.", Task(@"\Microsoft\Office\", "OfficeTelemetryAgentLogOn2016"), advanced: true),
        Setting("firefox-telemetry", "Telemetria · Firefox", "Aplica a política DisableTelemetry do Firefox.", Reg(@"SOFTWARE\Policies\Mozilla\Firefox", "DisableTelemetry", "1", true), advanced: true),
        Setting("power", "Plano de alto desempenho", "Ativa uma cópia do plano do Windows. Pode aumentar o consumo de energia.", WindowsOps.Power(), advanced: true),
        Setting("upgrade-compat", "Compatibilidade de atualização do Windows 11", "Registra a opção legada de atualização para instaladores que a reconhecem.", Reg(@"SYSTEM\Setup\MoSetup", "AllowUpgradesWithUnsupportedTPMOrCPU", "1", true), advanced: true),
        Setting("update-auto", "Desativar atualizações automáticas do Windows", "Aplica a política que desativa a atualização automática, inclusive de segurança.", Reg(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoUpdate", "1", true), advanced: true),
        new("error-reporting", "Desativar relatórios de erros", "Desativa a política de relatórios de falhas e a próxima inicialização do serviço Windows Error Reporting.",
            [Reg(@"SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting", "Disabled", "1", true), Service("WerSvc")], Advanced: true),
        Setting("fax-service", "Desativar serviço de Fax", "Impede a próxima inicialização do serviço de fax legado, quando instalado.", Service("Fax"), advanced: true),
        Setting("hibernate", "Desativar hibernação", "Libera o arquivo de hibernação no disco e desativa as funções que dependem dele.",
            new("hibernate", "Hibernação", "", "off", "hibernate", true), advanced: true),
        Setting("store-auto", "Desativar atualizações automáticas da Store", "Aplica a política de atualização automática dos aplicativos da Microsoft Store.",
            Reg(@"SOFTWARE\Policies\Microsoft\WindowsStore", "AutoDownload", "2", true), advanced: true),
        Setting("wireless-display", "Remover recepção de projeção Miracast", "Remove o recurso opcional Projeção sem Fio usado para receber a imagem de outro dispositivo.",
            new("wireless-display", "Projeção sem Fio", "", "NotPresent", "wireless-display", true), advanced: true),
        Setting("ntfs-access", "Desativar registro de último acesso no NTFS", "Impede que o NTFS atualize o horário de último acesso a arquivos e pastas.",
            new("ntfs-access", "Último acesso NTFS", "", "1", "ntfs-access", true), advanced: true)
    ];

    public static readonly (string Label, string Executable)[] Apps =
    [
        ("Chrome", "chrome.exe"), ("Edge", "msedge.exe"), ("Firefox", "firefox.exe"), ("Brave", "brave.exe"),
        ("Opera", "opera.exe"), ("Vivaldi", "vivaldi.exe"), ("Discord", "discord.exe"), ("Spotify", "spotify.exe"),
        ("OBS Studio", "obs64.exe"), ("VLC", "vlc.exe"), ("Teams", "ms-teams.exe"), ("Zoom", "zoom.exe"),
        ("Microsoft Store", "WinStore.App.exe"), ("Terminal do Windows", "WindowsTerminal.exe"), ("Painel NVIDIA", "nvcplui.exe")
    ];

    public static readonly string[] GameNames =
    [
        "cs2", "VALORANT-Win64-Shipping", "FortniteClient-Win64-Shipping", "r5apex", "r5apex_dx12", "cod",
        "League of Legends", "GTA5", "GTA5_Enhanced", "Minecraft.Windows", "RobloxPlayerBeta", "Overwatch",
        "RainbowSix", "RocketLeague", "eldenring", "ForzaHorizon5", "Marvel-Win64-Shipping", "Cyberpunk2077"
    ];
    public static bool Protected(string name) =>
        new[] { "anticheat", "battleye", "vanguard", "vgc", "vgtray", "faceit", "steam", "epicgameslauncher", "riotclient",
            "battle.net", "crash", "explorer", "pulso", "pulse", "presentmon", "services", "svchost", "csrss", "winlogon", "dwm", "lsass", "system" }
        .Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase));
}
