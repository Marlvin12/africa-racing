using UnityEngine;
using UnityEngine.Rendering;

// Skid marks for every car (GAME_DESIGN_PLAN §6.1): one dynamic mesh ring buffer of `capacity` quads, one material
// (vertex-coloured, alpha-blended), one draw call. TyreFX adds a 0.28 m-wide quad every 0.25 m per skidding wheel;
// the oldest quads are overwritten. Arrays are preallocated and the mesh is re-uploaded at most once per frame, so
// nothing allocates per frame.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class SkidmarkManager : MonoBehaviour
{
    public static SkidmarkManager Instance { get; private set; }

    public int capacity = 2048;
    public float width = 0.28f;
    public float lift = 0.012f;   // D10: 0.02 put skid quads exactly on the old marking tops (z-fight)

    Vector3[] verts;
    Color32[] colors;
    Vector2[] uvs;
    Mesh mesh;
    int next;
    bool dirty;

    /// <summary>Quads written since load (wraps the buffer after `capacity`).</summary>
    public int QuadsAdded { get; private set; }
    public int LiveQuads => Mathf.Min(QuadsAdded, capacity);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// <summary>Managed bytes allocated inside Add/LateUpdate since load (diagnostics; should stay 0).</summary>
    public long AllocatedBytes { get; private set; }
#endif

    void Awake()
    {
        Instance = this;
        verts = new Vector3[capacity * 4];
        colors = new Color32[capacity * 4];
        uvs = new Vector2[capacity * 4];
        var tris = new int[capacity * 6];
        for (int q = 0; q < capacity; q++)
        {
            int v = q * 4, t = q * 6;
            tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
            tris[t + 3] = v + 1; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            uvs[v] = new Vector2(0, 0); uvs[v + 1] = new Vector2(1, 0); uvs[v + 2] = new Vector2(0, 1); uvs[v + 3] = new Vector2(1, 1);
        }
        mesh = new Mesh { name = "Skidmarks", indexFormat = IndexFormat.UInt16 };
        mesh.MarkDynamic();
        mesh.vertices = verts;
        mesh.colors32 = colors;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = GetComponent<MeshRenderer>();
        r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        transform.localScale = Vector3.one;
    }

    void OnDestroy() { if (Instance == this) Instance = null; if (mesh) Destroy(mesh); }

    /// <summary>One quad from the previous mark point (fromL/fromR) to `to` on a surface with normal `n`.
    /// Writes this quad's leading edge into toL/toR so the next quad joins it seamlessly.</summary>
    public void Add(Vector3 fromL, Vector3 fromR, Vector3 to, Vector3 n, Vector3 dir, Color c, float intensity, out Vector3 toL, out Vector3 toR)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        long a0 = System.GC.GetAllocatedBytesForCurrentThread();
#endif
        Vector3 side = Vector3.Cross(n, dir).normalized * (width * 0.5f);
        Vector3 up = n * lift;
        toL = to - side + up; toR = to + side + up;
        int v = next * 4;
        verts[v] = fromL; verts[v + 1] = fromR; verts[v + 2] = toL; verts[v + 3] = toR;
        var c32 = (Color32)new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(intensity));
        colors[v] = c32; colors[v + 1] = c32; colors[v + 2] = c32; colors[v + 3] = c32;
        next = (next + 1) % capacity;
        QuadsAdded++;
        dirty = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        AllocatedBytes += System.GC.GetAllocatedBytesForCurrentThread() - a0;
#endif
    }

    /// <summary>Edge points for a fresh mark start at `p` (no quad written).</summary>
    public void Edge(Vector3 p, Vector3 n, Vector3 dir, out Vector3 l, out Vector3 r)
    {
        Vector3 side = Vector3.Cross(n, dir).normalized * (width * 0.5f);
        l = p - side + n * lift; r = p + side + n * lift;
    }

    void LateUpdate()
    {
        if (!dirty) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        long a0 = System.GC.GetAllocatedBytesForCurrentThread();
#endif
        mesh.vertices = verts;
        mesh.colors32 = colors;
        dirty = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        AllocatedBytes += System.GC.GetAllocatedBytesForCurrentThread() - a0;
#endif
    }
}
