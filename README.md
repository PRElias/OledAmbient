# OledAmbient

Aplicativo ambiente para Windows 11, orientado a OLED: vídeo em loop, relógio e manchetes alternadas com histórico local de links. Não utiliza sensores de hardware, captura de áudio nem gráfico musical. As notícias usam feeds RSS públicos e podem ser desativadas.

> A compilação e a publicação foram validadas no Windows. O modo demo desativa as consultas às notícias, mantendo vídeo e relógio.

## 1. Pré-requisitos

- Windows 11 x64 recomendado. ARM64 ainda não foi validado.
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), incluindo Desktop Runtime e ASP.NET Core Runtime para execução framework-dependent. IDE opcional: Visual Studio com suporte ao .NET 10 e ao desenvolvimento desktop .NET, ou VS Code.
- [Microsoft Edge WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/), normalmente presente no Windows 11. Instale se o WebView2 não inicializar.
- Acesso ao NuGet para o primeiro restore. A interface é servida localmente; com notícias habilitadas, o servidor consulta os feeds configurados pela internet. Com `showNews: false`, essas consultas são desativadas.
- Dependência externa fixada: [Microsoft.Web.WebView2 1.0.2903.40](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.2903.40). Não há bibliotecas de sensores ou captura de áudio.

## 2. Executar pelo terminal

Extraia o ZIP em uma pasta local (por exemplo, `C:\Projetos\OledAmbient`); entre na pasta que contém OledAmbient.sln. No PowerShell:

```powershell
dotnet restore
dotnet build -c Release

# Interface em janela, sem consultar notícias:
dotnet run --project src/OledAmbient.Screensaver -c Release -- --demo --windowed

# Vídeo, relógio e notícias em janela:
dotnet run --project src/OledAmbient.Screensaver -c Release -- --windowed

# Janela sem bordas ocupando o monitor configurado:
dotnet run --project src/OledAmbient.Screensaver -c Release -- /s
```

Na janela sem bordas que ocupa o monitor configurado, mova o mouse mais de 6 pixels para encerrar depois de aproximadamente 1,4 s de tolerância. Cliques e teclas recebidos pela janela também a fecham; Esc funciona no modo janela. No modo automático, o observador detecta atividade em qualquer tela. A exibição usa DISPLAY1 por padrão; ajuste `monitorNumber` para seu computador. Não é um desktop wallpaper.

### Somente o servidor/site local

```powershell
dotnet run --project src/OledAmbient.Server -c Release -- --demo
# Remova --demo para consultar notícias.
```

Abra a URL `http://127.0.0.1:PORTA` impressa no console. F11 para tela cheia do navegador; Ctrl+C no console para interromper o servidor. O modo navegador não fecha a aba ao movimentar o mouse e não é acionado pelo temporizador de inatividade do Windows. Não há CDN. Cada processo escolhe uma porta dinâmica e escuta somente IPv4 loopback; o endereço muda quando reiniciado.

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
| videoPath | vazio | Vazio usa a sequência da pasta `media` publicada. Pode apontar para outra pasta de vídeos ou para um único MP4/WebM fixo. Caminho inválido usa a pasta padrão e informa a falha. H.264 em MP4 é recomendado. |
| brightness | 0.55 | Opacidade de toda a composição sobre preto; 0,05 a 1, não altera brilho físico. |
| videoOpacity | 0.4 | Intensidade do vídeo, 0 a 1. Use 0 para fundo preto. |
| shiftSeconds | 8 | Intervalo entre novos destinos do relógio e das notícias; 2 a 3600 segundos. A transição dura o mesmo intervalo, com velocidade linear, para manter movimento contínuo. |
| shiftPixels | 80 | Raio máximo configurado; 0 a 200, limitado ao espaço da tela. |
| blackoutMinutes | 0 | Blackout interno opcional: 0 desativa (padrão); 1 a 120 minutos deixam a composição preta e pausam vídeo/animações. Prefira o protetor e o desligamento de tela do Windows. |
| showClock | true | Exibe o relógio e a data. |
| showNews | true | Exibe manchetes sem imagens, sem interação, e mantém histórico dos links apresentados. Desativar evita as consultas aos feeds. |
| newsSeconds | 15 | Intervalo de alternância de manchetes; 5 a 120 segundos. |
| newsRefreshMinutes | 15 | Intervalo de atualização dos feeds; 5 a 120 minutos. O cache evita novas consultas a cada abertura. |
| demo | false | Simulação, sem consultar hardware ou áudio. |

