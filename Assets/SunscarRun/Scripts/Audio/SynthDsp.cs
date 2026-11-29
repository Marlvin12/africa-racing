// SynthDsp — allocation-free building blocks shared by the world-audio synths (D3, docs/WORLD_AUDIO_PLAN.md).
// Everything here is a plain struct or a static helper, so it is safe in OnAudioFilterRead (audio thread).
//
// 3D procedural sources: an AudioSource with NO clip does not get Unity's distance attenuation and panning for the output
// of OnAudioFilterRead. So every spatial synth plays SynthClip.Dc (a looping clip of 1.0 samples). The filter then
// MULTIPLIES its signal into the incoming buffer, and Unity's 3D panning and rolloff apply to the result. Unity's doppler
// resamples the clip, not the filter output, so spatial synths set dopplerLevel = 0 and do doppler themselves.
using System.Threading;
using Unity.Profiling;
using UnityEngine;

/// <summary>xorshift32 white noise in [-1, 1).</summary>
public struct XorNoise
{
    public uint s;
    public XorNoise(uint seed) { s = seed == 0 ? 0x9E3779B9u : seed; }
    public float Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / 8388608f - 1f; }
    /// <summary>Uniform in [0, 1).</summary>
    public float Next01() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / 16777216f; }
    public float Range(float a, float b) => a + (b - a) * Next01();
}

/// <summary>Pink noise (Paul Kellet's refined filter), roughly unit peak for white input in [-1, 1].</summary>
public struct PinkNoise
{
    float b0, b1, b2, b3, b4, b5, b6;
    public float Next(float white)
    {
        b0 = 0.99886f * b0 + white * 0.0555179f;
        b1 = 0.99332f * b1 + white * 0.0750759f;
        b2 = 0.96900f * b2 + white * 0.1538520f;
        b3 = 0.86650f * b3 + white * 0.3104856f;
        b4 = 0.55000f * b4 + white * 0.5329522f;
        b5 = -0.7616f * b5 - white * 0.0168980f;
        float p = b0 + b1 + b2 + b3 + b4 + b5 + b6 + white * 0.5362f;
        b6 = white * 0.115926f;
        return p * 0.11f;
    }
}

/// <summary>Brown (red) noise: leaky integrator of white, roughly unit peak.</summary>
public struct BrownNoise
{
    float y;
    public float Next(float white) { y = (y + 0.02f * white) / 1.02f; return y * 3.5f; }
}

/// <summary>One-pole low-pass. HP = x - Lp(x).</summary>
public struct OnePole
{
    public float y;
    public float Lp(float x, float a) { y += a * (x - y); return y; }
    public float Hp(float x, float a) { y += a * (x - y); return x - y; }
    /// <summary>Coefficient for cutoff hz at sample rate sr.</summary>
    public static float Coef(float hz, float sr) => 1f - Mathf.Exp(-6.2831853f * Mathf.Min(hz, sr * 0.45f) / sr);
}

/// <summary>Chamberlin state-variable filter (band and low outputs).</summary>
public struct Svf
{
    public float low, band;
    /// <param name="f">SvfF(hz, sr)</param><param name="q">1 / Q</param>
    public float Band(float x, float f, float q) { low += f * band; float hi = x - low - q * band; band += f * hi; return band; }
    public static float F(float hz, float sr) => 2f * Mathf.Sin(Mathf.PI * Mathf.Min(hz, sr * 0.2f) / sr);
}

public static class Dsp
{
    public const float TwoPi = 6.2831853f;
    /// <summary>sin(2π·ph) for any phase ≥ 0: parabolic approximation, max error ≈ 0.1 %, no Math call.</summary>
    public static float Sin01(double ph)
    {
        float x = (float)(ph - (long)ph) - 0.5f;   // [-0.5, 0.5) for ph ≥ 0
        float y = -8f * x + 16f * x * (x < 0f ? -x : x);          // ≈ sin(2π(x + 0.5)) = −sin(2πx)
        return 0.225f * (y * (y < 0f ? -y : y) - y) + y;
    }
    /// <summary>Phase wrap for per-sample increments below 1 (the synths' case): one compare, no Floor.</summary>
    public static double Wrap(double ph) => ph >= 1.0 ? ph - 1.0 : ph;
    public static float SoftClip(float v) => v * (27f + v * v) / (27f + 9f * v * v);
    public static float Smooth01(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
    /// <summary>Per-sample glide coefficient for a time constant tau (s).</summary>
    public static float Glide(float tau, float sr) => 1f - Mathf.Exp(-1f / (Mathf.Max(1e-4f, tau) * sr));

    /// <summary>Writes v into the buffer: multiplied by the incoming Dc clip sample when spatial, else replaced.</summary>
    public static void Out(float[] data, int i, int channels, float v, bool spatial)
    {
        if (spatial) for (int c = 0; c < channels; c++) data[i + c] *= v;
        else for (int c = 0; c < channels; c++) data[i + c] = v;
    }
}

/// <summary>Shared DC clip for spatial procedural sources, and the AudioSource setup they all use.</summary>
public static class SynthClip
{
    static AudioClip dc;

