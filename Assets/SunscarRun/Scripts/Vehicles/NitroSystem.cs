using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// "SUNSCAR BOOST" (GAME_DESIGN_PLAN §6.3). One per car; the player and the AI use the same rules and numbers
// (VehicleConfig nitro*). Hold Left Shift / gamepad West (or externalNitro when the car is externally driven).
// Tank 0..1 starts at nitroStart, drains nitroDrainPerSec while boosting, refills only when earned: drifting,
// drafting, overtakes, clean sectors. CarController reads TorqueScale; ChaseCamFX reads Boost01 for the FOV kick.
// Runs before CarController (and after AIDriver at -20) so this step's boost applies to this step's torque.
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(CarController))]
public class NitroSystem : MonoBehaviour
{
    [Tooltip("Exhaust flame material (additive, HDR tint); flames are skipped when empty")]
    public Material flameMaterial;
    [Tooltip("Tailpipe positions in the car root's local space")]
    public Vector3[] tailpipes = { new Vector3(-0.32f, 0.42f, -2.28f), new Vector3(0.32f, 0.42f, -2.28f) };
    [Tooltip("Player only: whoosh + hiss (2D)")]
    public bool playAudio;

    public float Tank { get; private set; }
    public bool Active { get; private set; }
    /// <summary>0..1 eased boost amount (FOV, flames, audio).</summary>
    public float Boost01 { get; private set; }
    /// <summary>Drive-torque multiplier for CarController this physics step.</summary>
    public float TorqueScale { get; private set; } = 1f;
    public bool Wanted { get; private set; }
    /// <summary>Fires on a press with less than nitroMinActivation in the tank (HUD flashes red).</summary>
    public event Action Denied;
    public int Overtakes { get; private set; }
    public int CleanSectors { get; private set; }

    CarController car;
    Racer racer;
    Rigidbody rb;
    VehicleConfig cfg;
    RaceManager manager;
    PositionTracker tracker;
    readonly List<CarController> others = new List<CarController>();
    bool wasWanted;
    int lastPosition;
    int sectorIndex = int.MinValue;
    bool wallHitThisSector;
    ParticleSystem[] flames;
    AudioSource whoosh, hiss;
    static AudioClip whooshClip, hissClip;

    /// <summary>Set by the driver (AI or tests) when the car is externally driven.</summary>
    public bool externalNitro;

    void Awake()
    {
        car = GetComponent<CarController>();
        racer = GetComponent<Racer>();
        rb = GetComponent<Rigidbody>();
        cfg = car.config ? car.config : ScriptableObject.CreateInstance<VehicleConfig>();
        Tank = cfg.nitroStart;
        BuildFlames();
        if (playAudio) BuildAudio();
    }

    void Start()
    {
        manager = FindFirstObjectByType<RaceManager>();
        tracker = FindFirstObjectByType<PositionTracker>();
        foreach (var c in FindObjectsByType<CarController>(FindObjectsSortMode.None)) if (c != car) others.Add(c);
    }

    /// <summary>Wall contact this sector (ImpactFX): no clean-sector bonus.</summary>
    public void NotifyWallHit() => wallHitThisSector = true;

    public void SetTank(float t) => Tank = Mathf.Clamp01(t);

    // D5 rewind. wasWanted (the input edge) is deliberately not restored, so a rewind never fakes a press.
    public struct RewindState { public float tank, boost; public bool active, wallHit; public int lastPosition, sectorIndex, overtakes, cleanSectors; }

    public RewindState CaptureRewind() => new RewindState
    {
        tank = Tank, boost = Boost01, active = Active, wallHit = wallHitThisSector,
        lastPosition = lastPosition, sectorIndex = sectorIndex, overtakes = Overtakes, cleanSectors = CleanSectors,
    };

    public void RestoreRewind(in RewindState s)
    {
        Tank = s.tank; Boost01 = s.boost; Active = s.active; wallHitThisSector = s.wallHit;
        lastPosition = s.lastPosition; sectorIndex = s.sectorIndex; Overtakes = s.overtakes; CleanSectors = s.cleanSectors;
        TorqueScale = 1f;
    }

    bool ReadInput()
    {
        if (!car.InputEnabled) return false;
        if (car.useExternalInput) return externalNitro;
        bool on = false;
        var kb = Keyboard.current;
        if (kb != null) on |= kb.leftShiftKey.isPressed;
        var gp = Gamepad.current;
        if (gp != null) on |= gp.buttonWest.isPressed;
        return on;
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        bool want = ReadInput();
        Wanted = want;
        bool pressed = want && !wasWanted;
        wasWanted = want;
        bool racing = manager == null || racer == null || manager.IsRacing(racer);

        if (pressed && !Active && Tank < cfg.nitroMinActivation) Denied?.Invoke();
        bool canStart = Tank >= cfg.nitroMinActivation;
        Active = want && racing && Tank > 0f && (Active || canStart) && car.Throttle > 0.1f;
        if (Active) Tank = Mathf.Max(0f, Tank - cfg.nitroDrainPerSec * dt);
        else if (racing) Refill(dt);
        float speed = car.Speed;
        TorqueScale = Active && speed < car.topSpeed * cfg.nitroSpeedCapMul ? cfg.nitroTorqueMul : 1f;
    }

