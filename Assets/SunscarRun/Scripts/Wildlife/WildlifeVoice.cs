// WildlifeVoice — plays one WildlifeClips call from a 3D source (WL1, docs/WILDLIFE_PLAN.md §6): on a timer, and/or
// when a car comes near (the fish eagle calls as you pass under it). Level = volume × AudioMix.Ambient, so the Ambient
// slider applies. One-shots only: no OnAudioFilterRead, no per-frame DSP.
using UnityEngine;

public class WildlifeVoice : MonoBehaviour
{
    public WildlifeCall call = WildlifeCall.FishEagle;
    [Tooltip("Level before the Ambient bus")] public float volume = 0.9f;
    [Tooltip("Audible range, metres (inverse rolloff, fades to 0 at max)")] public float minDistance = 25f, maxDistance = 400f;
    [Tooltip("Seconds between calls on the timer; x <= 0 turns the timer off")] public Vector2 interval = new Vector2(25f, 55f);
    [Tooltip("Also call when a car comes this close (0 = off)")] public float triggerDistance;
    [Tooltip("Minimum seconds between two calls from this voice")] public float cooldown = 18f;
    [Tooltip("Random pitch spread (0.05 = ±5 %)")] public float pitchSpread = 0.05f;
    [Tooltip("Silent until the race clock passes this (so the grid is not noisy)")] public float startDelay = 3f;

    public int Calls { get; private set; }
    public AudioSource Source { get; private set; }

    float nextTimer, lastCall = -999f, nextScan;
    bool armed = true;
    uint rng = 0x7F4A7C15u;
    float Rand(float a, float b) { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return a + (b - a) * ((rng & 0xFFFFFF) / 16777216f); }

    void Awake()
    {
        rng ^= (uint)GetInstanceID();
        Source = SynthClip.MakeSource(gameObject, true, minDistance, maxDistance, 160);
        Source.loop = false;
        Source.clip = WildlifeClips.Get(call);
    }

    void Start() { nextTimer = Time.time + startDelay + (interval.x > 0f ? Rand(0f, interval.y) : 0f); }

    public void CallNow()
    {
        if (!Source || Time.time - lastCall < 0.5f) return;
        lastCall = Time.time; Calls++;
        Source.pitch = 1f + Rand(-pitchSpread, pitchSpread);
        Source.volume = Mathf.Clamp01(volume * AudioMix.Ambient / Mathf.Max(0.01f, AudioMix.DefaultAmbient) * 0.5f);
        Source.Play();
    }

    void Update()
    {
        float now = Time.time;
        if (now < startDelay) return;
        bool ready = now - lastCall >= cooldown;
        if (interval.x > 0f && now >= nextTimer)
        {
            nextTimer = now + Rand(interval.x, interval.y);
            if (ready) { CallNow(); return; }
        }
        if (triggerDistance <= 0f || now < nextScan) return;
        nextScan = now + 0.3f;
        var dir = WildlifeDirector.Instance;
        if (!dir) return;
        float d2 = dir.NearestCarSqr(transform.position, out _);
        bool near = d2 < triggerDistance * triggerDistance;
        if (near && armed && ready) { CallNow(); armed = false; }
        else if (!near && d2 > triggerDistance * triggerDistance * 2.25f) armed = true;     // re-arm once the car is 1.5× away
    }
}
