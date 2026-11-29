using UnityEngine;

// Menu music (UI_POLISH_PLAN §10a.5, GAME_DESIGN_PLAN §6.7 P2): a procedural mbira-inspired loop. Karplus–Strong plucks
// (short, bright, metallic decay) play two interlocking 12-pulse lines in a G pentatonic, the way mbira players split the
// kushaura / kutsinhira parts, over a soft hosho shaker and a low sub pulse. Rendered once into a looping AudioClip
// (~13 s, mono 32 kHz) on first use; gain = Master (AudioListener) × AudioMix.Music.
public class MenuMusic : MonoBehaviour
{
    const int Rate = 32000;
    const float Bpm = 112f;
    static AudioClip clip;
    AudioSource src;
    float duck = 1f, duckTarget = 1f;

    public static MenuMusic Create(Transform parent)
    {
        var go = new GameObject("Menu Music");
        go.transform.SetParent(parent, false);
        var m = go.AddComponent<MenuMusic>();
        m.src = go.AddComponent<AudioSource>();
        m.src.clip = Clip(); m.src.loop = true; m.src.spatialBlend = 0f; m.src.playOnAwake = false;
        m.src.ignoreListenerPause = true; m.src.priority = 16;
        m.src.volume = 0f;
        m.src.Play();
        return m;
    }

    /// <summary>Duck (0..1 gain) while e.g. the garage revs the engine.</summary>
    public void Duck(float gain) => duckTarget = Mathf.Clamp01(gain);

    void Update()
    {
        duck = Mathf.MoveTowards(duck, duckTarget, Time.unscaledDeltaTime * 2f);
        float target = 0.55f * AudioMix.Music * duck;
        src.volume = Mathf.MoveTowards(src.volume, target, Time.unscaledDeltaTime * 0.6f);   // 1.5 s fade-in
    }

    public static AudioClip Clip()
    {
        if (clip) return clip;
        // 4 bars of 12 pulses (12/8 feel) at 112 bpm dotted-quarter = 3 pulses per beat
        float pulse = 60f / Bpm / 3f;
        const int Pulses = 48;
        int n = Mathf.CeilToInt(Pulses * pulse * Rate);
        var d = new float[n];
        var rng = new System.Random(11);
        // G pentatonic (G A B D E) across two octaves; the left-hand bass keys + right-hand treble keys
        float[] keys = { 98.0f, 110.0f, 123.5f, 146.8f, 164.8f, 196.0f, 220.0f, 246.9f, 293.7f, 329.6f, 392.0f, 440.0f };
        // kushaura (lead) and kutsinhira (interlock, offset by one pulse): key indices per pulse, -1 = rest
        int[] lead = { 5, -1, 7, 3, -1, 8, 5, -1, 9, 4, -1, 7,  5, -1, 7, 2, -1, 8, 6, -1, 9, 3, -1, 7 };
        int[] inter = { -1, 10, -1, -1, 9, -1, -1, 8, -1, -1, 10, -1, -1, 11, -1, -1, 9, -1, -1, 8, -1, -1, 7, -1 };
        int[] bass = { 0, 0, 3, 1 };   // one low key per bar
        for (int p = 0; p < Pulses; p++)
        {
            int start = Mathf.RoundToInt(p * pulse * Rate);
            int li = lead[p % lead.Length], ii = inter[p % inter.Length];
            if (li >= 0) Pluck(d, start, keys[li], 0.30f, 1.6f, rng);
            if (ii >= 0) Pluck(d, start + Mathf.RoundToInt(pulse * Rate * 0.08f), keys[ii], 0.20f, 1.2f, rng);
            if (p % 12 == 0) Pluck(d, start, keys[bass[p / 12 % 4]] * 0.5f, 0.42f, 2.6f, rng);
            // hosho: filtered noise burst on every pulse, accent on the beat
            float acc = p % 3 == 0 ? 0.05f : 0.025f;
            Shaker(d, start, acc, rng);
        }
        // seamless loop: wrap the tail (decays past the end) back onto the head
        Normalise(d, 0.6f);
        clip = AudioClip.Create("Menu Music (mbira loop)", n, 1, Rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    // Karplus–Strong with a brightness blend: metallic, fast-decaying tine.
    static void Pluck(float[] d, int start, float hz, float gain, float seconds, System.Random rng)
    {
        int period = Mathf.Max(2, Mathf.RoundToInt(Rate / hz));
        var buf = new float[period];
        for (int i = 0; i < period; i++) buf[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
        int len = Mathf.RoundToInt(seconds * Rate), idx = 0;
        float decay = Mathf.Pow(0.001f, 1f / len);   // -60 dB over `seconds`
        float env = 1f, buzz = 0f;
        for (int i = 0; i < len; i++)
        {
            int k = (start + i) % d.Length;     // wrap: the loop's tail rings into its head
            int j = (idx + 1) % period;
            float v = 0.5f * (buf[idx] + buf[j]) * 0.996f;
            float s = buf[idx];
            buf[idx] = v; idx = j;
            env *= decay;
            // mbira "buzz" (bottle-cap rattle): a little rectified ring on top of the tine
            buzz = 0.92f * buzz + 0.08f * Mathf.Abs(s);
            d[k] += gain * env * (s + 0.12f * buzz);
        }
    }

    static void Shaker(float[] d, int start, float gain, System.Random rng)
    {
        int len = Rate / 18;
        float prev = 0f;
        for (int i = 0; i < len; i++)
        {
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            float hp = w - prev; prev = w;
            float env = Mathf.Exp(-6f * i / len) * Mathf.Clamp01(i / 40f);
            d[(start + i) % d.Length] += gain * hp * env;
        }
    }

    static void Normalise(float[] d, float peak)
    {
        float m = 1e-6f;
        for (int i = 0; i < d.Length; i++) m = Mathf.Max(m, Mathf.Abs(d[i]));
        float k = peak / m;
        for (int i = 0; i < d.Length; i++) d[i] *= k;
    }
}
