using Godot;

namespace JiaHu.Client;

public enum BattleSfxCue
{
    BasicHit,
    ActiveHit,
    InterceptClang,
    StanceAssault,
    StanceGuard,
    StanceSpread,
    HeavyCrit,
    Detonation,
    GuardBreak,
    Defeat,
    UltimateReady,
    UltimateSwords,
    UltimateBell
}

public partial class BattleAudioSynth : Node
{
    private const int SampleRate = 22050;
    private const int PoolSize = 6;

    private readonly record struct CueSpec(int Priority, ulong MinIntervalUsec, float VolumeDb);

    private static readonly IReadOnlyDictionary<BattleSfxCue, CueSpec> Specs = new Dictionary<BattleSfxCue, CueSpec>
    {
        [BattleSfxCue.BasicHit] = new(1, 90_000, -10.5f),
        [BattleSfxCue.ActiveHit] = new(3, 60_000, -7.5f),
        [BattleSfxCue.InterceptClang] = new(5, 70_000, -6.5f),
        [BattleSfxCue.StanceAssault] = new(6, 120_000, -6.0f),
        [BattleSfxCue.StanceGuard] = new(6, 120_000, -6.0f),
        [BattleSfxCue.StanceSpread] = new(6, 120_000, -6.5f),
        [BattleSfxCue.HeavyCrit] = new(6, 65_000, -5.5f),
        [BattleSfxCue.Detonation] = new(7, 80_000, -4.5f),
        [BattleSfxCue.GuardBreak] = new(8, 90_000, -3.5f),
        [BattleSfxCue.Defeat] = new(8, 100_000, -3.5f),
        [BattleSfxCue.UltimateReady] = new(9, 400_000, -5.0f),
        [BattleSfxCue.UltimateSwords] = new(10, 150_000, -2.5f),
        [BattleSfxCue.UltimateBell] = new(10, 150_000, -2.5f)
    };

    private readonly Dictionary<BattleSfxCue, AudioStreamWav> _streams = [];
    private readonly Dictionary<BattleSfxCue, ulong> _lastPlayedUsec = [];
    private readonly List<AudioStreamPlayer> _pool = [];
    private readonly int[] _activePriorities = new int[PoolSize];
    private readonly Random _rng = new(1337);

    public bool Muted { get; set; }

    public override void _Ready()
    {
        for (var i = 0; i < PoolSize; i++)
        {
            var player = new AudioStreamPlayer { Name = $"SfxPlayer{i}" };
            AddChild(player);
            _pool.Add(player);
            _activePriorities[i] = 0;
        }

        BuildStreams();
    }

    public void Play(BattleSfxCue cue, double speedMultiplier = 1.0)
    {
        if (Muted || !IsInsideTree() || _pool.Count == 0) return;
        if (!Specs.TryGetValue(cue, out var spec)) return;
        if (speedMultiplier >= 3.5 && spec.Priority < 6) return;
        if (!_streams.TryGetValue(cue, out var stream)) return;

        var now = Time.GetTicksUsec();
        if (_lastPlayedUsec.TryGetValue(cue, out var prev) && now - prev < spec.MinIntervalUsec)
            return;

        var slot = PickPlayerSlot(spec.Priority);
        if (slot < 0) return;

        var player = _pool[slot];
        if (!GodotObject.IsInstanceValid(player)) return;

        _lastPlayedUsec[cue] = now;
        _activePriorities[slot] = spec.Priority;
        player.Stream = stream;
        player.VolumeDb = spec.VolumeDb;
        player.PitchScale = 0.95f + (float)_rng.NextDouble() * 0.11f;
        player.Play();
    }

    public void StopAll()
    {
        for (var i = 0; i < _pool.Count; i++)
        {
            var p = _pool[i];
            if (GodotObject.IsInstanceValid(p))
            {
                p.Stop();
            }
            _activePriorities[i] = 0;
        }
    }

    public override void _ExitTree()
    {
        StopAll();
        _streams.Clear();
        _lastPlayedUsec.Clear();
        _pool.Clear();
    }

    private int PickPlayerSlot(int incomingPriority)
    {
        var bestSlot = -1;
        var lowestPriority = int.MaxValue;
        for (var i = 0; i < _pool.Count; i++)
        {
            var p = _pool[i];
            if (!GodotObject.IsInstanceValid(p)) continue;
            if (!p.Playing)
            {
                _activePriorities[i] = 0;
                return i;
            }
            if (_activePriorities[i] < lowestPriority)
            {
                lowestPriority = _activePriorities[i];
                bestSlot = i;
            }
        }

        if (bestSlot >= 0 && incomingPriority > lowestPriority)
            return bestSlot;
        return -1;
    }

