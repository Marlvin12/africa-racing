using UnityEngine;

// Pre-baked procedural one-shots / loops (GAME_DESIGN_PLAN §6.7), made once with AudioClip.Create at load.
// Every clip gets a 5 ms fade at each end.
public static class SynthClips
{
    const int Rate = 44100;

    static uint rng = 0x9E3779B9u;
    static float Noise() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 8388608f - 1f; }

    static AudioClip Make(string name, float[] d, bool loop = false)
    {
        if (!loop)
        {
            int f = Mathf.Min(d.Length / 2, (int)(Rate * 0.005f));
            for (int i = 0; i < f; i++) { float g = i / (float)f; d[i] *= g; d[d.Length - 1 - i] *= g; }
        }
        var c = AudioClip.Create(name, d.Length, 1, Rate, false);
        c.SetData(d, 0);
        return c;
    }

    /// <summary>Concrete barrier: 50 Hz thump (0.25 s) + LP noise burst (1.2 kHz, 0.12 s) + metallic ring 523/1187/1873 Hz (0.4 s).</summary>
    public static AudioClip ImpactConcrete()
    {
        int n = (int)(Rate * 0.6f); var d = new float[n]; float lp = 0f, a = 1f - Mathf.Exp(-2f * Mathf.PI * 1200f / Rate);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float thump = Mathf.Sin(2f * Mathf.PI * 50f * t) * Mathf.Exp(-t / 0.08f);
            lp += (Noise() - lp) * a;
            float burst = lp * Mathf.Exp(-t / 0.04f) * 1.6f;
            float ring = (Mathf.Sin(2f * Mathf.PI * 523f * t) + 0.7f * Mathf.Sin(2f * Mathf.PI * 1187f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1873f * t))
                         * 0.18f * Mathf.Exp(-t / 0.13f);
            d[i] = (thump * 0.8f + burst + ring) * 0.6f;
        }
        return Make("impact_concrete", d);
    }

    /// <summary>Car-to-car: mid thump (90 Hz) + plastic crack (HP noise, 30 ms).</summary>
    public static AudioClip ImpactCar()
    {
        int n = (int)(Rate * 0.35f); var d = new float[n]; float prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float thump = Mathf.Sin(2f * Mathf.PI * 90f * t) * Mathf.Exp(-t / 0.07f);
            float w = Noise(); float hp = w - prev; prev = w;
            float crack = hp * (t < 0.03f ? 1f : Mathf.Exp(-(t - 0.03f) / 0.01f));
            d[i] = (thump * 0.8f + crack * 0.7f) * 0.6f;
        }
        return Make("impact_car", d);
    }

    /// <summary>Scrape loop: HP noise around 1.5 kHz with random amplitude jitter (1 s, loops).</summary>
    public static AudioClip ScrapeLoop()
    {
        int n = Rate; var d = new float[n]; float lp = 0f, lp2 = 0f, jitter = 1f;
        float a = 1f - Mathf.Exp(-2f * Mathf.PI * 1500f / Rate), b = 1f - Mathf.Exp(-2f * Mathf.PI * 4000f / Rate);
        for (int i = 0; i < n; i++)
        {
            float w = Noise();
            lp += (w - lp) * a; lp2 += (w - lp2) * b;
            if (i % 441 == 0) jitter = 0.55f + 0.45f * Mathf.Abs(Noise());
            d[i] = (lp2 - lp) * jitter * 1.4f;
        }
        return Make("scrape_loop", d, true);
    }

    /// <summary>Nitro whoosh: noise swept up through a band (0.6 s).</summary>
    public static AudioClip Whoosh()
    {
        int n = (int)(Rate * 0.6f); var d = new float[n]; float low = 0f, band = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float hz = Mathf.Lerp(300f, 2600f, t * t);
            float f = 2f * Mathf.Sin(Mathf.PI * hz / Rate);
            low += f * band; float hi = Noise() - low - 0.5f * band; band += f * hi;
            float env = Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 1.4f));
            d[i] = band * env * 0.7f;
        }
        return Make("nitro_whoosh", d);
    }

    /// <summary>Nitro hiss loop: bright noise (1 s, loops).</summary>
    public static AudioClip Hiss()
    {
        int n = Rate; var d = new float[n]; float prev = 0f;
        for (int i = 0; i < n; i++) { float w = Noise(); d[i] = (w - prev) * 0.35f; prev = w; }
        return Make("nitro_hiss", d, true);
    }
}