    void Refill(float dt)
    {
        float kmh = car.SpeedKmh;
        if (car.Grounded && kmh > cfg.nitroDriftMinKmh && Mathf.Abs(car.SlipAngleDeg) > cfg.nitroDriftSlipDeg)
            Tank += cfg.nitroDriftRefill * dt;
        if (kmh > 30f && Drafting()) Tank += cfg.nitroDraftRefill * dt;
        if (racer)
        {
            int pos = racer.Position;
            if (lastPosition > 0 && pos > 0 && pos < lastPosition && manager && manager.State == RaceState.Running)
            { Tank += cfg.nitroOvertakeBonus * (lastPosition - pos); Overtakes += lastPosition - pos; }
            lastPosition = pos;
            float L = tracker && tracker.path ? tracker.path.Length : 0f;
            if (L > 1f && racer.Progress > 0f)
            {
                int sec = Mathf.FloorToInt(racer.Progress / (L / 3f));
                if (sectorIndex == int.MinValue) sectorIndex = sec;
                else if (sec > sectorIndex)
                {
                    if (!wallHitThisSector) { Tank += cfg.nitroCleanSectorBonus; CleanSectors++; }
                    sectorIndex = sec; wallHitThisSector = false;
                }
            }
        }
        Tank = Mathf.Clamp01(Tank);
    }

    bool Drafting()
    {
        Vector3 p = transform.position, f = transform.forward;
        float range2 = cfg.nitroDraftRange * cfg.nitroDraftRange, cosCone = Mathf.Cos(cfg.nitroDraftConeDeg * Mathf.Deg2Rad);
        for (int i = 0; i < others.Count; i++)
        {
            var o = others[i];
            if (!o) continue;
            Vector3 d = o.transform.position - p;
            float d2 = d.sqrMagnitude;
            if (d2 > range2 || d2 < 1f) continue;
            if (Vector3.Dot(d, f) / Mathf.Sqrt(d2) >= cosCone) return true;
        }
        return false;
    }

    void Update()
    {
        Boost01 = Mathf.MoveTowards(Boost01, Active ? 1f : 0f, Time.deltaTime * 5f);   // 0.2 s tween
        if (flames != null)
            for (int i = 0; i < flames.Length; i++)
            {
                var em = flames[i].emission;
                em.rateOverTime = Active ? 90f : 0f;
            }
        if (hiss)
        {
            float bus = AudioMix.Master * AudioMix.Sfx;
            hiss.volume = 0.35f * bus * Boost01;
            if (Active && !hiss.isPlaying) hiss.Play();
            else if (!Active && Boost01 <= 0f && hiss.isPlaying) hiss.Stop();
            if (Active && Boost01 < 0.25f && whoosh && !whoosh.isPlaying) whoosh.PlayOneShot(whooshClip, 0.7f * bus);
        }
    }

    // ---- exhaust flames: 2 cone emitters, ZimYellow core → MbCurbRed, lifetime 0.12 s ----
    void BuildFlames()
    {
        if (!flameMaterial) return;
        flames = new ParticleSystem[tailpipes.Length];
        for (int i = 0; i < tailpipes.Length; i++)
        {
            var go = new GameObject("Nitro Flame " + i);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = tailpipes[i];
            go.transform.localRotation = Quaternion.LookRotation(Vector3.back);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f; main.loop = true; main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
            main.startColor = Palette.ZimYellow;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 40;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 6f; shape.radius = 0.04f;
            var em = ps.emission; em.rateOverTime = 0f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Palette.ZimYellow, 0f), new GradientColorKey(Palette.Mbare.CurbRed, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1f, 1, 0.3f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = flameMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
            flames[i] = ps;
        }
    }

    void BuildAudio()
    {
        if (!whooshClip) whooshClip = SynthClips.Whoosh();
        if (!hissClip) hissClip = SynthClips.Hiss();
        var go = new GameObject("Nitro Audio");
        go.transform.SetParent(transform, false);
        whoosh = go.AddComponent<AudioSource>(); whoosh.playOnAwake = false; whoosh.spatialBlend = 0f;
        hiss = go.AddComponent<AudioSource>(); hiss.playOnAwake = false; hiss.loop = true; hiss.clip = hissClip; hiss.spatialBlend = 0f; hiss.volume = 0f;
    }
}