    /// <summary>A looping mono clip of 1.0 samples (created once, main thread).</summary>
    public static AudioClip Dc
    {
        get
        {
            if (dc) return dc;
            const int n = 4096;
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = 1f;
            dc = AudioClip.Create("synth_dc", n, 1, AudioSettings.outputSampleRate, false);
            dc.SetData(d, 0);
            return dc;
        }
    }

    /// <summary>Adds and configures the AudioSource a procedural filter needs. Spatial: Dc clip, custom
    /// inverse-distance rolloff that fades to 0 at maxDistance, doppler off (the synth does its own).</summary>
    public static AudioSource MakeSource(GameObject go, bool spatial, float minDistance, float maxDistance, int priority = 128)
    {
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = true;
        src.priority = priority;
        src.volume = 1f;
        if (spatial)
        {
            src.clip = Dc;
            src.spatialBlend = 1f;
            src.dopplerLevel = 0f;
            src.spread = 0f;
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            src.rolloffMode = AudioRolloffMode.Custom;
            src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, InverseRolloff(minDistance / maxDistance));
        }
        else
        {
            src.spatialBlend = 0f;
        }
        return src;
    }

    /// <summary>Normalised (x = d / maxDistance) curve: 1 inside min, min/d beyond it, with a tail fade to 0 at max.</summary>
    public static AnimationCurve InverseRolloff(float r)
    {
        r = Mathf.Clamp(r, 0.002f, 0.9f);
        var keys = new Keyframe[10];
        keys[0] = new Keyframe(0f, 1f);
        keys[1] = new Keyframe(r, 1f);
        for (int k = 2; k < 10; k++)
        {
            float x = Mathf.Lerp(r, 1f, Mathf.Pow((k - 1) / 8f, 1.6f));
            float tail = 1f - Mathf.Pow(x, 3f);           // no step at the cull distance
            keys[k] = new Keyframe(x, Mathf.Clamp01(r / x) * tail);
        }
        var c = new AnimationCurve(keys);
        for (int k = 0; k < keys.Length; k++) c.SmoothTangents(k, 0f);
        return c;
    }
}

public enum DspCategory { AIEngine = 0, Road = 1, Ambience = 2, Other = 3 }

/// <summary>Cost and GC counters for every world-audio OnAudioFilterRead (Editor and development builds only).
/// Verify reads Ticks / Calls / AllocBytes before and after N frames. Lock-free (Interlocked on long fields).</summary>
public static class DspStats
{
    public static readonly long[] Ticks = new long[4];
    public static readonly long[] Calls = new long[4];
    public static readonly long[] AllocBytes = new long[4];
    static readonly ProfilerMarker[] Markers =
    {
        new ProfilerMarker("WorldAudio.AIEngine"), new ProfilerMarker("WorldAudio.Road"),
        new ProfilerMarker("WorldAudio.Ambience"), new ProfilerMarker("WorldAudio.Other"),
    };

    public static double TicksToMs(long ticks) => ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

    public struct Scope
    {
        int cat; long t0, a0;
        public static Scope Begin(DspCategory c)
        {
            var s = new Scope { cat = (int)c };
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Markers[s.cat].Begin();
            s.a0 = System.GC.GetAllocatedBytesForCurrentThread();
            s.t0 = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            return s;
        }
        public void End()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            long dt = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
            long da = System.GC.GetAllocatedBytesForCurrentThread() - a0;
            Interlocked.Add(ref Ticks[cat], dt);
            Interlocked.Increment(ref Calls[cat]);
            if (da > 0) Interlocked.Add(ref AllocBytes[cat], da);
            Markers[cat].End();
#endif
        }
    }

    public static void Reset()
    {
        for (int i = 0; i < 4; i++) { Interlocked.Exchange(ref Ticks[i], 0); Interlocked.Exchange(ref Calls[i], 0); Interlocked.Exchange(ref AllocBytes[i], 0); }
    }
}