Exemplo de vídeo fixo: `"videoPath": "D:\\Wallpapers\\meu-video.mp4"` (duas barras invertidas por separador em JSON). Também aceita variáveis de ambiente como %USERPROFILE%. O vídeo é sempre mudo. O arquivo `settings.example.json` é somente um modelo; a configuração ativa fica em `%LOCALAPPDATA%\OledAmbient\settings.json`.

### Câmera RTSP ao vivo

O painel **AO VIVO** acompanha o movimento contínuo do relógio e das notícias, à direita da tela, sem áudio. Ele usa o VLC instalado em `Program Files\VideoLAN\VLC` para converter RTSP em MJPEG local (640 pixels de largura, 10 quadros/s). O [VLC permite combinar conversão e transmissão HTTP](https://docs.videolan.me/vlc-user/desktop/3.0/en/advanced/transcode/transcode_and_stream.html).

Copie `live-stream.example.xspf` para **`live-stream.local.xspf` na raiz do projeto** e preencha somente o arquivo local com o endereço e as credenciais reais. É uma playlist XSPF comum, como a exportada pelo VLC; mantenha uma única faixa RTSP e `network-caching=1000`. Escape `&` como `&amp;` no XML. O arquivo local está no `.gitignore`; o exemplo versionado contém apenas marcadores.

Ao compilar ou publicar, a playlist privada é copiada para junto do executável, **fora de `wwwroot`**. Ela continua sendo um arquivo com credenciais em texto: compartilhe somente o modelo, exclua a playlist ao distribuir o aplicativo. A API e a página recebem apenas o estado da câmera e uma URL local, sem o endereço RTSP. O VLC recebe o caminho do arquivo, sem credenciais na linha de comando. A saída de diagnóstico do VLC é descartada para evitar registrar o endereço privado.

Reinicie a tela após alterar a playlist. Sem esse arquivo o painel fica desativado; arquivo inválido ou VLC ausente mostram uma mensagem no painel. Falhas de conexão são tentadas novamente após 10 segundos, sem interromper os demais elementos. A conversão funciona somente enquanto o painel está visível e para ao fechar a tela ou entrar em blackout. O modo `--demo` não conecta à câmera. Nenhuma porta é aberta para a rede: tanto o aplicativo quanto o conversor escutam apenas em `127.0.0.1`.

Validação: `dotnet run --project tests/LiveStream -c Release`; acrescente `-- --camera` para verificar quadros reais usando a configuração privada local.

### Pasta e sequência dos vídeos

Os arquivos permanecem em **`src/OledAmbient.Web/media/`**. O atalho local **Vídeos do OledAmbient.lnk**, na raiz do projeto, abre essa pasta com dois cliques. Adicione arquivos `.mp4` ou `.webm` diretamente nela e publique novamente para atualizar a cópia em `artifacts\win-x64\wwwroot\media\`.

O vídeo padrão original `ambient.mp4` permanece versionado. Os demais arquivos dessa pasta são ignorados pelo Git, para manter os vídeos adicionados localmente fora do GitHub. Eles continuam sendo copiados normalmente para a publicação local.

Com `videoPath` vazio, **cada nova abertura da tela escolhe o próximo vídeo em ordem alfabética**, voltando ao primeiro após o último. Durante aquela execução, o vídeo escolhido se repete em loop: chegar ao fim não troca de arquivo. Consultas da interface e requisições parciais do player também não avançam a sequência.

A posição fica salva em `%LOCALAPPDATA%\OledAmbient\video-playlist-state.json`, inclusive entre reinicializações do computador. Esse arquivo é local e está no `.gitignore`. Se a gravação falhar, a tela continua com um vídeo disponível. Uma pasta vazia deixa apenas relógio e notícias, sem encerrar o app. Um `videoPath` apontando para um arquivo mantém esse vídeo fixo; apontando para uma pasta, usa a sequência dela.

A publicação gera `playlist.json` com os nomes atuais da pasta de origem. Assim, cópias antigas ou backups que ficaram na pasta publicada não entram na sequência. O aplicativo ignora arquivos não suportados e não altera os vídeos de origem.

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

### Ativar somente no OLED após 60 segundos

Depois de publicar, execute na raiz do projeto:

```powershell
.\tools\enable-idle.ps1
```

Esse é o modo recomendado para manter as outras telas normais. Um processo sem janela observa a inatividade de mouse e teclado. Após 60 segundos, abre o OledAmbient na tela configurada, no desktop normal; qualquer atividade fecha a janela. A próxima ativação aguarda outro período sem uso. A exibição usa uma janela sem bordas do tamanho do OLED, sem modo exclusivo, acima das janelas normais enquanto está aberta, sem ativar a janela ou focar o WebView. Ao abrir, move o cursor uma única vez para o centro do monitor principal; o cursor continua visível e livre. A tolerância inicial de 1,4 segundo evita que o reposicionamento encerre a exibição. O modo `--windowed` mantém o posicionamento do cursor. A interoperabilidade com Mouse Without Borders deve ser conferida na sessão real. As configurações de vídeo e widgets continuam em `%LOCALAPPDATA%\OledAmbient\settings.json`.



O observador também consulta até quatro controles Xbox compatíveis com XInput a cada 250 ms. Botões, gatilhos e analógicos em uso reiniciam a contagem e fecham uma exibição aberta, inclusive durante a tolerância inicial do mouse. Um botão ou analógico mantido pressionado continua contando como uso. Pequenas oscilações dos analógicos são filtradas pelas zonas mortas padrão do XInput; apenas manter o controle conectado não impede a ativação. Após parar de usar o controle, a contagem de 60 segundos recomeça. A leitura não envia comandos ao jogo, não vibra o controle e não simula mouse/teclado. As preferências e a ativação própria do protetor do Windows continuam sob controle do sistema.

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

O argumento `--idle=60` executa o observador; `--stop-idle` solicita sua parada. O argumento `/s` e o atalho do executável continuam abrindo a janela imediatamente. Para usar a integração nativa do Windows, há também `tools\enable-screensaver.ps1`, mas ela escurece os outros monitores.

### Manchetes e histórico dos links

As manchetes alternam a cada 15 segundos, com fonte, autoria quando disponível no RSS e data de publicação. Não há imagens nem links clicáveis na tela: o comportamento de encerrar por atividade continua igual. A alternância para durante o blackout e quando a página não está visível. O modo demo não consulta feeds nem registra notícias reais.

**A tela tem prioridade sobre as notícias.** Rede indisponível, timeout, feed inválido ou falha no cache/histórico não fecham a janela nem interrompem relógio, vídeo ou blackout. As consultas e gravações ficam em segundo plano; a interface consulta somente o catálogo em memória. O módulo visual de notícias é separado do restante da tela. Em caso de falha, mantém as manchetes disponíveis ou fica sem notícias. Se não for possível gravar no disco, os registros desse período podem não ser salvos, mas a exibição continua.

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
  OledAmbient.Core/         # configurações e armazenamento de notícias
  OledAmbient.Server/       # servidor local, RSS e streaming do vídeo
  OledAmbient.Screensaver/  # janela WPF, WebView2 e integração /s /c
  OledAmbient.Web/          # HTML, CSS, JS, vídeo de exemplo
tools/                      # publicação e gerador opcional de vídeo
tests/                      # testes de inatividade, monitores e notícias
```

O processo WPF inicia um servidor ASP.NET Core local para a interface, o vídeo e as notícias, e o encerra ao fechar. A interface usa HTTP local; não há serviço de telemetria, WebSocket de sensores ou análise de áudio.

Edite `src/OledAmbient.Web/index.html` para mudar estrutura, `ambient.css` para cores e posições e `ambient.js` para a lógica da tela. Recompile para copiar ao diretório de saída, ou edite os arquivos em `wwwroot` de uma publicação e reinicie. O vídeo padrão é uma animação procedural original de um buraco negro com disco de acreção dourado e efeito visual de lente gravitacional, inspirada em ficção científica. Não contém cenas extraídas de filmes. O MP4 tem 2560 × 1072 pixels, aproximadamente 24 segundos e nenhum áudio.

Para regenerar o vídeo (opcional), instale Playwright com `npm install --no-save --package-lock=false playwright` e execute `node tools/generate-blackhole.cjs`. O script usa o shader original `tools/blackhole.frag` e o Edge local para renderizar e codificar o MP4 em `artifacts/blackhole.mp4`, sem serviço externo. `--preview` gera só uma prévia PNG. Para validar o resultado, use `node tools/check-video.cjs artifacts/blackhole.mp4`. Confira o resultado e copie-o para `src/OledAmbient.Web/media/ambient.mp4` antes de publicar. Essas ferramentas não são necessárias para executar o aplicativo.

O ícone fica em `src/OledAmbient.Screensaver/Assets/`. Para regenerar os arquivos `.ico` e `.png` a partir do desenho, execute `tools/generate-icon.ps1` no Windows e publique novamente.

### API

- GET `/api/config`: configurações visuais e estado do vídeo, sem divulgar o caminho local.
- GET `/api/video`: vídeo configurado, com HTTP Range.
- A URL de vídeo entregue em `/api/config` inclui o índice fixo daquela execução; reproduzir novamente não muda a seleção.
- GET `/api/news`: manchetes disponíveis, sem HTML, imagens ou corpo das matérias.
- POST `/api/news/shown`: confirma a apresentação de uma notícia disponível e grava seu link no histórico local.

## 6. OLED: limites e cautelas

Preto absoluto no fundo/blackout, opacidade configurável, deslocamento periódico de widgets e limite de desenho ajudam a evitar elementos brilhantes fixos. A proteção depende do conteúdo escolhido. O blackout **não desliga fisicamente o OLED**, não aciona o pixel refresh do fabricante e não garante prevenção de burn-in. Configure o desligamento do monitor nas opções de energia do Windows e siga as recomendações do fabricante. O screensaver não deve impedir o sistema de desligar a tela. Evite rodar imagens estáticas brilhantes por longos períodos.

## 7. Validação no seu PC e limitações

- Ajuste blackoutMinutes para 1 e confirme tela preta, vídeo pausado e saída por atividade. Verifique também o desligamento de monitor pelas opções de energia.
- Se WebView2 falhar, instale o runtime Evergreen; erros de inicialização são registrados em `%LOCALAPPDATA%\OledAmbient\errors.log`.
- Sem exibição simultânea em múltiplas telas, prévia /p, editor visual, HDR dedicado ou troca automática de temas. A proteção OLED é heurística. Valide o monitor selecionado e a integração com ferramentas de compartilhamento de mouse no computador de destino.
- Não distribua um .scr recebido de terceiros sem revisar/compilar: screensavers são executáveis.

### Verificações locais

```powershell
dotnet build -c Release
dotnet run --project tests/IdleTiming -c Release
dotnet run --project tests/News -c Release
dotnet run --project tests/VideoPlaylist -c Release
# Consulta os monitores conectados e o centro do monitor principal; requer Windows:
dotnet run --project tests/MonitorPlacement -c Release
node --check src/OledAmbient.Web/ambient.js
```

A compilação/publicação, os testes de contagem de inatividade e a seleção de monitor foram validados no Windows. As verificações automatizadas não substituem a conferência visual no computador de destino. Há também um teste opcional da interface com backend simulado, que precisa de Node, Playwright e Chromium:

```powershell
npm install --no-save playwright
npx playwright install chromium
node tests/frontend-smoke.cjs
```


## 8. Privacidade e publicação do código

O aplicativo não exige chaves de API nem captura áudio ou coleta sensores de hardware. A interface é servida localmente em `127.0.0.1`. Com notícias habilitadas, há consultas aos feeds configurados, que recebem uma requisição de rede normal; descrições, imagens e rastreadores embutidos nos feeds não são carregados pela interface. O observador consulta o tempo desde a última entrada de mouse/teclado; ele não registra o conteúdo digitado.

As preferências ficam em `%LOCALAPPDATA%\OledAmbient\settings.json`. Essa pasta também pode conter `errors.log`, `news-sources.json`, os arquivos de notícias e o perfil/cache `WebView2`. Configurações e logs podem incluir caminhos pessoais; fontes personalizadas podem conter URLs privadas, e o histórico de notícias revela o que foi apresentado no computador. Não publique esses arquivos. O script de ativação do protetor nativo pode gerar `artifacts\screensaver-settings.backup.json`, com preferências locais do Windows.

O `.gitignore` exclui `bin/`, `obj/`, `artifacts/`, configurações locais, logs, perfis do WebView2 e formatos comuns de credenciais. Os diretórios de compilação podem conter caminhos do usuário, símbolos de depuração e dependências baixadas. Mantenha no repositório os fontes em `src/`, os testes em `tests/`, os scripts em `tools/`, os arquivos da solução, este README, o `.gitignore`, `settings.example.json` e `news-sources.example.json`. O ícone e o vídeo de exemplo em `src/` fazem parte do projeto.

Antes de enviar pelo Git, confira `git status --short` e `git diff --cached`. O `.gitignore` não remove arquivos que já estejam rastreados ou no histórico, nem é aplicado ao enviar arquivos manualmente pelo navegador ou compactar a pasta inteira. Para distribuir executáveis, revise o conteúdo da pasta publicada e use um pacote separado do código-fonte.
