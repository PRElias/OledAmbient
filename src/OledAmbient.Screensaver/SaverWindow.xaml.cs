using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using OledAmbient.Core;

namespace OledAmbient.Screensaver;
public partial class SaverWindow : Window
{
    readonly Uri _address;
    readonly bool _windowed;
    readonly bool _parkCursor;
    readonly Settings _targetSettings;
    readonly Stopwatch _monitorCheck = Stopwatch.StartNew();
    readonly DispatcherTimer _mouseTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    readonly Stopwatch _grace = Stopwatch.StartNew();
    PointNative? _anchor;
    readonly WindowCloseSignal _closeSignal = new();

    [StructLayout(LayoutKind.Sequential)] struct PointNative { public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out PointNative point);

    public SaverWindow(string address, bool windowed, Settings settings, bool parkCursor = true)
    {
        InitializeComponent();
        _address = new Uri(address);
        _windowed = windowed;
        _parkCursor = parkCursor;
        _targetSettings = settings;
        if (windowed) { Width = 1100; Height = 700; }
        else
        {
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            WindowState = WindowState.Normal;
            Topmost = true; ShowInTaskbar = false; ShowActivated = false;
            void Position()
            {
                try { MonitorPlacement.Place(new WindowInteropHelper(this).Handle, settings); }
                catch (TargetMonitorUnavailableException) { Dispatcher.BeginInvoke(Close); }
            }
            SourceInitialized += (_, _) => Position();
            Loaded += (_, _) => Position();
        }
        Browser.DefaultBackgroundColor = System.Drawing.Color.Black;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape || !_windowed && Armed) Close(); };
        PreviewMouseDown += (_, _) => { if (!_windowed && Armed) Close(); };
        _mouseTimer.Tick += (_, _) =>
        {
            if (_closeSignal.Requested) { Close(); return; }
            if (_monitorCheck.ElapsedMilliseconds >= 2000)
            {
                _monitorCheck.Restart();
                try { MonitorPlacement.Select(_targetSettings); }
                catch (TargetMonitorUnavailableException) { Close(); return; }
            }
            if (!GetCursorPos(out var p)) return;
            if (!Armed || _anchor is null) { _anchor = p; return; }
            var a = _anchor.Value;
            if (Math.Abs(p.X-a.X) > 6 || Math.Abs(p.Y-a.Y) > 6) Close();
        };
        Loaded += OnLoaded;
        Closed += (_, _) =>
        {
            _mouseTimer.Stop();
            Browser.Dispose();
            _closeSignal.Dispose();
        };
    }
    bool Armed => _grace.ElapsedMilliseconds > 1400;
    async void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (!_windowed) _mouseTimer.Start();
        try
        {
            if (!_windowed && _parkCursor) CursorParking.MoveToPrimaryCenter();
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: Path.Combine(Settings.Folder,"WebView2"));
            await Browser.EnsureCoreWebView2Async(environment);
            if (!IsLoaded) return;
            var web = Browser.CoreWebView2;
            web.IsMuted = true;
            web.Settings.AreDefaultContextMenusEnabled = false;
            web.Settings.AreDevToolsEnabled = false;
            web.Settings.AreBrowserAcceleratorKeysEnabled = false;
            web.Settings.IsZoomControlEnabled = false;
            web.NavigationStarting += (_, e) =>
            {
                if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) || u.GetLeftPart(UriPartial.Authority) != _address.GetLeftPart(UriPartial.Authority))
                    e.Cancel = true;
            };
            web.NewWindowRequested += (_, e) => e.Handled = true;
            web.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
            web.WebMessageReceived += (_, e) =>
            {
                if (!Uri.TryCreate(e.Source, UriKind.Absolute, out var u) || u.GetLeftPart(UriPartial.Authority) != _address.GetLeftPart(UriPartial.Authority)) return;
                string msg = e.TryGetWebMessageAsString();
                if (msg == "escape" || !_windowed && Armed && msg == "activity") Close();
            };
            Browser.Source = _address;
            if (_windowed) Browser.Focus();
        }
        catch (Exception ex)
        {
            if (!IsLoaded) return;
            App.WriteLog(ex);
            MessageBox.Show("Não foi possível iniciar WebView2. Verifique a instalação do runtime.\n" + ex.Message,"OledAmbient");
            Close();
        }
    }
}
