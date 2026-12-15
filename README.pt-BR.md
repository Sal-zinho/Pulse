**English** · [Português (Brasil)](README.md)

# Pulse

Utilitário gratuito e de código aberto para Windows 10/11 x64, com recursos para sistema e jogos, perfis por jogo e por rotina, diagnósticos, ajustes revisáveis, ferramentas de limpeza e comparações de FPS medidas localmente.

> Implementação assistida por IA: OpenAI Codex, sob orientação do usuário.

## Download

Acesse [Releases](https://github.com/Sal-zinho/Pulse/releases) e baixe `Pulse-Setup-1.2.1-x64.exe`. Confira nas notas o SHA-256 e que o instalador não possui assinatura. O instalador permite escolher uma pasta, criar atalhos opcionais e desinstalar pelo Windows na conta atual. Preferências e histórico do Pulse são preservados na desinstalação.

## Funções

- Visão geral: hardware, CPU/RAM/GPU/disco, ping do gateway local, histórico da sessão e gráficos ao vivo.
- PC Boost: analisa o estado do sistema e aplica recomendações selecionadas com registro de valores para restauração.
- Modo de jogo: detecta jogos, ajusta prioridade de processo e preferência gráfica compatível com o Windows e pode solicitar o fechamento de apps escolhidos ou pausar temporariamente serviços não essenciais selecionados.
- Estimativa de FPS: compara capturas PresentMon reais do mesmo jogo no perfil padrão e otimizado. Não cria números sintéticos nem garante desempenho.
- Perfis de rotina: Estudo, Trabalho, Economia de energia e Renderização. Podem expirar ou ser encerrados manualmente; as alterações temporárias são registradas para reversão.
- App Tuner: consulta aplicativos conhecidos e preferências gráficas compatíveis do Windows/NVIDIA.
- Ajustes: 41 opções revisadas, com descrição, nível de risco, impactos, busca, filtros por categoria, verificação de estado e histórico de reversão.
- Debloat: consulta pacotes opcionais da conta atual antes de permitir a remoção selecionada.
- Memória e limpeza: analisa temporários, coloca arquivos elegíveis em quarentena recuperável, libera memória dos processos escolhidos e limpa cache DNS local.
- Rede e DNS: compara resolvedores IPv4 públicos e aplica o selecionado ao adaptador escolhido, registrando a configuração anterior.
- Timer: mede resolução de espera local e solicita a melhor resolução de timer suportada para o processo.
- Hardware e BIOS: consulta hardware, TPM e Secure Boot e abre os controles de recuperação do Windows; alterações de firmware continuam nos controles próprios do PC.
- Preferências: logo arredondada fornecida pelo usuário, animações fluidas sempre ligadas, temas claro e escuro, inglês e português e execução na bandeja ao fechar a janela.

## Risco e reversão

O Pulse identifica o impacto e explica as consequências antes de aplicar ajustes. Algumas alterações podem ter efeitos duradouros: desinstalar apps da Store pode excluir dados locais; esvaziar a quarentena apaga seu conteúdo definitivamente; desativar atualizações atrasa correções de segurança; ajustes de hibernação afetam a Inicialização Rápida; mudar DNS pode interromper VPN, filtros familiares ou redes corporativas; mudanças de timestamps NTFS não recriam os horários ignorados no período. O histórico de reversão cobre somente os valores que o Pulse consegue registrar. Ele não recupera dados excluídos, metadados históricos, mudanças de firmware nem reverte atualização de versão do Windows. Leia os detalhes de impacto dentro do app e este guia antes de aplicar ajustes de impacto alto.

A estimativa de FPS precisa de capturas no mesmo jogo e em cenas, resolução e qualidade comparáveis. Ela apresenta medições observadas e não prevê a capacidade do hardware quando não há uma linha de base.

## Compilação

Requisitos: Windows 10/11 x64 e SDK do .NET 8.

```powershell
dotnet publish Pulse.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o dist
Copy-Item PresentMon.exe,PresentMon-LICENSE.txt dist\
```

O PresentMon 2.4.1 distribuído é a versão da Intel sob licença MIT. Copyright e licença estão em `PresentMon-LICENSE.txt`. Para compilar o instalador, instale NSIS 3.13 e compile `Pulse-Installer.nsi`, fornecendo a pasta de payload e `Assets\Pulse.ico` de acordo com as definições `PAYLOAD`, `ICON` e `OUTPUT` do script. O instalador publicado não é assinado.

## Autoria

O código e a implementação original do Pulse neste workspace foram preparados com assistência do OpenAI Codex, sob orientação do usuário. O app é uma implementação independente e utiliza a identidade original Pulse e a marca fornecida. PresentMon é um componente separado da Intel, distribuído com sua licença.

## Idiomas

- English: [README.md](README.md)
- Português (Brasil): [README.pt-BR.md](README.pt-BR.md)
- Notas bilíngues da versão 1.2.1: [RELEASE_NOTES_1.2.1.md](RELEASE_NOTES_1.2.1.md)
- Relatório detalhado dos testes: [Pulse-1.2.1-relatorio-testes.md](Pulse-1.2.1-relatorio-testes.md)
