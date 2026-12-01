using System.Collections.Generic;
using UnityEngine;

// B18b (A005 rider): the player GT3 R's steering wheel is baked into the cabin/cage mesh (no STEER_HR node), so it
// could not turn. At bind time this finds the wheel as one connected triangle island of a body mesh in front of the
// cockpit eye (rim-sized: 0.22–0.45 m wide, ≤ 0.16 m deep), moves those triangles into their own mesh under a new
// "Steer Pivot" (at the island centre, local Z along the eye → wheel line, like the scene builder's pivot), and gives
// the source renderer a per-instance copy of its mesh without them. Runs once per bind; no per-frame cost, +1 renderer.
public static class SteerWheelSplit
{
    public static Transform Make(CarController car, Transform eye)
    {
        if (!car || !eye) return null;
        var root = car.transform;
        var body = car.bodyVisual ? car.bodyVisual : root;
        Vector3 expect = root.InverseTransformPoint(eye.position + eye.forward * 0.55f - eye.up * 0.25f);
        foreach (var mf in body.GetComponentsInChildren<MeshFilter>(false))
        {
            var r = mf.GetComponent<MeshRenderer>();
            var m = mf.sharedMesh;
            if (!r || !r.enabled || !m || !m.isReadable || m.vertexCount > 40000 || m.subMeshCount != 1) continue;
            var bl = r.bounds; bl.Expand(0.05f);
            if (!bl.Contains(root.TransformPoint(expect))) continue;
            var piv = Split(root, mf, r, eye, expect);
            if (piv) return piv;
        }
        return null;
    }

    static Transform Split(Transform root, MeshFilter mf, MeshRenderer r, Transform eye, Vector3 expect)
    {
        var m = mf.sharedMesh; var v = m.vertices; var t = m.triangles;
        var lp = new Vector3[v.Length];
        for (int i = 0; i < v.Length; i++) lp[i] = root.InverseTransformPoint(mf.transform.TransformPoint(v[i]));
        // weld by position, then union-find over triangles
        var key = new Dictionary<Vector3Int, int>(); var par = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var k = Vector3Int.RoundToInt(lp[i] * 2000f);
            if (!key.TryGetValue(k, out int w)) { w = i; key[k] = i; }
            par[i] = w;
        }
        int F(int a) { while (par[a] != a) { par[a] = par[par[a]]; a = par[a]; } return a; }
        for (int i = 0; i < t.Length; i += 3)
        {
            int a = F(t[i]), b = F(t[i + 1]), c = F(t[i + 2]);
            if (b != a) par[b] = a;
            c = F(c); if (c != a) par[c] = a;
        }
        var islands = new Dictionary<int, List<int>>();
        for (int i = 0; i < t.Length; i += 3)
        {
            int k = F(t[i]);
            if (!islands.TryGetValue(k, out var l)) islands[k] = l = new List<int>();
            l.Add(i);
        }
        List<int> best = null; float bestD = 0.2f; Bounds bestB = default;
        foreach (var l in islands.Values)
        {
            if (l.Count < 60) continue;
            var b = new Bounds(lp[t[l[0]]], Vector3.zero);
            foreach (int i in l) { b.Encapsulate(lp[t[i]]); b.Encapsulate(lp[t[i + 1]]); b.Encapsulate(lp[t[i + 2]]); }
            if (b.size.x < 0.22f || b.size.x > 0.45f || b.size.y < 0.08f || b.size.y > 0.4f || b.size.z > 0.16f) continue;
            float d = (b.center - expect).magnitude;
            if (d < bestD) { bestD = d; best = l; bestB = b; }
        }
        if (best == null) return null;

        var inWheel = new HashSet<int>(best);
        var keep = new List<int>(t.Length);
        for (int i = 0; i < t.Length; i += 3) if (!inWheel.Contains(i)) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
        var cage = Object.Instantiate(m); cage.name = m.name + " (no wheel)";
        cage.SetTriangles(keep, 0);
        mf.sharedMesh = cage;

        // pivot at the wheel centre, Z along the eye → wheel line (the wheel faces the driver)
        Vector3 cW = root.TransformPoint(bestB.center);
        var pivot = new GameObject("Steer Pivot").transform;
        pivot.SetParent(mf.transform.parent, false);
        pivot.SetPositionAndRotation(cW, Quaternion.LookRotation((cW - eye.position).normalized, root.up));

        // wheel mesh in pivot space (only the island's vertices)
        var remap = new Dictionary<int, int>(); var wv = new List<Vector3>(); var wn = new List<Vector3>(); var wuv = new List<Vector2>(); var wt = new List<int>();
        var n = m.normals; var uv = m.uv; var tan = m.tangents; var wtan = new List<Vector4>();
        bool hasN = n.Length == v.Length, hasUv = uv.Length == v.Length, hasT = tan.Length == v.Length;
        foreach (int i in best)
            for (int j = 0; j < 3; j++)
            {
                int vi = t[i + j];
                if (!remap.TryGetValue(vi, out int ni))
                {
                    ni = wv.Count; remap[vi] = ni;
                    wv.Add(pivot.InverseTransformPoint(mf.transform.TransformPoint(v[vi])));
                    if (hasN) wn.Add(pivot.InverseTransformDirection(mf.transform.TransformDirection(n[vi])));
                    if (hasUv) wuv.Add(uv[vi]);
                    if (hasT) { var d = pivot.InverseTransformDirection(mf.transform.TransformDirection(tan[vi])); wtan.Add(new Vector4(d.x, d.y, d.z, tan[vi].w)); }
                }
                wt.Add(ni);
            }
        var wm = new Mesh { name = "Steering Wheel (split)" };
        wm.SetVertices(wv); if (hasN) wm.SetNormals(wn); if (hasUv) wm.SetUVs(0, wuv); if (hasT) wm.SetTangents(wtan);
        wm.SetTriangles(wt, 0); wm.RecalculateBounds();
        var go = new GameObject("Steering Wheel", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(pivot, false);
        go.GetComponent<MeshFilter>().sharedMesh = wm;
        var wr = go.GetComponent<MeshRenderer>();
        wr.sharedMaterials = r.sharedMaterials;
        wr.shadowCastingMode = r.shadowCastingMode; wr.receiveShadows = r.receiveShadows;
        wr.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
        return pivot;
    }
}
