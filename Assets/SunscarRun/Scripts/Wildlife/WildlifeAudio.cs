// WildlifeAudio (WildlifeClips) — animal voices (WL1, docs/WILDLIFE_PLAN.md §6). Everything is synthesized here (same idea as
// SynthClips.cs): no samples, so no licence. Recipes are approximations of the real calls, written from descriptions:
//   FishEagle   "weee-ah, hyo-hyo-hyo": one long falling yelp + 4 shorter, lower ones (2.6 → 1.8 kHz, 3 harmonics, rough)
//   Rumble      elephant contact rumble: 18–26 Hz fundamental, harmonics shaped so the 60–140 Hz band carries it (2.8 s)
//   Trumpet     elephant trumpet: 420 → 620 → 500 Hz, harsh (70 Hz roughness), 1.3 s. Used rarely, never as an alarm gag
//   Hippo       wheeze-honk: a breathy wheeze, then 5 slowing grunts at 95 → 70 Hz with a 350 Hz formant
//   Hornbill    trumpeter hornbill: nasal wailing "waaah-waaah-waah" (520–640 Hz, strong 2nd–4th harmonics, vibrato)
//   Baboon      chacma "wa-hoo" bark: two syllables, 350 → 300 Hz then 220 → 180 Hz
// WildlifeVoice (WildlifeVoice.cs) plays one of them from a 3D source.
using UnityEngine;

public enum WildlifeCall { FishEagle = 0, Rumble = 1, Trumpet = 2, Hippo = 3, Hornbill = 4, Baboon = 5 }

