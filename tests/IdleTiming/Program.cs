using OledAmbient.Screensaver;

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
Console.WriteLine("9 verificações de inatividade passaram.");
