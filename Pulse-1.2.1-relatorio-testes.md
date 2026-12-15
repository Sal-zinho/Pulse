# Relatório de testes do Pulse 1.2.1

Testes em Windows 11 x64, build 26300. O instalador é para a conta atual. O executável e o desinstalador foram testados em uma pasta de teste com arquivo independente.

| Área | Verificação | Resultado |
| --- | --- | --- |
| Assistente de instalação | Escolha da pasta com espaços pelo assistente e ativação do atalho de área de trabalho. | Pasta personalizada registrada. Os atalhos da área de trabalho e do Menu Iniciar apontaram para o executável instalado. |
| Registro e desinstalação | Entrada de aplicativos do Windows e execução do comando de desinstalação registrado. | O item, os arquivos instalados e ambos os atalhos foram removidos. O arquivo independente na pasta e as preferências foram preservados. |
| Aparência e navegação | Troca de idioma entre português e inglês e de tema entre claro e escuro na cópia instalada. | Fluxos concluídos. A logo arredondada foi embutida no app, no instalador e no ícone dos atalhos. |
| Bandeja do Windows | Fechar a janela e reabrir pela segunda execução do atalho. | O mesmo processo permaneceu ativo e restaurou a janela. |
| Detecção de jogos | Processo de teste reconhecido pelo perfil automático com o Pulse na bandeja. | A prioridade subiu para Acima do normal e voltou ao estado anterior quando o Pulse foi encerrado. O histórico temporário foi limpo. |
| Perfis | Navegação pelos perfis de Estudo, Trabalho, Economia de energia e Renderização. Alteração de opção de um jogo sem salvar. | Controles, textos e estados conferidos. |
| Estimativa de FPS | Painel no app e cálculo com amostras controladas de referência, sessões otimizadas e outro jogo. | Testado com 100 FPS de referência e amostras otimizadas de 120 e 130 FPS. Resultado de 125 FPS e diferença de 25%. A ausência de referência omitiu a estimativa. |
| Registro e reversão | Aplicar, reaplicar, reverter uma parte e reverter tudo usando uma chave de teste isolada. | Valores e tipos originais restaurados. |
| Ajustes e PC Boost | Consulta de recomendações, revisão de riscos, cancelamento de um ajuste de alto risco e cobertura de 41 descrições em português e inglês. | Consultas concluídas. A ação de alto risco foi cancelada, sem aplicar a mudança. |
| Rede | Consulta aos 10 provedores DNS. | 9 responderam nesta rede. Alternate DNS atingiu o tempo limite, e o Pulse exibiu a ausência de resposta. |
| Limpeza, memória, Timer | Busca de temporários, mover, restaurar e apagar arquivos de teste, leitura de métricas e solicitação temporária do Timer. | A quarentena atuou somente nos arquivos de teste elegíveis. A solicitação de Timer foi aberta e liberada. |
| App Tuner, Debloat e BIOS | Escaneamento de apps, inventário de hardware e consultas de TPM e Secure Boot. | Fluxos de leitura concluídos. |

A validação de FPS foi feita com amostras controladas. Partidas reais, privilégios de captura do PresentMon em jogo, remoção real de apps, pausa de serviços, troca real de DNS, planos de energia com administrador, ajustes NVIDIA e firmware ficaram fora do ensaio operacional. Essas ações podem depender do hardware, da edição do Windows e das permissões da máquina.

## Arquivo

SHA-256 do instalador **Pulse-Setup-1.2.1-x64.exe**

~~~text
FF489B884DDB5B6F8BA5ADBCFA1715E3EEC7F88E53F6375817CF13D3058348C7
~~~

O instalador foi compilado com [NSIS 3.13](https://nsis.sourceforge.io/Download) e está sem assinatura digital. As preferências, o histórico e os relatórios permanecem após a desinstalação. Para restaurar ajustes do Windows antes de remover o Pulse, use **Histórico e reversão** dentro do aplicativo.

## Logo

Arquivo **Pulse-logo-arredondada.png**. O gerador de imagens integrado foi usado para editar a logo enviada, com transparência nos cantos. O prompt utilizado foi:

> Edit the supplied Pulse logo only by masking the dark background tile into a square with professionally rounded, symmetrical corners, radius about 20% of the tile side. The four corners outside the tile must have real alpha transparency. Preserve the exact position, proportions, geometry, colors and thickness of the lime green pulse-line and arrow artwork on the supplied image, and keep the whole dark green tile background and its subtle shading inside the rounded mask as close to the reference as possible. Keep the tile close to the square canvas edges with consistent tiny padding. Remove the faint outer white border of the reference. Flat front-on app icon, no added text, outlines, glow, shadows, decorative elements or redesign.
