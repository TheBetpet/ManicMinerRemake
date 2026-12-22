namespace ManicMiner.Shared;

[Flags]
public enum SoundChannels { A = 1, B = 2, C = 4 }

public readonly record struct EnvelopeSection(int Steps, int Change, int Pause);

/// <summary>
/// Software model of the three-channel sound manager (SOUND queue, amplitude and
/// tone envelopes) driving an AY-3-8912 style square/noise mixer.
/// </summary>
public sealed class CpcSound
{
    sealed class Note
    {
        public int Period, Noise, Vol, AmpEnv, ToneEnv;
        public double Duration;     // seconds
    }

    sealed class EnvState
    {
        public EnvelopeSection[]? Data; public int Section, Count, Pause; public double Timer; public bool Done = true;
    }

    sealed class Channel
    {
        public readonly Queue<Note> Queue = new();
        public Note? Cur; public double Left;
        public double Phase; public int Period, Vol;
        public EnvState Amp = new(), Tone = new();
    }

    readonly Channel[] _ch = { new(), new(), new() };
    readonly EnvelopeSection[][] _ampEnv = new EnvelopeSection[16][];
    readonly EnvelopeSection[][] _toneEnv = new EnvelopeSection[16][];
    uint _lfsr = 1;
    double _noisePhase;
    int _noisePeriod = 1;
    public bool Muted;
    public bool Paused { get; set; }

    public void Reset()
    {
        foreach (var c in _ch) { c.Queue.Clear(); c.Cur = null; c.Left = 0; c.Vol = 0; }
    }

    public void DefineAmpEnvelope(int n, params EnvelopeSection[] sections) => _ampEnv[n & 15] = (EnvelopeSection[])sections.Clone();
    public void DefineToneEnvelope(int n, params EnvelopeSection[] sections) => _toneEnv[n & 15] = (EnvelopeSection[])sections.Clone();

    public void Queue(SoundChannels channels, bool flush, int ampEnv, int toneEnv,
        int period, int noise, int volume, int duration)
    {
        for (int c = 0; c < 3; c++)
        {
            if (((int)channels & (1 << c)) == 0) continue;
            var ch = _ch[c];
            if (flush) { ch.Queue.Clear(); ch.Cur = null; ch.Left = 0; }
            if (ch.Queue.Count >= 4) continue;
            ch.Queue.Enqueue(new Note
            {
                AmpEnv = ampEnv, ToneEnv = toneEnv, Period = period, Noise = noise, Vol = volume,
                Duration = duration > 0 ? duration / 100.0 : duration == 0 ? EnvLength(ampEnv) : -duration * EnvLength(ampEnv)
            });
        }
    }

    double EnvLength(int env)
    {
        var e = _ampEnv[env & 15];
        if (env == 0 || e == null) return 0.01;
        double t = 0;
        foreach (var section in e) t += section.Steps * section.Pause / 100.0;
        return Math.Max(t, 0.01);
    }

    Channel GetChannel(SoundChannels channel) => channel switch
    {
        SoundChannels.A => _ch[0], SoundChannels.B => _ch[1], SoundChannels.C => _ch[2],
        _ => throw new ArgumentOutOfRangeException(nameof(channel))
    };

    public bool IsPlaying(SoundChannels channel) => GetChannel(channel).Cur != null;
    public int FreeSlots(SoundChannels channel) => 4 - GetChannel(channel).Queue.Count;
    public bool IsIdle(SoundChannels channel) => !IsPlaying(channel) && FreeSlots(channel) == 4;

    void StartEnv(EnvState s, EnvelopeSection[]? d)
    {
        s.Data = d; s.Section = 0; s.Done = d == null || d.Length == 0;
        if (!s.Done) { s.Count = d![0].Steps; s.Pause = d[0].Pause; s.Timer = 0; }
    }

    /// <summary>Advance logical time (queue, envelopes).</summary>
    public void Step(double dt)
    {
        StepLogic(dt);
        if (CaptureRate > 0)
        {
            _owed += dt * CaptureRate;
            int n = (int)_owed; _owed -= n;
            if (n > 0)
            {
                var tmp = new short[n];
                MixSamples(tmp, n, CaptureRate);
                lock (_pcm) { foreach (var v in tmp) _pcm.Enqueue(v); while (_pcm.Count > 16384) _pcm.Dequeue(); }
            }
        }
    }

