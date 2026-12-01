// GarageStage — the 3D side of the NFS-style garage (docs/UI_POLISH_PLAN.md §5):
//   * GaragePlatform : 6.2 x 3.4 m dark tread-plate pad with an emissive white outline (4 thin quads, HDR 2.5 so URP
//                      Bloom catches it) and a soft amber floor glow decal; the car sits at its centre.
//   * GarageOrbitCam : orbit around the car (yaw drag / right stick, idle auto-drift 4°/s after 3 s, C = "VIEW CAR"
//                      toggles hero framing <-> free orbit, focus presets per CUSTOMIZE tile: wheels low/side, exhaust rear)
//   * RevPreview     : W / RT revs the car's engine sound in the garage (EngineSynth if present, else a sample loop
//                      pitched 0.8 -> 2.1 with a throttle envelope: 0.35 s up, 0.9 s fall), plus a 2 cm body shake.
// The garage environment is UIStaging/garage/garage_warehouse_hall.glb (+ carlift, tire rack, toolbox props), placed by
// the builder in a new "Garage" scene or additively next to MainMenu's turntable (plan §5.2).
using UnityEngine;
using UnityEngine.InputSystem;

public class GaragePlatform : MonoBehaviour
{
    public Vector2 size = new Vector2(6.2f, 3.4f);
    public float lineWidth = 0.022f;   // B17 A124: was 0.05 (a thick white frame that bloomed into a halo)
    [ColorUsage(false, true)] public Color glow = new Color(1.25f, 1.2f, 1.1f, 1f);   // B17 A124: warm white, just over the bloom threshold (was 2.5 HDR)
    Material lineMat;

    public static GaragePlatform Create(Transform parent, Vector3 pos, Shader lit = null)
    {
        var go = new GameObject("Garage Platform");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var p = go.AddComponent<GaragePlatform>();
        p.Build(lit);
        return p;
    }

    void Build(Shader lit)
    {
        var shader = lit ? lit : Shader.Find("Universal Render Pipeline/Lit");
        // pad (slightly raised, dark, low smoothness — tread-plate texture can be added by the builder)
        var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pad.name = "Pad"; pad.transform.SetParent(transform, false);
        pad.transform.localScale = new Vector3(size.x, 0.06f, size.y);
        pad.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        Destroy(pad.GetComponent<Collider>());
        var padMat = new Material(shader) { name = "Garage Pad" };
        padMat.SetColor("_BaseColor", new Color(0.09f, 0.10f, 0.11f));
        padMat.SetFloat("_Smoothness", 0.55f); padMat.SetFloat("_Metallic", 0.6f);
        pad.GetComponent<MeshRenderer>().sharedMaterial = padMat;

        // emissive outline: 4 thin boxes
        lineMat = new Material(shader) { name = "Garage Platform Glow" };
        lineMat.SetColor("_BaseColor", Color.white);
        lineMat.EnableKeyword("_EMISSION");
        lineMat.SetColor("_EmissionColor", glow);
        lineMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        float hx = size.x * 0.5f, hz = size.y * 0.5f, y = 0.0605f;   // flush with the pad top (0.06), a hairline inlay
        Line(new Vector3(0f, y, hz), new Vector3(size.x + lineWidth, 0.002f, lineWidth));
        Line(new Vector3(0f, y, -hz), new Vector3(size.x + lineWidth, 0.002f, lineWidth));
        Line(new Vector3(hx, y, 0f), new Vector3(lineWidth, 0.002f, size.y));
        Line(new Vector3(-hx, y, 0f), new Vector3(lineWidth, 0.002f, size.y));

        // fill light from the outline: a soft white point light under the sills sells the "lit pad" look
        var l = new GameObject("Pad Light").AddComponent<Light>();
        l.transform.SetParent(transform, false); l.transform.localPosition = new Vector3(0f, 0.4f, 0f);
        l.type = LightType.Point; l.range = 4.5f; l.intensity = 0.8f; l.color = PaletteUI.PlatformGlow; l.shadows = LightShadows.None;
    }

    void Line(Vector3 pos, Vector3 scale)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = "Glow Line"; g.transform.SetParent(transform, false);
        g.transform.localPosition = pos; g.transform.localScale = scale;
        Destroy(g.GetComponent<Collider>());
        var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = lineMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>Pulse the outline (on purchase / car switch): HDR x1.8 then settle over 0.5 s.</summary>
    public void Pulse()
    {
        if (!lineMat) return;
        UITween.Run(this, UITween.Ch.Custom, 0.5f, Ease.OutCubic, k => lineMat.SetColor("_EmissionColor", glow * Mathf.Lerp(1.8f, 1f, k)));
    }
}

public class GarageOrbitCam : MonoBehaviour
{
    public Transform target;                    // the car root (pivot at ground centre)
    public float distance = 6.4f, minDistance = 4.2f, maxDistance = 9f;
    public float yaw = -35f, pitch = 9f, height = 0.75f, fov = 38f;
    public float idleDriftDegPerSec = 4f, idleDelay = 3f;
    /// <summary>Metres the look pivot moves along the camera's left: puts the car on the right third behind menu columns.</summary>
    public float screenShift;
    /// <summary>When false the camera ignores mouse/pad look input (menus that use the right stick for other things).</summary>
    public bool userInput = true;
    public enum Focus { Hero, Free, Wheels, Exhaust, Paint, Interior }
    public Focus focus = Focus.Hero;

    float idleT, yawVel, pitchVel, distVel, curYaw, curPitch, curDist;

