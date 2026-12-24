using OledAmbient.Screensaver;

if (args.Contains("--windows-state"))
{
    var windows = WindowsSession.Read();
    Console.WriteLine($"Protetor ativo={windows.SaverEnabled}; intervalo={windows.SaverSeconds}s; executando={windows.SaverRunning}; desktop disponível={windows.DesktopReady}");
    return;
}

void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
Check(!IdleTiming.ShouldLaunch(30999, 1000, 30000, null), "Não abrir antes dos 30 segundos.");
Check(IdleTiming.ShouldLaunch(31000, 1000, 30000, null), "Abrir ao completar 30 segundos.");
Check(!IdleTiming.ShouldLaunch(90000, 1000, 30000, 1000), "Não reabrir no mesmo período de inatividade.");
Check(!IdleTiming.ShouldLaunch(90000, 89999, 30000, 1000), "Nova atividade reinicia a contagem.");
Check(IdleTiming.ShouldLaunch(119999, 89999, 30000, 1000), "Voltar a abrir após outro período de inatividade.");
Check(IdleTiming.ShouldLaunch(20000, uint.MaxValue - 10000, 30000, null), "Tratar a volta do contador do Windows a zero.");
Check(!IdleTiming.ShouldClose(2000, 1000, 1399), "O reposicionamento inicial não deve fechar a janela.");
Check(!IdleTiming.ShouldClose(2000, 2000, 1400), "Manter aberta sem atividade após reposicionar.");
Check(IdleTiming.ShouldClose(3000, 2000, 1400), "Nova atividade após a tolerância deve fechar a janela.");
Check(!IdleTiming.ShouldYield(30000, true, 2700, false, true, true), "Manter o app antes do prazo do Windows.");
Check(IdleTiming.ShouldYield(2697000, true, 2700, false, true, true), "Encerrar o app três segundos antes do protetor nativo.");
Check(!IdleTiming.SaverDue(2699999, true, 2700), "Não iniciar o protetor nativo antes do prazo.");
Check(IdleTiming.SaverDue(2700000, true, 2700), "Devolver ao protetor nativo no prazo configurado.");
Check(!IdleTiming.SaverDue(uint.MaxValue, false, 2700), "Respeitar protetor desativado pelo usuário.");
Check(!IdleTiming.ShouldYield(4000000, false, 2700, false, true, true), "Não inventar um prazo com o protetor desativado.");
Check(IdleTiming.ShouldYield(30000, true, 2700, true, true, true), "Não sobrepor protetor já em execução.");
Check(IdleTiming.ShouldYield(30000, true, 2700, false, false, true), "Não abrir sobre bloqueio da sessão.");
Check(IdleTiming.ShouldYield(30000, true, 2700, false, true, false), "Encerrar e não reabrir com tela desligada ou escurecida pelo Windows.");
Check(IdleTiming.ShouldYield(30000, true, 20, false, true, true), "Protetor configurado antes de 30 segundos prevalece sobre o app.");
using (var close = new WindowCloseSignal())
{
    WindowCloseSignal.Request(System.Diagnostics.Process.GetCurrentProcess());
    Check(close.Requested && !close.Requested, "Fechamento funciona sem depender de janela na barra de tarefas e consome o sinal.");
}
var gamepad = new GamepadActivity();
Check(!gamepad.Observe(0, default, 1000), "Controle parado não impede o protetor.");
Check(gamepad.LatestInput(31000, 1000) == 1000, "Sem controle, preservar atividade de mouse/teclado.");
Check(!gamepad.Observe(0, new() { LeftX = 1000, RightY = -1000, LeftTrigger = 30 }, 31000), "Ignorar drift e gatilho abaixo do limiar.");
Check(gamepad.Observe(0, new() { Buttons = 0x1000 }, 31000), "Botão A conta como atividade.");
Check(!IdleTiming.ShouldLaunch(31000, gamepad.LatestInput(31000, 1000), 30000, null), "Uso do controle impede abertura mesmo com mouse parado.");
Check(gamepad.Observe(0, new() { Buttons = 0x1000 }, 61000), "Botão mantido pressionado continua contando.");
Check(gamepad.Observe(0, default, 62000), "Soltar botão ou desconectar reinicia o prazo.");
Check(!gamepad.Observe(0, default, 63000), "Controle solto não reinicia o prazo indefinidamente.");
Check(!IdleTiming.ShouldLaunch(91999, gamepad.LatestInput(91999, 1000), 30000, null), "Aguardar prazo completo após soltar.");
Check(IdleTiming.ShouldLaunch(92000, gamepad.LatestInput(92000, 1000), 30000, null), "Reativar normalmente após 30 segundos sem controle.");
Check(gamepad.LatestInput(93000, 92500) == 92500, "Mouse mais recente prevalece.");
Check(gamepad.Observe(1, new() { RightTrigger = 31 }, 94000), "Gatilho de outro controle conta.");
Check(gamepad.Observe(2, new() { LeftX = -32768 }, 95000), "Analógico esquerdo negativo não causa overflow.");
Check(gamepad.Observe(3, new() { RightY = 9000 }, 96000), "Analógico direito do quarto controle conta.");
Check(!new GamepadState { Buttons = 0x0C00 }.Active, "Bits reservados não contam como botões.");
var wrapped = new GamepadActivity();
wrapped.Observe(0, new() { Buttons = 1 }, uint.MaxValue - 100);
Check(wrapped.LatestInput(100, uint.MaxValue - 1000) == uint.MaxValue - 100, "Controle funciona na volta do contador a zero.");
Check(MarshalSize() == 12, "Layout nativo do gamepad tem 12 bytes.");
if (args.Contains("--gamepad-probe"))
{
    var probe = new GamepadActivity();
    var active = probe.Poll(unchecked((uint)Environment.TickCount));
    Console.WriteLine($"Leitura XInput concluída; controles conectados={probe.ConnectedCount}; atividade neste instante={active}.");
}
Console.WriteLine("37 verificações de inatividade, controle Xbox e prioridade do Windows passaram.");

static int MarshalSize() => System.Runtime.InteropServices.Marshal.SizeOf<GamepadState>();
