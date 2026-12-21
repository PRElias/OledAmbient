using NAudio.Dsp;
using NAudio.Wave;

namespace OledAmbient.Core;

public sealed class Spectrum : IDisposable
{
    public const int BandCount = 64;
    const int Size = 4096;
    const int Exponent = 12;
    static readonly Guid FloatFormat = new("00000003-0000-0010-8000-00aa00389b71");
    static readonly Guid PcmFormat = new("00000001-0000-0010-8000-00aa00389b71");
    readonly object _gate = new();
    readonly float[] _ring = new float[Size];
    readonly Complex[] _fft = new Complex[Size];
    int _write, _sampleRate = 48000;
    long _lastData;
    WasapiLoopbackCapture? _capture;
    string _status = "starting";
    bool _disposed;

    public void Start()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(Spectrum));
        try
        {
            _capture = new WasapiLoopbackCapture();
            _sampleRate = _capture.WaveFormat.SampleRate;
            _capture.DataAvailable += OnData;
            _capture.RecordingStopped += (_, e) => { lock (_gate) _status = e.Exception is null ? "stopped" : "unavailable"; };
            _capture.StartRecording();
            lock (_gate) _status = "live";
        }
        catch { lock (_gate) _status = "unavailable"; }
    }

    void OnData(object? sender, WaveInEventArgs e)
    {
        var format = _capture?.WaveFormat;
        if (format is null) return;
        bool isFloat = format.Encoding == WaveFormatEncoding.IeeeFloat ||
            format is WaveFormatExtensible ext && ext.SubFormat == FloatFormat;
        bool isPcm = format.Encoding == WaveFormatEncoding.Pcm ||
            format is WaveFormatExtensible extPcm && extPcm.SubFormat == PcmFormat;
        int bytes = format.BitsPerSample / 8, stride = format.BlockAlign;
        if (stride <= 0 || (!isFloat && !isPcm) ||
            (isFloat && bytes != 4) || (isPcm && bytes is not (2 or 3 or 4)))
        { lock (_gate) _status = "unsupported-format"; return; }
        lock (_gate)
        {
            for (int i = 0; i + stride <= e.BytesRecorded; i += stride)
            {
                float value = 0;
                for (int ch = 0; ch < format.Channels; ch++)
                {
                    int offset = i + ch * bytes;
                    float sample = isFloat ? BitConverter.ToSingle(e.Buffer, offset) : bytes switch
                    {
                        2 => BitConverter.ToInt16(e.Buffer, offset) / 32768f,
                        3 => Read24(e.Buffer, offset) / 8388608f,
                        4 => BitConverter.ToInt32(e.Buffer, offset) / 2147483648f,
                        _ => 0
                    };
                    if (float.IsFinite(sample)) value += sample;
                }
                _ring[_write] = Math.Clamp(value / format.Channels, -1, 1);
                _write = (_write + 1) % Size;
            }
            _lastData = Environment.TickCount64;
        }
    }
    static int Read24(byte[] b, int i)
    {
        int n = b[i] | b[i+1] << 8 | b[i+2] << 16;
        return (n << 8) >> 8;
    }

    // Only one sampling consumer calls Read().
    public AudioFrame Read()
    {
        double square = 0;
        lock (_gate)
        {
            if (_status != "live") return new(new float[BandCount],0,_status);
            if (_lastData == 0 || Environment.TickCount64 - _lastData > 350)
                return new(new float[BandCount],0,"silent");
            for (int i = 0; i < Size; i++)
            {
                float sample = _ring[(_write+i)%Size];
                square += sample * sample;
                _fft[i].X = sample * (float)FastFourierTransform.HannWindow(i, Size);
                _fft[i].Y = 0;
            }
        }
        FastFourierTransform.FFT(true, Exponent, _fft);
        var bands = new float[BandCount];
        double min = 35, max = Math.Min(16000, _sampleRate / 2.0);
        for (int b = 0; b < bands.Length; b++)
        {
            int lo = Math.Clamp((int)Math.Floor(min * Math.Pow(max/min, b/(double)BandCount) * Size / _sampleRate),1, Size/2-1);
            int hi = Math.Clamp((int)Math.Ceiling(min * Math.Pow(max/min, (b+1.0)/BandCount) * Size / _sampleRate),lo+1,Size/2);
            double peak = 0;
            for (int i = lo; i < hi; i++)
                peak = Math.Max(peak, Math.Sqrt(_fft[i].X*_fft[i].X + _fft[i].Y*_fft[i].Y) * 4);
            // Relative visual amplitude, not a calibrated sound pressure measurement.
            double db = 20 * Math.Log10(Math.Max(peak, 1e-7));
            bands[b] = (float)Math.Clamp((db+65)/65,0,1);
        }
        var rms = (float)Math.Sqrt(square/Size);
        return new(bands, rms, rms < 0.0003 ? "silent" : "live");
    }
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_capture is null) return;
        try { _capture.StopRecording(); } catch { }
        _capture.Dispose();
    }
}