    // focus presets (yaw relative to the car's forward; 0 = looking at the nose)
    static readonly Vector3[] Presets =     // x = yaw, y = pitch, z = distance
    {
        new Vector3(-35f, 9f, 6.4f),   // Hero: front three-quarter, like the NFS reference
        new Vector3(-35f, 9f, 6.4f),   // Free: starts at hero
        new Vector3(-80f, 3f, 4.4f),   // Wheels: low side view
        new Vector3(160f, 7f, 4.8f),   // Exhaust: rear three-quarter
        new Vector3(-55f, 18f, 7.2f),  // Paint: higher, full body
        new Vector3(-20f, 6f, 1.2f),   // Interior (later)
    };

    float shiftVel, curShift;
    void Start() { curYaw = yaw; curPitch = pitch; curDist = distance; curShift = screenShift; var c = GetComponent<Camera>(); if (c) c.fieldOfView = fov; }

    /// <summary>Menu framing: blend (0.6 s) to an explicit pose; drift keeps orbiting when idleDrift &gt; 0.</summary>
    public void SetPose(float yawDeg, float pitchDeg, float dist, float shift, float idleDrift)
    {
        yaw = yawDeg; pitch = pitchDeg; distance = dist; screenShift = shift; idleDriftDegPerSec = idleDrift; idleT = idleDelay; focus = Focus.Free;
    }

    /// <summary>Jump to the current targets (no blend) — first frame of a screen.</summary>
    public void Snap() { curYaw = yaw; curPitch = pitch; curDist = distance; curShift = screenShift; yawVel = pitchVel = distVel = shiftVel = 0f; }

    public void SetFocus(Focus f)
    {
        focus = f;
        var p = Presets[(int)f];
        yaw = p.x; pitch = p.y; distance = p.z;
        idleT = 0f;
    }

    void LateUpdate()
    {
        if (!target) return;
        float dt = Time.unscaledDeltaTime;
        var ms = Mouse.current; var gp = Gamepad.current;
        Vector2 look = Vector2.zero; float zoom = 0f;
        if (ms != null && ms.rightButton.isPressed) look += ms.delta.ReadValue() * 0.15f;
        if (ms != null) zoom -= ms.scroll.ReadValue().y * 0.004f;
        if (gp != null) look += gp.rightStick.ReadValue() * 120f * dt;
        if (!userInput) { look = Vector2.zero; zoom = 0f; }
        if (look.sqrMagnitude > 0.0001f || Mathf.Abs(zoom) > 0f)
        {
            idleT = 0f; if (focus == Focus.Hero) focus = Focus.Free;
            yaw += look.x; pitch = Mathf.Clamp(pitch - look.y, 1f, 35f);
            distance = Mathf.Clamp(distance + zoom, minDistance, maxDistance);
        }
        else
        {
            idleT += dt;
            if (idleT > idleDelay && (focus == Focus.Hero || focus == Focus.Free)) yaw += idleDriftDegPerSec * dt;
        }
        curYaw = Mathf.SmoothDampAngle(curYaw, yaw, ref yawVel, 0.35f, Mathf.Infinity, dt);
        curPitch = Mathf.SmoothDamp(curPitch, pitch, ref pitchVel, 0.35f, Mathf.Infinity, dt);
        curDist = Mathf.SmoothDamp(curDist, distance, ref distVel, 0.35f, Mathf.Infinity, dt);
        curShift = Mathf.SmoothDamp(curShift, screenShift, ref shiftVel, 0.35f, Mathf.Infinity, dt);
        var rot = target.rotation * Quaternion.Euler(curPitch, curYaw + 180f, 0f);
        var pivot = target.position + Vector3.up * height - rot * Vector3.right * curShift;
        transform.SetPositionAndRotation(pivot - rot * Vector3.forward * curDist, rot);
    }
}

public class RevPreview : MonoBehaviour
{
    public AudioSource loop;          // sample loop (UIStaging/engine/oga_domasx2_loop_2_0.wav) if no EngineSynth
    public Transform body;            // car visual to shake
    public float idlePitch = 0.8f, maxPitch = 2.1f;
    /// <summary>Torque-roll axis in the body's local space (the car's long axis).</summary>
    public Vector3 rollAxis = Vector3.forward;
    float throttle, rev;
    Vector3 bodyHome; Quaternion bodyHomeRot = Quaternion.identity;

    void Start() { if (body) { bodyHome = body.localPosition; bodyHomeRot = body.localRotation; } if (loop) { loop.loop = true; loop.pitch = idlePitch; loop.volume = 0.4f * AudioMix.Master * AudioMix.Sfx; loop.Play(); } }

    /// <summary>Hold = revving (W / RT). The garage screen calls this every frame with the key state.</summary>
    public void Drive(bool held)
    {
        float dt = Time.unscaledDeltaTime;
        throttle = held ? 1f : 0f;
        rev = Mathf.MoveTowards(rev, throttle, dt / (held ? 0.35f : 0.9f));
        if (loop) { loop.pitch = Mathf.Lerp(idlePitch, maxPitch, rev * rev); loop.volume = Mathf.Lerp(0.4f, 0.85f, rev) * AudioMix.Master * AudioMix.Sfx; }
        if (body)
        {
            float s = 0.02f * rev;
            body.localPosition = bodyHome + new Vector3(0f, Mathf.Sin(Time.unscaledTime * 55f) * s * 0.4f, 0f);
            body.localRotation = bodyHomeRot * Quaternion.AngleAxis(-1.2f * rev, rollAxis);   // torque roll, the bit players notice
        }
    }

    public float Rev01 => rev;
}
