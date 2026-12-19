using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace MicBoost;

/// <summary>
/// Software preamp (Equalizer APO "Preamp" style): captures PCM from a physical
/// microphone, multiplies samples by a dB gain, and renders into a virtual cable
/// input so other applications see a boosted microphone. Hardware volume is untouched.
/// </summary>
internal sealed class SoftwarePreamp : IDisposable
{
    private WasapiCapture? _capture;
    private WasapiOut? _output;
    private BufferedWaveProvider? _buffer;
    private GainProvider? _gain;
    private readonly object _sync = new();
    private bool _running;
    private float _peak;
    private int _tick;

    public bool IsRunning => _running;
    public string? LastError { get; private set; }

    /// <summary>Input signal level 0..1, updated as audio flows. Used by the VU meter.</summary>
    public float Peak => _peak;

    public void Start(string captureDeviceId, string renderDeviceId, double gainDb)
    {
        Stop();
        LastError = null;
        using var enumerator = new MMDeviceEnumerator();
        try
        {
            var captureDevice = enumerator.GetDevice(captureDeviceId);
            var renderDevice = enumerator.GetDevice(renderDeviceId);
            if (captureDevice == null) throw new InvalidOperationException("找不到输入麦克风设备。");
            if (renderDevice == null) throw new InvalidOperationException("找不到虚拟音频输出设备。");

            var capture = new WasapiCapture(captureDevice, false, 50);
            var buffer = new BufferedWaveProvider(capture.WaveFormat)
            {
                DiscardOnBufferOverflow = true,
                BufferDuration = TimeSpan.FromSeconds(1)
            };
            var gain = new GainProvider(new WaveToSampleProvider(buffer), gainDb);
            var output = new WasapiOut(renderDevice, AudioClientShareMode.Shared, false, 50);
            output.Init(gain);

            capture.DataAvailable += (_, e) =>
            {
                try { buffer.AddSamples(e.Buffer, 0, e.BytesRecorded); }
                catch { /* transient buffer races are harmless */ }
            };

            lock (_sync)
            {
                _capture = capture;
                _buffer = buffer;
                _gain = gain;
                _output = output;
            }

            capture.StartRecording();
            output.Play();
            _running = true;
        }
        catch
        {
            Stop();
            throw;
        }
    }

    public void Stop()
    {
        WasapiCapture? capture;
        WasapiOut? output;
        lock (_sync)
        {
            capture = _capture;
            output = _output;
            _capture = null;
            _buffer = null;
            _gain = null;
            _output = null;
        }
        _running = false;
        _peak = 0;
        try { output?.Stop(); } catch { }
        try { capture?.StopRecording(); } catch { }
        try { output?.Dispose(); } catch { }
        try { capture?.Dispose(); } catch { }
    }

    public void SetGainDb(double gainDb)
    {
        lock (_sync) _gain?.SetGainDb(gainDb);
    }

    /// <summary>Called from the UI timer to sample the current input peak and decay it.</summary>
    public float SamplePeak()
    {
        GainProvider? gain;
        lock (_sync) gain = _gain;
        if (gain == null || !_running) { _peak = 0; return 0; }

        float p = gain.Peak;
        // Collision-free decay: steadily fall toward the latest measured peak.
        _peak = Math.Max(p, _peak * 0.86f);
        if (++_tick % 40 == 0) gain.ResetPeak();
        return _peak;
    }

    public void Dispose() => Stop();

    private sealed class GainProvider : ISampleProvider
    {
        private readonly ISampleProvider _source;
        private volatile float _factor;
        private volatile float _peak;

        public WaveFormat WaveFormat => _source.WaveFormat;
        public float Peak => _peak;
        public void ResetPeak() => _peak = 0;

        public GainProvider(ISampleProvider source, double gainDb)
        {
            _source = source;
            SetGainDb(gainDb);
        }

        public void SetGainDb(double gainDb)
        {
            double capped = Math.Clamp(gainDb, -60, 60);
            _factor = (float)Math.Pow(10, capped / 20.0);
        }

        public int Read(float[] buffer, int offset, int count)
        {
            int read = _source.Read(buffer, offset, count);
            float factor = _factor;
            float localPeak = 0;
            for (int i = 0; i < read; i++)
            {
                float amplified = buffer[offset + i] * factor;
                // Track the INPUT level so the meter reflects the microphone signal.
                float input = Math.Abs(buffer[offset + i]);
                if (input > localPeak) localPeak = input;
                buffer[offset + i] = Math.Clamp(amplified, -4f, 4f);
            }
            if (localPeak > _peak) _peak = localPeak;
            return read;
        }
    }
}