    /// <summary>When above zero, Step also generates audio at this rate so short notes are never missed.</summary>
    public int CaptureRate;
    double _owed;
    readonly Queue<short> _pcm = new();

    void StepLogic(double dt)
    {
        foreach (var ch in _ch)
        {
            if (ch.Cur != null)
            {
                ch.Left -= dt;
                RunEnv(ch, ch.Amp, dt, false);
                RunEnv(ch, ch.Tone, dt, true);
                if (ch.Left <= 0) { ch.Cur = null; ch.Vol = 0; }
            }
            if (ch.Cur == null && ch.Queue.Count > 0)
            {
                var n = ch.Queue.Dequeue();
                ch.Cur = n; ch.Left = n.Duration; ch.Period = n.Period; ch.Vol = n.Vol & 15;
                if (n.Noise != 0) _noisePeriod = Math.Max(1, n.Noise & 31);
                StartEnv(ch.Amp, n.AmpEnv != 0 ? _ampEnv[n.AmpEnv & 15] : null);
                StartEnv(ch.Tone, n.ToneEnv != 0 ? _toneEnv[n.ToneEnv & 15] : null);
            }
        }
    }

    static void RunEnv(Channel ch, EnvState s, double dt, bool tone)
    {
        if (s.Done || s.Data == null) return;
        s.Timer += dt;
        while (!s.Done && s.Timer >= s.Pause / 100.0)
        {
            s.Timer -= s.Pause / 100.0;
            int step = s.Data[s.Section].Change;
            if (tone) ch.Period = Math.Clamp(ch.Period + step, 1, 4095);
            else ch.Vol = Math.Clamp(ch.Vol + step, 0, 15);
            if (--s.Count <= 0)
            {
                s.Section++;
                if (s.Section >= s.Data.Length) { s.Done = true; break; }
                s.Count = s.Data[s.Section].Steps; s.Pause = s.Data[s.Section].Pause;
            }
        }
    }

    static readonly double[] VolTable =
    { 0, 0.004, 0.006, 0.009, 0.013, 0.019, 0.027, 0.038, 0.054, 0.077, 0.108, 0.153, 0.216, 0.306, 0.432, 0.6 };

    /// <summary>Mix mono 16-bit samples.</summary>
    public void Render(short[] buf, int count, int rate)
    {
        if (Paused)
        {
            Array.Clear(buf, 0, count);
            return;
        }
        if (CaptureRate > 0 && rate == CaptureRate)
        {
            lock (_pcm)
                for (int i = 0; i < count; i++) buf[i] = _pcm.Count > 0 ? _pcm.Dequeue() : (short)0;
            return;
        }
        MixSamples(buf, count, rate);
    }

    void MixSamples(short[] buf, int count, int rate)
    {
        for (int i = 0; i < count; i++)
        {
            double sum = 0;
            // The noise generator is shared by all channels and clocked at 1 MHz / 16.
            _noisePhase += 62500.0 / (_noisePeriod * rate);
            while (_noisePhase >= 1)
            {
                _lfsr = (_lfsr >> 1) ^ ((_lfsr & 1) != 0 ? 0x12000u : 0);
                _noisePhase--;
            }
            foreach (var ch in _ch)
            {
                if (ch.Cur == null || ch.Vol == 0) continue;
                double v = VolTable[ch.Vol];
                if (ch.Period > 0)
                {
                    double f = 62500.0 / ch.Period;
                    ch.Phase += f / rate;
                    ch.Phase -= Math.Floor(ch.Phase);
                    sum += (ch.Phase < 0.5 ? 1 : -1) * v;
                }
                if (ch.Cur.Noise != 0) sum += (((_lfsr & 1) != 0) ? 1 : -1) * v * 0.5;
            }
            buf[i] = Muted ? (short)0 : (short)Math.Clamp(sum * 9000, -32000, 32000);
        }
    }
}