    private void BuildStreams()
    {
        _streams[BattleSfxCue.BasicHit] = CreateToneBurst(0.075, 210, 95, noiseMix: 0.35, attackMs: 2.0, decayRate: 28.0);
        _streams[BattleSfxCue.ActiveHit] = CreateToneBurst(0.11, 520, 180, noiseMix: 0.42, attackMs: 1.5, decayRate: 20.0);
        _streams[BattleSfxCue.InterceptClang] = CreateMetallicClang(0.16, 860, 1290, decayRate: 16.0);
        _streams[BattleSfxCue.StanceAssault] = CreateChordSwipe(0.18, 220, 330, 440, rising: true);
        _streams[BattleSfxCue.StanceGuard] = CreateChordSwipe(0.20, 196, 247, 294, rising: false);
        _streams[BattleSfxCue.StanceSpread] = CreateWindSweep(0.19, 420, 980);
        _streams[BattleSfxCue.HeavyCrit] = CreateToneBurst(0.17, 360, 88, noiseMix: 0.50, attackMs: 1.0, decayRate: 15.0);
        _streams[BattleSfxCue.Detonation] = CreateDetonation(0.22);
        _streams[BattleSfxCue.GuardBreak] = CreateMetallicClang(0.22, 620, 1480, decayRate: 12.0, addSubDrop: true);
        _streams[BattleSfxCue.Defeat] = CreateDefeatBoom(0.26);
        _streams[BattleSfxCue.UltimateReady] = CreateChime(0.36, 523.25, 783.99, 1046.50);
        _streams[BattleSfxCue.UltimateSwords] = CreateSwordVolley(0.34);
        _streams[BattleSfxCue.UltimateBell] = CreateChime(0.42, 261.63, 392.00, 523.25, resonant: true);
    }

