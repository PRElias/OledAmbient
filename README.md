# OledAmbient

Aplicativo ambiente para Windows 11, orientado a OLED: vídeo em loop, relógio, uso/temperatura da CPU e GPU, uso de memória, espectro sonoro e manchetes alternadas com histórico local de links. O tema padrão é original, escuro e discreto. Não depende do Wallpaper Engine, de um navegador aberto, serviço de IA ou microfone. As notícias usam feeds RSS públicos e podem ser desativadas.

> A compilação e a publicação foram validadas no Windows. A disponibilidade dos sensores varia conforme o hardware e os drivers. O modo demo é explicitamente identificado e usa dados simulados.

## 1. Pré-requisitos

- Windows 11 x64 recomendado; teste inicial em x64. ARM64 não foi validado, especialmente os drivers de sensores.
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), incluindo Desktop Runtime e ASP.NET Core Runtime para execução framework-dependent. IDE opcional: Visual Studio com suporte ao .NET 10 e ao desenvolvimento desktop .NET, ou VS Code.
- [Microsoft Edge WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/), normalmente presente no Windows 11. Instale se o WebView2 não inicializar.
- Acesso ao NuGet para o primeiro restore. A interface é servida localmente; com notícias habilitadas, o servidor consulta os feeds configurados pela internet. Com `showNews: false`, essas consultas são desativadas.
- Dependências fixadas no projeto: [LibreHardwareMonitorLib 0.9.6](https://www.nuget.org/packages/LibreHardwareMonitorLib/0.9.6), [NAudio 2.2.1](https://www.nuget.org/packages/NAudio/2.2.1), [Microsoft.Web.WebView2 1.0.2903.40](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.2903.40). São versões explícitas para reprodutibilidade, não necessariamente as mais recentes. Verifique atualizações antes de distribuir o projeto.
- A leitura de certos sensores pode exigir privilégios de administrador e/ou depender do driver suportado pelo LibreHardwareMonitor. A versão 0.9.6 utiliza PawnIO para acesso de baixo nível: quando necessário, consulte a documentação oficial do [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) e do [PawnIO](https://pawnio.eu/) sobre instalação e compatibilidade. O aplicativo não instala o driver automaticamente. Não desative proteções do Windows para fazê-los funcionar.

## 2. Executar pelo terminal

Extraia o ZIP em uma pasta local (por exemplo, `C:\Projetos\OledAmbient`); entre na pasta que contém OledAmbient.sln. No PowerShell:

```powershell
dotnet restore
dotnet build -c Release

# Interface em janela, com dados fictícios, sem inicializar sensores ou captura:
dotnet run --project src/OledAmbient.Screensaver -c Release -- --demo --windowed

# Monitoramento real em janela:
dotnet run --project src/OledAmbient.Screensaver -c Release -- --windowed

# Janela sem bordas ocupando o monitor configurado, dados reais:
dotnet run --project src/OledAmbient.Screensaver -c Release -- /s
```

Na janela sem bordas que ocupa o monitor configurado, mova o mouse mais de 6 pixels para encerrar depois de aproximadamente 1,4 s de tolerância. Cliques e teclas recebidos pela janela também a fecham; Esc funciona no modo janela. No modo automático, o observador detecta atividade em qualquer tela. A exibição usa DISPLAY1 por padrão; ajuste `monitorNumber` para seu computador. Não é um desktop wallpaper.

### Somente o servidor/site local

```powershell
dotnet run --project src/OledAmbient.Server -c Release -- --demo
# Remova --demo para sensores reais.
```

Abra a URL `http://127.0.0.1:PORTA` impressa no console. F11 para tela cheia do navegador; Ctrl+C no console para interromper a captura/servidor. O modo navegador não fecha a aba ao movimentar o mouse e não é acionado pelo temporizador de inatividade do Windows. Não há CDN. Cada processo escolhe uma porta dinâmica e escuta somente IPv4 loopback; o endereço muda quando reiniciado.

## 3. Configuração

Na primeira execução, o aplicativo cria `%LOCALAPPDATA%\OledAmbient\settings.json`. Edite e reinicie. Também pode executar:

```powershell
dotnet run --project src/OledAmbient.Screensaver -- --config
```

| Chave | Padrão | Efeito |
|---|---:|---|
| monitorNumber | 1 | Sufixo do dispositivo de vídeo interno (DISPLAY1 por padrão). Pode diferir da identificação nas configurações de tela do Windows. Se não estiver conectado, usa o monitor principal. Aplica-se à janela sem bordas que ocupa o monitor; `--windowed` mantém seu posicionamento padrão. |
| monitorDeviceId | vazio | Identificador de interface do monitor, independente do número DISPLAY. Tem prioridade sobre `monitorNumber`; mantenha o valor real apenas nas configurações locais. |
| monitorWidth / monitorHeight | 0 | Resolução usada como alternativa se a interface mudar. Só escolhe por resolução quando há exatamente uma tela correspondente. Com identidade ou resolução configurada, não volta automaticamente ao principal quando o alvo está indisponível. |
| videoPath | vazio | Caminho absoluto de MP4 (H.264 recomendado) ou WebM local. Vazio usa o vídeo incluso; caminho inválido usa o exemplo e informa a falha. |
| brightness | 0.55 | Opacidade de toda a composição sobre preto; 0,05 a 1, não altera brilho físico. |
| videoOpacity | 0.4 | Intensidade do vídeo, 0 a 1. Use 0 para fundo preto. |
| fps | 30 | Limita desenho do canvas, 10 a 60. O vídeo tem FPS próprio. |
| shiftSeconds | 60 | Intervalo do deslocamento dos widgets; 10 a 3600. |
| shiftPixels | 80 | Raio máximo configurado; 0 a 200, limitado ao espaço da tela. |
| blackoutMinutes | 0 | Blackout interno opcional: 0 desativa (padrão); 1 a 120 minutos deixam a composição preta e pausam vídeo/animações. Prefira o protetor e o desligamento de tela do Windows. |
| showClock / showHardware / showAudio | true | Ativa cada conjunto de elementos; desativar hardware/áudio evita sua captura. |
| showNews | true | Exibe manchetes sem imagens, sem interação, e mantém histórico dos links apresentados. Desativar evita as consultas aos feeds. |
| newsSeconds | 15 | Intervalo de alternância de manchetes; 5 a 120 segundos. |
| newsRefreshMinutes | 15 | Intervalo de atualização dos feeds; 5 a 120 minutos. O cache evita novas consultas a cada abertura. |
| demo | false | Simulação, sem consultar hardware ou áudio. |

Exemplo: `"videoPath": "D:\\Wallpapers\\meu-video.mp4"` (duas barras invertidas por separador em JSON). Também aceita variáveis de ambiente como %USERPROFILE%. O vídeo é sempre mudo: a visualização responde ao áudio **já reproduzido** pelo Windows. O arquivo `settings.example.json` é somente um modelo; ajuste o caminho.

Para evitar que uma reinicialização ou troca de porta selecione outra tela, prefira `monitorDeviceId` e configure também `monitorWidth`/`monitorHeight` como alternativa. Consulte os identificadores e resoluções com `dotnet run --project tests/MonitorPlacement -c Release -- --list-json`. Se o monitor escolhido não estiver disponível, o observador aguarda sua conexão; ele não abre no notebook por engano. A identificação exata prevalece mesmo se a resolução mudar; a alternativa por resolução exige uma correspondência única.

## 4. Publicar e iniciar pela área de trabalho

```powershell
.\tools\publish.ps1
# Opcional: incluir runtimes do .NET (WebView2 ainda é necessário):
.\tools\publish.ps1 -SelfContained
```

A publicação fica em `artifacts\win-x64\`. O script inclui a interface e o vídeo de exemplo e gera o executável com ícone e uma cópia do apphost com extensão `.scr`. Mantenha a **pasta completa** em um local permanente: o executável precisa das DLLs, .runtimeconfig.json, .deps.json e wwwroot adjacentes. Crie na área de trabalho um atalho para `OledAmbient.Screensaver.exe`; não mova somente o executável. Não copie apenas o .scr para System32.

### Integração opcional com o protetor de tela do Windows

Esse modo pode escurecer os demais monitores. Para mantê-los normais, use o observador de inatividade descrito abaixo.

1. Teste o executável publicado com `--demo --windowed` e depois com `/s`.
2. Execute `OledAmbient.scr /s` para verificar a ativação e a saída.
3. Clique com o botão direito no arquivo .scr no Explorador (Mostrar mais opções, se necessário) e escolha **Instalar**, se disponível. Alternativamente abra a caixa de proteção de tela do Windows com `control desk.cpl,,@screensaver` e selecione OledAmbient se listado. Alguns ambientes podem bloquear .scr externos. Publicar ou abrir o executável não altera o Registro; os scripts opcionais de ativação alteram preferências do usuário, conforme descrito abaixo.
4. Escolha o tempo de espera e habilite, nas configurações do Windows, exibir a tela de logon ao retomar se desejar bloqueio de sessão. O aplicativo não implementa bloqueio/autenticação.
5. Teste a ativação por inatividade antes de confiar no funcionamento.

Argumentos: `/s` = janela sem bordas do tamanho do monitor; `/c` ou `--config` = editar configurações (Bloco de Notas); `/p` = sai sem abrir janela (prévia embutida do painel de controle **não implementada**). Executar sem argumento abre a janela sem bordas do tamanho do monitor. `--demo` e `--windowed` podem ser combinados. Outros monitores não são cobertos.

### Ativar somente no OLED após 30 segundos

Depois de publicar, execute na raiz do projeto:

```powershell
.\tools\enable-idle.ps1
```

Esse é o modo recomendado para manter as outras telas normais. Um processo sem janela observa a inatividade de mouse e teclado. Após 30 segundos, abre o OledAmbient na tela configurada, no desktop normal; qualquer atividade fecha a janela. A próxima ativação aguarda outro período sem uso. A exibição usa uma janela sem bordas do tamanho do OLED, sem modo exclusivo, acima das janelas normais enquanto está aberta, sem ativar a janela ou focar o WebView. Ao abrir, move o cursor uma única vez para o centro do monitor principal; o cursor continua visível e livre. A tolerância inicial de 1,4 segundo evita que o reposicionamento encerre a exibição. O modo `--windowed` mantém o posicionamento do cursor. A interoperabilidade com Mouse Without Borders deve ser conferida na sessão real. As configurações de vídeo e widgets continuam em `%LOCALAPPDATA%\OledAmbient\settings.json`.

Com `showHardware` habilitado, o observador inicializa os sensores uma vez e mantém sua instância entre as exibições. As janelas recebem os dados por um pipe local restrito ao usuário atual, sem reabrir ou fechar os drivers a cada ativação. Após a leitura inicial, só há novas consultas quando uma janela solicita dados, no máximo uma vez por segundo; não há consultas periódicas com a tela fechada. A captura de áudio continua limitada à janela de exibição e não é mantida no observador.

Essa separação evita os ciclos repetidos de inicialização/encerramento de sensores que podem provocar engasgos de áudio em alguns drivers. Iniciar ou parar o próprio observador ainda carrega ou libera os sensores uma vez. Se o serviço compartilhado estiver indisponível, os indicadores mostram indisponibilidade, sem tentar inicializar outros drivers na janela. Abrir o app manualmente usa o mesmo serviço quando o observador está ativo; uma execução avulsa sem observador mantém sensores próprios.

O script registra o observador em `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` para iniciar no próximo logon do usuário e também o inicia imediatamente. Ele preserva as preferências de proteção de tela e energia do Windows. Se uma versão anterior tiver selecionado o `.scr` do OledAmbient, o script tenta restaurar o protetor anterior usando `artifacts\screensaver-settings.backup.json`. Mantenha a pasta publicada no mesmo local. `-Disable` para o observador e remove sua entrada de inicialização, sem alterar essas preferências.

O funcionamento é em duas etapas: o OledAmbient abre após seu intervalo curto de inatividade; quando chega a vez do protetor configurado no Windows, fecha sua janela e deixa o protetor nativo assumir os monitores. O observador não abre outra janela enquanto o protetor, o bloqueio de sessão ou o desligamento/escurecimento de tela do Windows estiverem ativos. Ele lê as preferências atuais do Windows, sem fixar outro tempo nem substituir o protetor escolhido. Se a proteção de tela estiver desativada no Windows, não solicita sua ativação.

Para remover o blackout de 15 minutos de configurações antigas sem modificar as demais preferências do app:

```powershell
.\tools\enable-idle.ps1 -DisableBlackout
```

Com `blackoutMinutes: 0`, a composição não fica preta por um temporizador interno. O desligamento físico e o bloqueio continuam sob controle do Windows. Transições de abertura e devolução do controle são registradas em `%LOCALAPPDATA%\OledAmbient\lifecycle.log`, para diagnóstico.

```powershell
# Outro intervalo:
.\tools\enable-idle.ps1 -IdleSeconds 60
# Parar e remover a inicialização automática (também antes de republicar):
.\tools\enable-idle.ps1 -Disable
```

O argumento `--idle=30` executa o observador; `--stop-idle` solicita sua parada. O argumento `/s` e o atalho do executável continuam abrindo a janela imediatamente. Para usar a integração nativa do Windows, há também `tools\enable-screensaver.ps1`, mas ela escurece os outros monitores.

### Manchetes e histórico dos links

As manchetes alternam a cada 15 segundos, com fonte, autoria quando disponível no RSS e data de publicação. Não há imagens nem links clicáveis na tela: o comportamento de encerrar por atividade continua igual. A alternância para durante o blackout e quando a página não está visível. O modo demo não consulta feeds nem registra notícias reais.

**A tela tem prioridade sobre as notícias.** Rede indisponível, timeout, feed inválido ou falha no cache/histórico não fecham a janela nem interrompem relógio, vídeo, áudio ou blackout. As consultas e gravações ficam em segundo plano; a interface consulta somente o catálogo em memória. O módulo visual de notícias é separado do restante da tela. Em caso de falha, mantém as manchetes disponíveis ou fica sem notícias. Se não for possível gravar no disco, os registros desse período podem não ser salvos, mas a exibição continua.

### Personalizar as fontes RSS

Na primeira abertura com notícias habilitadas, o aplicativo tenta criar `%LOCALAPPDATA%\OledAmbient\news-sources.json` com as três fontes iniciais. Edite esse arquivo para adicionar, remover ou desativar fontes; as alterações são aplicadas na **próxima abertura da janela**. O arquivo `news-sources.example.json` no repositório serve como modelo e não é a configuração ativa.

Cada fonte precisa de `feedUrl`; `name` define o crédito mostrado na tela. Por exemplo, substitua a URL ilustrativa abaixo pelo feed escolhido:

```json
[
  {
    "name": "Minha fonte de notícias",
    "feedUrl": "https://example.org/rss.xml",
    "enabled": true
  }
]
```

`enabled: false` desativa uma fonte sem removê-la. `articleHost` é opcional: se definido, aceita apenas links de matérias nesse domínio; omita-o para feeds que distribuam links de outros domínios. Use nomes distintos. O `id` é opcional; mantenha `agencia-brasil` nessa fonte para preservar a exclusão da seção Parceiros. Há suporte a RSS e Atom, URLs HTTP/HTTPS e redirecionamentos. Verifique se o veículo permite reutilizar suas manchetes com os créditos apropriados.

São consideradas até 32 entradas, com no máximo três consultas simultâneas, limite de tamanho e timeout por feed. Entradas inválidas são ignoradas individualmente. Se o arquivo de fontes inteiro estiver malformado ou não puder ser lido, as notícias ficam desativadas naquela abertura e a tela continua funcionando. Uma lista vazia `[]` desativa todas as fontes. Alterar a lista invalida o cache anterior de feeds para evitar mostrar fontes removidas; o histórico de notícias já apresentadas é preservado.

O arquivo `%LOCALAPPDATA%\OledAmbient\news-history.json` armazena até **1.000 links distintos efetivamente apresentados**, com `title`, `url`, `source`, `author`, `publishedAt`, `firstShownAt`, `lastShownAt` e `showCount`. A ordem é da exibição mais recente para a mais antiga. Repetições atualizam o registro e a contagem; ao exceder o limite, sai o link há mais tempo sem aparecer. As datas no JSON usam ISO 8601. Abra o arquivo no editor e copie o campo `url` da notícia desejada para seu navegador.

O arquivo separado `news-feed-cache.json`, na mesma pasta, guarda os itens recebidos dos feeds; receber uma notícia não a inclui no histórico de exibição. Sem conexão, o aplicativo tenta usar o cache ou as notícias já apresentadas, mantendo a data original. Ambos os arquivos são locais e estão no `.gitignore`. As gravações do histórico são sincronizadas entre processos e substituem o arquivo após a escrita. Um JSON inválido é preservado em uma cópia `.corrupt-*` antes de ser recriado.

Fontes iniciais, com crédito preservado e link original no histórico:

| Fonte | RSS | Condições publicadas pela fonte |
|---|---|---|
| Agência Brasil | [Últimas notícias](https://agenciabrasil.ebc.com.br/rss/ultimasnoticias/feed.xml) | A [EBC](https://www.ebc.com.br/sobre/sala-de-imprensa) informa reprodução gratuita para fins não comerciais, com crédito, e ressalva material de terceiros. O leitor exclui links da seção Parceiros; conteúdos de terceiros podem ter condições próprias. |
| Câmara dos Deputados | [Últimas notícias](https://www.camara.leg.br/noticias/rss/ultimas-noticias) | Os [termos do portal](https://www2.camara.leg.br/termo-de-uso-e-politica-de-privacidade/termos-gerais) permitem reprodução com fonte e autoria quando houver, citando trechos entre aspas. |
| Agência Senado | [Notícias](https://www12.senado.leg.br/noticias/rss) | A [política de uso](https://www12.senado.leg.br/assessoria-de-imprensa/noticias/politica-de-uso) permite reprodução sem descaracterizar o conteúdo, com crédito à agência e ao autor. |

Os termos do aplicativo não substituem os direitos dos veículos sobre as notícias. Para redistribuição comercial, confira as condições de cada fonte, especialmente as da EBC.

## 5. Organização e personalização

```
OledAmbient.sln
src/
  OledAmbient.Core/         # configurações, sensores e FFT
  OledAmbient.Server/       # Kestrel, SignalR, streaming do vídeo
  OledAmbient.Screensaver/  # janela WPF, WebView2 e integração /s /c
  OledAmbient.Web/          # HTML, CSS, JS, vídeo de exemplo
tools/                      # publicação e gerador opcional de vídeo
tests/                      # testes de inatividade, monitores e cliente SignalR
```

Fluxo: LibreHardwareMonitor (1 Hz) + NAudio WASAPI (FFT 20 Hz) → serviço ASP.NET Core → Hub SignalR → WebSocket local → DOM e canvas → WebView2. O processo WPF inicia seu próprio servidor e o encerra ao fechar. O servidor também pode ser executado separadamente. O frontend usa um cliente SignalR JSON pequeno, sem npm, que implementa handshake, ping, recepção de eventos e reconexão; não é a biblioteca oficial completa e não oferece long polling nem invocação remota.

Edite `src/OledAmbient.Web/index.html` para mudar estrutura, `ambient.css` para cores e posições e `ambient.js` para lógica e visualizador. Recompile para copiar ao diretório de saída, ou edite os arquivos em `wwwroot` de uma publicação e reinicie. O vídeo de exemplo é um loop procedural original de 12 segundos sem áudio. Para regenerá-lo (opcional): Python 3, numpy e ffmpeg; execute `python tools/generate_sample.py`. Não são necessários para compilar ou executar o app.

O ícone fica em `src/OledAmbient.Screensaver/Assets/`. Para regenerar os arquivos `.ico` e `.png` a partir do desenho, execute `tools/generate-icon.ps1` no Windows e publique novamente.

### API

- GET `/api/config`: configurações visuais e estado do vídeo, sem divulgar o caminho local.
- GET `/api/video`: vídeo configurado, com HTTP Range.
- GET `/api/news`: manchetes disponíveis, sem HTML, imagens ou corpo das matérias.
- POST `/api/news/shown`: confirma a apresentação de uma notícia disponível e grava seu link no histórico local.
- WebSocket `/hub`: SignalR JSON, mensagens `telemetry` com `hardware` (cpuLoad, cpuTemp, gpuLoad, gpuTemp, ramLoad, cpuName, gpuName, status) e `audio` (bands, level, status). Números ausentes são null. Sem CORS, restrição de Host e Origin. Não exponha o servidor para a rede.
- FFT de 4096 amostras com janela Hann, 64 faixas logarítmicas entre 35 Hz e até 16 kHz/Nyquist, amplitude visual normalizada; não é um instrumento de medição calibrado.

## 6. OLED: limites e cautelas

Preto absoluto no fundo/blackout, opacidade configurável, deslocamento periódico de widgets e limite de desenho ajudam a evitar elementos brilhantes fixos. A proteção depende do conteúdo escolhido. O blackout **não desliga fisicamente o OLED**, não aciona o pixel refresh do fabricante, não encerra os serviços nativos de captura enquanto o processo está aberto e não garante prevenção de burn-in. Configure o desligamento do monitor nas opções de energia do Windows e siga as recomendações do fabricante. O screensaver não deve impedir o sistema de desligar a tela. Evite rodar imagens estáticas brilhantes por longos períodos.

## 7. Validação no seu PC e limitações

- Compare leituras CPU/GPU/RAM com Gerenciador de Tarefas e LibreHardwareMonitor. O sensor é identificado por nome e pode variar; temperaturas ou utilização indisponíveis aparecem como “—”. A GPU com maior carga detectada é escolhida, sem seleção manual. Não há temperatura de RAM/SSD neste MVP.
- Reproduza áudio pelo dispositivo de saída padrão. O espectro deve reagir; pause por alguns segundos e as barras devem sumir. Captura somente do endpoint padrão na inicialização; trocar HDMI/headset pode exigir reinício. Formatos PCM 16/24/32 bits e float 32 bits; canais combinados em mono (pode haver cancelamento de fase). Áudio protegido pode não ser capturável. Não usa microfone.
- Ajuste blackoutMinutes para 1 e confirme tela preta, vídeo pausado e saída por atividade. Verifique também o desligamento de monitor pelas opções de energia.
- Se sensores exigirem elevação, teste em uma sessão de desenvolvimento elevada apenas para diagnóstico. A aplicação não pede administrador nem instala driver por conta própria; o Windows pode bloquear acesso a sensores. Se nenhum valor estiver disponível, não inventa dados.
- Se WebView2 falhar, instale o runtime Evergreen; erros de inicialização são registrados em `%LOCALAPPDATA%\OledAmbient\errors.log`.
- Sem exibição simultânea em múltiplas telas, prévia /p, editor visual, seleção de GPU/dispositivo de áudio, HDR dedicado ou troca automática de temas. A proteção OLED é heurística. Valide o monitor selecionado, os sensores e a integração com ferramentas de compartilhamento de mouse no computador de destino.
- Não distribua um .scr recebido de terceiros sem revisar/compilar: screensavers são executáveis.

### Verificações locais

```powershell
dotnet build -c Release
dotnet run --project tests/IdleTiming -c Release
dotnet run --project tests/AudioLifecycle -c Release
dotnet run --project tests/News -c Release
# Consulta os monitores conectados e o centro do monitor principal; requer Windows:
dotnet run --project tests/MonitorPlacement -c Release
node --check src/OledAmbient.Web/ambient.js
node --check src/OledAmbient.Web/signalr-lite.js
node --test tests/signalr-lite.test.cjs
```

A compilação/publicação, os testes de contagem de inatividade e a seleção de monitor foram validados no Windows. As verificações automatizadas não substituem a conferência visual e dos sensores. Há também um teste opcional da interface com backend simulado, que precisa de Node, Playwright e Chromium:

```powershell
npm install --no-save playwright
npx playwright install chromium
node tests/frontend-smoke.cjs
```

Os testes de protocolo usam WebSocket simulado e não substituem testes de integração com Kestrel. Para referências de protocolo, veja [especificação pública do SignalR](https://github.com/dotnet/aspnetcore/blob/main/src/SignalR/docs/specs/HubProtocol.md) e [configuração de transporte](https://learn.microsoft.com/aspnet/core/signalr/configuration?view=aspnetcore-10.0).

## 8. Privacidade e publicação do código

O aplicativo não exige chaves de API nem envia leituras de hardware ou áudio para serviços externos. Essas leituras são transmitidas para a interface pelo servidor local em `127.0.0.1`. Com notícias habilitadas, há consultas aos feeds configurados, que recebem uma requisição de rede normal; descrições, imagens e rastreadores embutidos nos feeds não são carregados pela interface. O observador consulta o tempo desde a última entrada de mouse/teclado; ele não registra o conteúdo digitado.

As preferências ficam em `%LOCALAPPDATA%\OledAmbient\settings.json`. Essa pasta também pode conter `errors.log`, `news-sources.json`, os arquivos de notícias e o perfil/cache `WebView2`. Configurações e logs podem incluir caminhos pessoais; fontes personalizadas podem conter URLs privadas, e o histórico de notícias revela o que foi apresentado no computador. Não publique esses arquivos. O script de ativação do protetor nativo pode gerar `artifacts\screensaver-settings.backup.json`, com preferências locais do Windows.

O `.gitignore` exclui `bin/`, `obj/`, `artifacts/`, configurações locais, logs, perfis do WebView2 e formatos comuns de credenciais. Os diretórios de compilação podem conter caminhos do usuário, símbolos de depuração e dependências baixadas. Mantenha no repositório os fontes em `src/`, os testes em `tests/`, os scripts em `tools/`, os arquivos da solução, este README, o `.gitignore`, `settings.example.json` e `news-sources.example.json`. O ícone e o vídeo de exemplo em `src/` fazem parte do projeto.

Antes de enviar pelo Git, confira `git status --short` e `git diff --cached`. O `.gitignore` não remove arquivos que já estejam rastreados ou no histórico, nem é aplicado ao enviar arquivos manualmente pelo navegador ou compactar a pasta inteira. Para distribuir executáveis, revise o conteúdo da pasta publicada e use um pacote separado do código-fonte.
