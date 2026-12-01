using UnityEngine;

// RW2-VF (VICFALLS_SPEC §7.5): the gorge-wall scan modules face into the chasm. A camera standing behind a module's
// face plane (on the rim above it, which is where the track runs) cannot see that face, but the module is still inside
// the frustum and costs its full LOD. This switches such modules off; everything else is left to their LODGroups.
// Deep tiers and the leg scree also go off for a far rim-level camera. Aerial cameras (well above the rim) see every module.
public class GorgeScanCuller : MonoBehaviour
{
    public GameObject[] modules;
    public Vector3[] points;      // a point on the face plane (rim line), world space
    public Vector3[] normals;     // horizontal, into the chasm (zero = no facing test, e.g. the scree caps)
    public float[] maxDist;       // rim-level cameras only: beyond this the module is off (deep tiers sit in the mist; 0 = no cap)
    public float margin = 2f;     // a camera less than this far in front of the plane still counts as behind
    public float aerialHeight = 60f;
    public LODGroup[] lodGroups;  // every scan instance; thresholds baked for lodBias 1
    float[][] baked; float appliedBias = -1f;

    // LOD distances are specified in metres (0-120 / 120-260 / cull). Unity scales LOD thresholds by QualitySettings.lodBias,
    // which differs per quality level (1..2), so the baked thresholds are rescaled to the live bias. Below 1 (Low) the bias applies.
    void ApplyBias()
    {
        float b = Mathf.Max(1f, QualitySettings.lodBias);
        if (lodGroups == null || Mathf.Approximately(b, appliedBias)) return;
        if (baked == null)
        {
            baked = new float[lodGroups.Length][];
            for (int i = 0; i < lodGroups.Length; i++)
            {
                if (!lodGroups[i]) continue;
                var l = lodGroups[i].GetLODs(); baked[i] = new float[l.Length];
                for (int k = 0; k < l.Length; k++) baked[i][k] = l[k].screenRelativeTransitionHeight;
            }
        }
        for (int i = 0; i < lodGroups.Length; i++)
        {
            if (!lodGroups[i] || baked[i] == null) continue;
            var l = lodGroups[i].GetLODs();
            for (int k = 0; k < l.Length; k++) l[k].screenRelativeTransitionHeight = Mathf.Min(0.98f - 0.01f * k, baked[i][k] * b);
            lodGroups[i].SetLODs(l);
        }
        appliedBias = b;
    }

    void Start() { ApplyBias(); }

    static readonly Camera[] cams = new Camera[8];

    void LateUpdate()
    {
        if ((Time.frameCount & 63) == 0) ApplyBias();
        if (modules == null) return;
        int nc = Camera.GetAllCameras(cams);
        for (int i = 0; i < modules.Length; i++)
        {
            var m = modules[i]; if (!m) continue;
            bool show = false;
            for (int c = 0; c < nc && !show; c++)
            {
                Vector3 d = cams[c].transform.position - points[i];
                float md = maxDist != null && i < maxDist.Length ? maxDist[i] : 0f;
                show = d.y > aerialHeight
                    || ((normals[i] == Vector3.zero || Vector3.Dot(d, normals[i]) > margin) && (md <= 0f || d.sqrMagnitude < md * md));
            }
            if (m.activeSelf != show) m.SetActive(show);
        }
    }

    void OnDisable()
    {
        if (modules == null) return;
        foreach (var m in modules) if (m) m.SetActive(true);
    }
}