public static class WildlifeClips
{
    const int Rate = 44100;
    const float TwoPi = 6.2831853f;
    static readonly AudioClip[] cache = new AudioClip[6];
    static uint rng = 0x2545F491u;
    static float Noise() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 8388608f - 1f; }

    public static AudioClip Get(WildlifeCall call)
    {
        int i = (int)call;
        if (cache[i]) return cache[i];
        float[] d = call switch
        {
            WildlifeCall.FishEagle => FishEagle(),
            WildlifeCall.Rumble => Rumble(),
            WildlifeCall.Trumpet => Trumpet(),
            WildlifeCall.Hippo => Hippo(),
            WildlifeCall.Hornbill => Hornbill(),
            _ => Baboon(),
        };
        Finish(d);
        var c = AudioClip.Create("wildlife_" + call, d.Length, 1, Rate, false);
        c.SetData(d, 0);
        cache[i] = c;
        return c;
    }

    // 5 ms fades and peak normalisation to 0.85.
    static void Finish(float[] d)
    {
        int f = Mathf.Min(d.Length / 2, (int)(Rate * 0.005f));
        for (int i = 0; i < f; i++) { float g = i / (float)f; d[i] *= g; d[d.Length - 1 - i] *= g; }
        float peak = 1e-6f;
        for (int i = 0; i < d.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(d[i]));
        float k = 0.85f / peak;
        for (int i = 0; i < d.Length; i++) d[i] *= k;
    }

    static float Env(float t, float len, float attack, float release)
    {
        if (t < 0f || t > len) return 0f;
        return Mathf.Clamp01(t / attack) * Mathf.Clamp01((len - t) / release);
    }

    /// <summary>Samples of a voiced note written into d at `at` seconds. f0 runs f0a → f0b → f0c over the note.</summary>
    static void Note(float[] d, float at, float len, float f0a, float f0b, float f0c, float[] harm, float roughHz, float rough, float amp, float attack, float release, float vibHz = 0f, float vib = 0f)
    {
        int i0 = (int)(at * Rate), n = (int)(len * Rate);
        double ph = 0.0;
        for (int i = 0; i < n && i0 + i < d.Length; i++)
        {
            float t = i / (float)Rate, u = t / len;
            float f = u < 0.35f ? Mathf.Lerp(f0a, f0b, u / 0.35f) : Mathf.Lerp(f0b, f0c, (u - 0.35f) / 0.65f);
            if (vibHz > 0f) f *= 1f + vib * Mathf.Sin(TwoPi * vibHz * t);
            ph += f / Rate;
            float v = 0f;
            for (int h = 0; h < harm.Length; h++) v += harm[h] * Mathf.Sin(TwoPi * (float)(ph * (h + 1) % 1.0));
            float am = 1f - rough * 0.5f * (1f + Mathf.Sin(TwoPi * roughHz * t));
            d[i0 + i] += v * am * amp * Env(t, len, attack, release);
        }
    }

    static float[] FishEagle()
    {
        var d = new float[(int)(Rate * 2.3f)];
        var harm = new[] { 1f, 0.55f, 0.28f, 0.1f };
        Note(d, 0.05f, 0.48f, 2100f, 2650f, 2000f, harm, 38f, 0.3f, 1f, 0.03f, 0.12f);
        float t = 0.62f; float f = 2500f, len = 0.24f, amp = 0.95f;
        for (int k = 0; k < 4; k++)
        {
            Note(d, t, len, f * 1.04f, f, f * 0.84f, harm, 38f, 0.3f, amp, 0.015f, 0.08f);
            t += len + 0.07f + 0.015f * k; f *= 0.93f; len *= 0.9f; amp *= 0.88f;
        }
        return d;
    }

    static float[] Rumble()
    {
        var d = new float[(int)(Rate * 2.9f)];
        // harmonics 1..14, weighted toward 3–7 (60–140 Hz at f0 ≈ 20 Hz): the fundamental itself is below most speakers
        var harm = new float[14];
        for (int h = 0; h < harm.Length; h++) { float k = h + 1; harm[h] = Mathf.Exp(-(k - 5f) * (k - 5f) / 9f) + 0.25f / k; }
        Note(d, 0.05f, 2.75f, 18f, 26f, 20f, harm, 9f, 0.35f, 1f, 0.5f, 0.9f);
        float lp = 0f;
        for (int i = 0; i < d.Length; i++) { lp += (Noise() - lp) * 0.02f; d[i] += lp * 0.25f * Env(i / (float)Rate, 2.9f, 0.6f, 1f); }
        return d;
    }

    static float[] Trumpet()
    {
        var d = new float[(int)(Rate * 1.4f)];
        var harm = new float[10];
        for (int h = 0; h < harm.Length; h++) harm[h] = 1f / Mathf.Pow(h + 1, 0.8f);
        Note(d, 0.03f, 1.3f, 420f, 620f, 500f, harm, 70f, 0.75f, 1f, 0.04f, 0.45f, 11f, 0.02f);
        float bp = 0f, lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            lp += (Noise() - lp) * 0.25f; bp += (lp - bp) * 0.05f;
            d[i] += (lp - bp) * 0.5f * Env(t, 1.33f, 0.04f, 0.5f);
        }
        return d;
    }

    static float[] Hippo()
    {
        var d = new float[(int)(Rate * 2.6f)];
        // wheeze: band-limited noise sliding down, with a faint tone under it
        float lp = 0f, hp = 0f;
        int n = (int)(Rate * 0.4f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, u = t / 0.4f;
            float a = 1f - Mathf.Exp(-TwoPi * Mathf.Lerp(1100f, 500f, u) / Rate);
            lp += (Noise() - lp) * a; hp += (lp - hp) * 0.02f;
            d[i] += (lp - hp) * 0.9f * Env(t, 0.4f, 0.08f, 0.1f);
        }
        Note(d, 0.02f, 0.36f, 320f, 260f, 180f, new[] { 1f, 0.4f }, 30f, 0.4f, 0.25f, 0.06f, 0.1f);
        // grunts: glottal pulse train through a 350 Hz resonance
        var harm = new float[8];
        for (int h = 0; h < harm.Length; h++) { float f = 85f * (h + 1); harm[h] = 1f / (1f + Mathf.Pow((f - 350f) / 160f, 2f)) + 0.2f / (h + 1); }
        float at = 0.52f, gap = 0.2f, amp = 1f;
        for (int k = 0; k < 5; k++)
        {
            Note(d, at, 0.17f, 98f - 4f * k, 90f - 4f * k, 72f - 3f * k, harm, 45f, 0.5f, amp, 0.012f, 0.09f);
            at += 0.17f + gap; gap += 0.035f; amp *= 0.87f;
        }
        return d;
    }

    static float[] Hornbill()
    {
        var d = new float[(int)(Rate * 2.4f)];
        var harm = new[] { 0.6f, 1f, 0.9f, 0.7f, 0.3f, 0.15f };
        Note(d, 0.05f, 0.7f, 520f, 640f, 560f, harm, 55f, 0.25f, 1f, 0.08f, 0.25f, 6f, 0.03f);
        Note(d, 0.85f, 0.65f, 540f, 620f, 520f, harm, 55f, 0.25f, 0.9f, 0.08f, 0.25f, 6f, 0.03f);
        Note(d, 1.6f, 0.6f, 520f, 580f, 470f, harm, 55f, 0.25f, 0.75f, 0.08f, 0.3f, 6f, 0.03f);
        return d;
    }

    static float[] Baboon()
    {
        var d = new float[(int)(Rate * 0.75f)];
        var wa = new float[7]; var hoo = new float[7];
        for (int h = 0; h < 7; h++)
        {
            wa[h] = 1f / (1f + Mathf.Pow((330f * (h + 1) - 950f) / 300f, 2f)) + 0.15f / (h + 1);
            hoo[h] = 1f / (1f + Mathf.Pow((200f * (h + 1) - 450f) / 200f, 2f)) + 0.15f / (h + 1);
        }
        Note(d, 0.02f, 0.2f, 360f, 340f, 300f, wa, 80f, 0.6f, 1f, 0.01f, 0.06f);
        Note(d, 0.26f, 0.38f, 230f, 210f, 175f, hoo, 60f, 0.45f, 0.85f, 0.03f, 0.22f);
        return d;
    }
}
