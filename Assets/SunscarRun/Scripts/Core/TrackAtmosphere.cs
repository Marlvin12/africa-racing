using UnityEngine;

// TV-0 (TRACK_VIEWS_PLAN §3, task 0.4): per-track height-fog parameters for the Sunscar/HeightFog full-screen pass.
// Each track build writes the values (TrackViews.Apply). Kill switch: disable this component (or density 0 and no
// local volume) and the pass returns transparent at once. The renderer feature itself is off on PC_Low.
[ExecuteAlways]
public class TrackAtmosphere : MonoBehaviour
{
    [Header("Height fog")]
    public Color fogColor = new Color(0.9f, 0.85f, 0.75f);
    [Tooltip("Extinction per metre at the base height. 0 = neutral (no fog from the pass)")]
    public float density = 0f;
    public float baseHeight = 0f;
    [Tooltip("Metres over which the density falls by 1/e")]
    public float falloff = 60f;
    [Range(0f, 1f)] public float maxOpacity = 0.85f;
    [Tooltip("No fog closer than this (metres)")]
    public float startDistance = 0f;

    [Header("Sun inscatter")]
    public Color sunColor = new Color(1f, 0.85f, 0.65f);
    [Range(0f, 1f)] public float inscatter = 0.5f;

    [Header("Sky")]
    [Tooltip("Fog blends into the sky up to this many degrees above the horizon")]
    public float horizonBlendDeg = 2f;
    public float skyDistance = 3000f;

    [Header("Local volume (one AABB, e.g. the falls spray)")]
    public float volumeDensity = 0f;
    public Vector3 volumeMin, volumeMax;

    static readonly int IdColor = Shader.PropertyToID("_SrFogColor"), IdParams = Shader.PropertyToID("_SrFogParams"),
        IdSun = Shader.PropertyToID("_SrFogSun"), IdSunColor = Shader.PropertyToID("_SrFogSunColor"),
        IdVolMin = Shader.PropertyToID("_SrFogVolMin"), IdVolMax = Shader.PropertyToID("_SrFogVolMax"), IdMisc = Shader.PropertyToID("_SrFogMisc");

    void OnEnable() => Push();
    void OnValidate() => Push();
    void OnDisable() => Neutral();

    void LateUpdate()
    {
        // the sun can be rotated at runtime (sky presets); keep the inscatter direction on the live light
        var sun = RenderSettings.sun;
        if (sun) Shader.SetGlobalVector(IdSun, new Vector4(-sun.transform.forward.x, -sun.transform.forward.y, -sun.transform.forward.z, inscatter));
    }

    public void Push()
    {
        if (!isActiveAndEnabled) { Neutral(); return; }
        Shader.SetGlobalVector(IdColor, fogColor.linear);
        Shader.SetGlobalVector(IdParams, new Vector4(Mathf.Max(0f, density), baseHeight, Mathf.Max(1f, falloff), maxOpacity));
        var sun = RenderSettings.sun;
        Vector3 toSun = sun ? -sun.transform.forward : Vector3.up;
        Shader.SetGlobalVector(IdSun, new Vector4(toSun.x, toSun.y, toSun.z, inscatter));
        Shader.SetGlobalVector(IdSunColor, sunColor.linear);
        Shader.SetGlobalVector(IdVolMin, new Vector4(volumeMin.x, volumeMin.y, volumeMin.z, Mathf.Max(0f, volumeDensity)));
        Shader.SetGlobalVector(IdVolMax, new Vector4(volumeMax.x, volumeMax.y, volumeMax.z, 0f));
        Shader.SetGlobalVector(IdMisc, new Vector4(horizonBlendDeg, startDistance, skyDistance, 0f));
    }

    /// Kill switch: the pass early-outs when both densities are 0.
    public static void Neutral()
    {
        Shader.SetGlobalVector(IdParams, Vector4.zero);
        Shader.SetGlobalVector(IdVolMin, Vector4.zero);
    }
}