    private static AudioStreamWav PackPcm16(float[] samples)
    {
        var maxAmp = 0.001f;
        for (var i = 0; i < samples.Length; i++)
        {
            var a = MathF.Abs(samples[i]);
            if (a > maxAmp) maxAmp = a;
        }
        var gain = MathF.Min(1.0f, 0.62f / maxAmp);
        var bytes = new byte[samples.Length * 2];
        for (var i = 0; i < samples.Length; i++)
        {
            var s = Math.Clamp(samples[i] * gain, -1f, 1f);
            var pcm = (short)Math.Round(s * short.MaxValue);
            bytes[i * 2] = (byte)(pcm & 0xFF);
            bytes[i * 2 + 1] = (byte)((pcm >> 8) & 0xFF);
        }

        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            Stereo = false,
            Data = bytes
        };
    }

    private static AudioStreamWav CreateToneBurst(double durSec, double fStart, double fEnd, double noiseMix, double attackMs, double decayRate)
    {
        var n = (int)(SampleRate * durSec);
        var buf = new float[n];
        var rng = new Random(42);
        var attackSec = Math.Max(0.001, attackMs / 1000.0);
        var phase = 0.0;
        for (var i = 0; i < n; i++)
        {
            var t = i / (double)SampleRate;
            var u = t / durSec;
            var freq = fStart + (fEnd - fStart) * u;
            phase += Math.Tau * freq / SampleRate;
            var env = (t < attackSec ? t / attackSec : 1.0) * Math.Exp(-decayRate * t);
            var tone = Math.Sin(phase);
            var noise = rng.NextDouble() * 2.0 - 1.0;
            buf[i] = (float)(env * ((1.0 - noiseMix) * tone + noiseMix * noise));
        }
        return PackPcm16(buf);
    }

    private static AudioStreamWav CreateMetallicClang(double durSec, double f1, double f2, double decayRate, bool addSubDrop = false)
    {
        var n = (int)(SampleRate * durSec);
        var buf = new float[n];
        var rng = new Random(77);
        for (var i = 0; i < n; i++)
        {
            var t = i / (double)SampleRate;
            var env = (t < 0.002 ? t / 0.002 : 1.0) * Math.Exp(-decayRate * t);
            var ring = 0.55 * Math.Sin(Math.Tau * f1 * t) + 0.35 * Math.Sin(Math.Tau * f2 * t);
            var overtone = 0.25 * Math.Sin(Math.Tau * (f1 * 2.71) * t) * Math.Exp(-decayRate * 1.4 * t);
            var spark = (rng.NextDouble() * 2.0 - 1.0) * Math.Exp(-42.0 * t) * 0.45;
            var sub = addSubDrop ? 0.55 * Math.Sin(Math.Tau * (140.0 - 70.0 * (t / durSec)) * t) * Math.Exp(-10.0 * t) : 0.0;
            buf[i] = (float)(env * (ring + overtone) + spark + sub);
        }
        return PackPcm16(buf);
    }

    private static AudioStreamWav CreateChordSwipe(double durSec, double f1, double f2, double f3, bool rising)
    {
        var n = (int)(SampleRate * durSec);
        var buf = new float[n];
        for (var i = 0; i < n; i++)
        {
            var t = i / (double)SampleRate;
            var u = t / durSec;
            var env = (t < 0.006 ? t / 0.006 : 1.0) * Math.Exp(-11.0 * t);
            var bend = rising ? (0.94 + 0.14 * u) : (1.06 - 0.12 * u);
            var s = 0.45 * Math.Sin(Math.Tau * f1 * bend * t)
                  + 0.35 * Math.Sin(Math.Tau * f2 * bend * t)
                  + 0.25 * Math.Sin(Math.Tau * f3 * bend * t);
            buf[i] = (float)(env * s);
        }
        return PackPcm16(buf);
    }

    private static AudioStreamWav CreateWindSweep(double durSec, double fStart, double fEnd)
    {
        var n = (int)(SampleRate * durSec);
        var buf = new float[n];
        var rng = new Random(19);
        var phase = 0.0;
        var prev = 0.0;
        for (var i = 0; i < n; i++)
        {
            var t = i / (double)SampleRate;
            var u = t / durSec;
            var freq = fStart + (fEnd - fStart) * u;
            phase += Math.Tau * freq / SampleRate;
            var env = Math.Sin(u * Math.PI) * Math.Exp(-6.5 * t);
            var rawNoise = rng.NextDouble() * 2.0 - 1.0;
            prev = prev * 0.72 + rawNoise * 0.28;
            buf[i] = (float)(env * (0.45 * Math.Sin(phase) + 0.75 * prev));
        }
        return PackPcm16(buf);
    }

    private static AudioStreamWav CreateDetonation(double durSec)
    {
        var n = (int)(SampleRate * durSec);
        var buf = new float[n];
        var rng = new Random(99);
        var phase = 0.0;
        for (var i = 0; i < n; i++)
        {
            var t = i / (double)SampleRate;
            var u = t / durSec;
            phase += Math.Tau * (280.0 - 210.0 * u) / SampleRate;
            var env = (t < 0.002 ? t / 0.002 : 1.0) * Math.Exp(-12.0 * t);
            var noise = (rng.NextDouble() * 2.0 - 1.0) * Math.Exp(-18.0 * t);
            buf[i] = (float)(env * (0.65 * Math.Sin(phase) + 0.55 * noise));
        }
        return PackPcm16(buf);
    }

    private static AudioStreamWav CreateDefeatBoom(double durSec)
    {
        var n = (int)(SampleRate * durSec);
        var buf = new float[n];
        var rng = new Random(123);
        var phase = 0.0;
        for (var i = 0; i < n; i++)
        {
            var t = i / (double)SampleRate;
            var u = t / durSec;
            phase += Math.Tau * (160.0 - 108.0 * u) / SampleRate;
            var env = (t < 0.003 ? t / 0.003 : 1.0) * Math.Exp(-9.5 * t);
            var noise = (rng.NextDouble() * 2.0 - 1.0) * Math.Exp(-22.0 * t) * 0.4;
            buf[i] = (float)(env * Math.Sin(phase) * 0.8 + noise);
        }
        return PackPcm16(buf);
    }

    private static AudioStreamWav CreateChime(double durSec, double f1, double f2, double f3, bool resonant = false)
    {
        var n = (int)(SampleRate * durSec);
        var buf = new float[n];
        var decay = resonant ? 6.2 : 8.5;
        for (var i = 0; i < n; i++)
        {
            var t = i / (double)SampleRate;
            var env = (t < 0.004 ? t / 0.004 : 1.0) * Math.Exp(-decay * t);
            var s = 0.50 * Math.Sin(Math.Tau * f1 * t)
                  + 0.32 * Math.Sin(Math.Tau * f2 * t)
                  + 0.22 * Math.Sin(Math.Tau * f3 * t);
            if (resonant) s += 0.16 * Math.Sin(Math.Tau * f1 * 2.01 * t) * Math.Exp(-decay * 1.4 * t);
            buf[i] = (float)(env * s);
        }
        return PackPcm16(buf);
    }

    private static AudioStreamWav CreateSwordVolley(double durSec)
    {
        var n = (int)(SampleRate * durSec);
        var buf = new float[n];
        var rng = new Random(2026);
        for (var i = 0; i < n; i++)
        {
            var t = i / (double)SampleRate;
            var p1 = Math.Exp(-24.0 * Math.Max(0.0, t)) * (t >= 0.0 ? 1.0 : 0.0);
            var p2 = t >= 0.065 ? Math.Exp(-22.0 * (t - 0.065)) : 0.0;
            var p3 = t >= 0.13 ? Math.Exp(-14.0 * (t - 0.13)) : 0.0;
            var env = p1 * 0.65 + p2 * 0.75 + p3 * 0.95;
            var ring = 0.5 * Math.Sin(Math.Tau * 780.0 * t) + 0.35 * Math.Sin(Math.Tau * 1180.0 * t);
            var slash = (rng.NextDouble() * 2.0 - 1.0) * 0.38;
            buf[i] = (float)(env * (ring + slash));
        }
        return PackPcm16(buf);
    }
}
