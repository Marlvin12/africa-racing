using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// RoadGen — one welded, chunked road surface per track (docs/ROADS_PLAN.md, D9/D10 road rebuild). Used by AgentScripts/BuildScene.cs at build time only.
//
// Replaces BuildScene's stacked flat ribbons (road 0.03 / run-off 0.04 / lines 0.042 / curb 0.06, each its own mesh) with ONE
// cross-section grid: run-off | curb (ramped, no step) | road (crowned) with the edge lines and centre dashes as their own
// SUBMESH over the SAME vertices. Nothing is coplanar or stacked, so nothing can z-fight, and there are no open risers to see
// the ground through. Run-off widths are smoothed (C1, no 15–19° wall kinks), inner offsets are clamped to the local radius
// (no folds), V is metre-based and scaled so the lap is a whole number of texture periods (no seam at the S/F line), normals
// are computed from the global grid (no lighting seams between chunks).
//
// Colliders: one MeshCollider per surface region (road incl. paint, curb L/R, run-off/verge runs), all cut from the same
// grid, so boundary vertices are identical → no height steps for the WheelCollider raycasts. Surface lookup stays
// GetComponentInParent<Surface>() per collider (CarController / TyreFX / SurfaceSound unchanged).
//
// TrackPath / RacingLine are untouched: hw[] and curb[] are used as given (only run-off/wall offsets are smoothed/clamped),
// so AI halfWidths and the racing line are bit-identical. Walls must be built from Output.faceL/faceR (see ROADS_PLAN §4).
public static class RoadGen
{
    public enum Slot { Asphalt = 0, Paint = 1, Curb = 2, RunOff = 3, Verge = 4, AsphaltAlt = 5, PaintL = 6 }
    public const int SlotCount = 7;
    public enum Region { Road, CurbL, CurbR, RunOffL, RunOffR, VergeL, VergeR, RoadAlt }

    public sealed class Input
    {
        public IList<Vector3> centre;                 // closed loop, flat (y = 0), index 0 = S/F line
        public float[] hw, curb, runL, runR;          // per sample, metres (hw = half road width)
        public float[] thL, thR;                      // wall thickness per sample (clamp includes the wall's far face); null = 0.6
        public Func<int, int, bool> verge;            // (sample, side -1 L / +1 R) → earth verge instead of asphalt run-off
        public Func<int, bool> alt;                   // sample → alternate road surface (Victoria Falls wet run, Cape Town cobbles) → Slot.AsphaltAlt
        public bool paintLSeparate;                   // left edge line in its own slot (Cape Town yellow)
        public float baseY = 0.03f;                   // road edge height (as today)
        public float crown = 0.01f;                   // 1 % cross-slope from the centre to each edge (+5–7 cm at the crown)
        public float curbHeight = 0.035f, curbRampIn = 0.25f, curbRampOut = 0.10f;
        public float runOffDrop = 0.01f;              // run-off falls this much toward the wall (never below baseY - drop)
        public float lineIn = 0.5f, lineOut = 0.3f;   // edge line occupies hw-lineIn .. hw-lineOut (as today)
        public bool edgeLines = true;                 // painted edge lines (Savanna has none)
        public bool dashes = true;                    // centre dashes (Victoria Falls / Cape Town have none)
        public float dashHalf = 0.075f, dashOn = 3f, dashPeriod = 9f, dashFirst = 20f, dashLastGap = 10f; // lap metres
        public float smoothRunOff = 15f;              // opening half window (m) on runL/runR; 0 = off
        public float innerClamp = 0.85f;              // inner offsets ≤ innerClamp · local radius
        public float uvPeriod = 8f;                   // V period that must close exactly at the S/F line
        public float chunkLength = 100f;              // visual chunk length (frustum culling)
        public float[] racingLat;                     // optional racing-line lateral offset per sample → vertex colour R (wear mask)
        public float wearSigma = 1.1f;
    }

    public sealed class Output
    {
        public readonly List<Mesh> chunks = new List<Mesh>();                     // submeshes in Slot order
        public readonly List<(Region region, Mesh mesh)> colliders = new List<(Region, Mesh)>();
        public float[] runL, runR, faceL, faceR;                                  // smoothed / clamped values actually used
        public float vScale, lapLength, uvPeriod;
        public int clampedSamples, foldFixes;
        public float minForwardRatio = float.MaxValue, minLateralGap = float.MaxValue;
        public string report = "";
    }

    // Column layout (left → right). Offsets are signed metres along `right`.
    const int Cols = 16;
    const int cWallL = 0, cCurbOutL = 1, cCurbTopOutL = 2, cCurbTopInL = 3, cEdgeL = 4, cLineOutL = 5, cLineInL = 6, cDashL = 7,
              cDashR = 8, cLineInR = 9, cLineOutR = 10, cEdgeR = 11, cCurbTopInR = 12, cCurbTopOutR = 13, cCurbOutR = 14, cWallR = 15;

    struct Row { public Vector3 c, right; public float s, hw, curb, faceL, faceR, wear; public int sample; }

    public static Output Build(Input inp)
    {
        var o = new Output();
        int n = inp.centre.Count;
        var c = inp.centre;
        // ---- frames + arc ----
        var tan = new Vector3[n]; var right = new Vector3[n]; var s = new float[n + 1];
        for (int i = 0; i < n; i++)
        {
            tan[i] = (c[(i + 1) % n] - c[(i - 1 + n) % n]).normalized;
            right[i] = Vector3.Cross(Vector3.up, tan[i]).normalized;
            s[i + 1] = s[i] + Vector3.Distance(c[i], c[(i + 1) % n]);
        }
        float L = s[n]; o.lapLength = L; o.uvPeriod = inp.uvPeriod;
        o.vScale = Mathf.Max(1, Mathf.Round(L / inp.uvPeriod)) * inp.uvPeriod / L;

        // ---- run-off smoothing by OPENING (min-filter then raised-cosine smooth): C1, no 15–19° wall kinks, and never wider
        //      than the input anywhere, so walls only ever move toward the road (scenery keep-out stays valid) ----
        o.runL = inp.smoothRunOff > 0 ? Open(inp.runL, s, inp.smoothRunOff) : (float[])inp.runL.Clone();
        o.runR = inp.smoothRunOff > 0 ? Open(inp.runR, s, inp.smoothRunOff) : (float[])inp.runR.Clone();
        o.faceL = new float[n]; o.faceR = new float[n];
        for (int i = 0; i < n; i++) { o.faceL[i] = inp.hw[i] + inp.curb[i] + o.runL[i]; o.faceR[i] = inp.hw[i] + inp.curb[i] + o.runR[i]; }

        // ---- inner clamp: the wall far face (face + thick) must stay inside innerClamp · R on the inside of every bend ----
        var kap = SignedCurvature(c, 2);   // > 0 = left turn
        for (int i = 0; i < n; i++)
        {
            if (Mathf.Abs(kap[i]) < 1e-5f) continue;
            float allowed = inp.innerClamp / Mathf.Abs(kap[i]);
            bool leftInside = kap[i] > 0;
            float th = leftInside ? Th(inp.thL, i) : Th(inp.thR, i);
            ref float face = ref (leftInside ? ref o.faceL[i] : ref o.faceR[i]);
            float minFace = inp.hw[i] + inp.curb[i] + 0.3f;               // never eat the road or curb (AI widths stay valid)
            if (face + th > allowed) { face = Mathf.Max(minFace, allowed - th); o.clampedSamples++; }
        }
        if (o.clampedSamples > 0 && inp.smoothRunOff > 0) ReOpen(inp, o, s, n);   // the clamp becomes a smooth bay, not a notch (≤ clamped)
        // ---- fold repair (safety net): every wall far-face edge must advance with the centreline (forward ratio > 0.2) ----
        for (int pass = 0; pass < 12; pass++)
        {
            int fixedNow = 0;
            fixedNow += Unfold(c, right, o.faceL, inp.thL, -1, inp.hw, inp.curb);
            fixedNow += Unfold(c, right, o.faceR, inp.thR, +1, inp.hw, inp.curb);
            o.foldFixes += fixedNow;
            if (fixedNow == 0) break;
        }
        if (o.foldFixes > 0 && inp.smoothRunOff > 0) ReOpen(inp, o, s, n);   // turn the x0.9 notches into smooth bays (only lowers values)

        // ---- rows: every sample + exact rows at each dash start/end (dashes exactly dashOn long) ----
        var cuts = new List<float>();
        if (inp.dashes)
        for (float d = Mathf.Ceil(inp.dashFirst / inp.dashPeriod) * inp.dashPeriod; d + inp.dashOn < L - inp.dashLastGap; d += inp.dashPeriod)
        { cuts.Add(d); cuts.Add(d + inp.dashOn); }
        var rows = new List<Row>(n + cuts.Count + 1);
        int ci = 0;
        for (int i = 0; i <= n; i++)
        {
            int k = i % n;
            rows.Add(MakeRow(inp, o, c, right, k, (k + 1) % n, 0f, i == n ? L : s[i]));
            if (i == n) break;
            while (ci < cuts.Count && cuts[ci] < s[i + 1] - 0.05f)
            {
                if (cuts[ci] > s[i] + 0.05f) rows.Add(MakeRow(inp, o, c, right, k, (k + 1) % n, (cuts[ci] - s[i]) / (s[i + 1] - s[i]), cuts[ci]));
                ci++;
            }
        }
        rows[rows.Count - 1] = WithS(rows[0], L);   // exact closure: last row = first row, V = L

        // ---- grid ----
        int R = rows.Count;
        var P = new Vector3[R, Cols]; var U = new float[R, Cols];
        for (int j = 0; j < R; j++)
        {
            var off = Offsets(inp, rows[j]);
            for (int k = 0; k < Cols; k++)
            {
                P[j, k] = rows[j].c + rows[j].right * off[k] + Vector3.up * Height(inp, rows[j], k, off[k]);
                U[j, k] = off[k];
                if (k > 0) o.minLateralGap = Mathf.Min(o.minLateralGap, off[k] - off[k - 1]);
            }
        }
        for (int k = 0; k < Cols; k++)
            for (int j = 0; j + 1 < R; j++)
            {
                Vector3 a = rows[j + 1].c - rows[j].c, e = P[j + 1, k] - P[j, k];
                float aa = Vector3.Dot(a, a); if (aa < 1e-8f) continue;
                o.minForwardRatio = Mathf.Min(o.minForwardRatio, Vector3.Dot(e, a) / aa);
            }
        var N = new Vector3[R, Cols]; var T = new Vector4[R, Cols];
        for (int j = 0; j < R; j++)
            for (int k = 0; k < Cols; k++)
            {
                int jp = j + 1 < R ? j + 1 : 1, jm = j > 0 ? j - 1 : R - 2;               // wrap through the duplicated seam row
                Vector3 along = P[jp, k] - P[jm, k];
                Vector3 lat = P[j, Mathf.Min(Cols - 1, k + 1)] - P[j, Mathf.Max(0, k - 1)];
                Vector3 nn = Vector3.Cross(along, lat).normalized;
                if (nn.y < 0) nn = -nn;
                N[j, k] = nn;
                Vector3 t = Vector3.ProjectOnPlane(lat, nn).normalized;                    // +U
                float w = Vector3.Dot(Vector3.Cross(nn, t), along) >= 0 ? 1f : -1f;       // bitangent → +V
                T[j, k] = new Vector4(t.x, t.y, t.z, w);
            }

        // ---- visual chunks ----
        int j0 = 0;
        while (j0 < R - 1)
        {
            int j1 = j0; while (j1 < R - 1 && rows[j1].s - rows[j0].s < inp.chunkLength) j1++;
            if (R - 1 - j1 < 3) j1 = R - 1;   // no sliver chunk at the end
            o.chunks.Add(Chunk(inp, o, rows, P, U, N, T, j0, j1, 0, Cols - 1, $"RoadChunk{o.chunks.Count:00}", true));
            j0 = j1;
        }
        // ---- colliders (same grid → identical boundary vertices) ----
        if (inp.alt == null) o.colliders.Add((Region.Road, Chunk(inp, o, rows, P, U, N, T, 0, R - 1, cEdgeL, cEdgeR, "RoadCollider", false)));
        else
        {
            int st = 0; bool cur = inp.alt(rows[0].sample);
            for (int j = 1; j < R; j++)
            {
                bool aj = inp.alt(rows[j].sample);
                if (aj != cur || j == R - 1) { o.colliders.Add((cur ? Region.RoadAlt : Region.Road, Chunk(inp, o, rows, P, U, N, T, st, j, cEdgeL, cEdgeR, $"RoadCollider{st}", false))); st = j; cur = aj; }
            }
        }
        o.colliders.Add((Region.CurbL, Chunk(inp, o, rows, P, U, N, T, 0, R - 1, cCurbOutL, cEdgeL, "CurbLCollider", false)));
        o.colliders.Add((Region.CurbR, Chunk(inp, o, rows, P, U, N, T, 0, R - 1, cEdgeR, cCurbOutR, "CurbRCollider", false)));
        foreach (int side in new[] { -1, 1 })
            foreach (var (a, b, verge) in RunsOfVerge(inp, rows, side))
            {
                var reg = side < 0 ? (verge ? Region.VergeL : Region.RunOffL) : (verge ? Region.VergeR : Region.RunOffR);
                o.colliders.Add((reg, Chunk(inp, o, rows, P, U, N, T, a, b, side < 0 ? cWallL : cCurbOutR, side < 0 ? cCurbOutL : cWallR, $"{reg}Collider{a}", false)));
            }
        o.report = $"RoadGen: lap {L:F1} m, {n} samples → {R} rows × {Cols} cols, {o.chunks.Count} chunks, {o.colliders.Count} colliders; " +
                   $"vScale {o.vScale:F5}; inner clamp {o.clampedSamples} samples, fold fixes {o.foldFixes}; " +
                   $"min forward ratio {o.minForwardRatio:F3} (must be > 0), min lateral gap {o.minLateralGap:F3} m (must be > 0)";
        return o;
    }

    // Creates the GameObjects: chunks (MeshRenderer, shadows off: flat surface, saves a shadow pass) and colliders.
    // materials[Slot]; save(mesh, name) persists the mesh (BuildScene.SaveMesh); onCollider attaches Surface per region.
    public static GameObject Instantiate(Output o, Transform parent, Material[] materials, Func<Mesh, string, Mesh> save,
                                         Action<GameObject, Region> onCollider, string name = "Road Surface")
    {
        var root = new GameObject(name).transform; root.SetParent(parent, false);
        foreach (var m in o.chunks)
        {
            var go = new GameObject(m.name); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = save != null ? save(m, m.name) : m;
            var mr = go.AddComponent<MeshRenderer>();
            var mats = new Material[m.subMeshCount];
            for (int k = 0; k < mats.Length; k++)
                mats[k] = k < materials.Length && materials[k] ? materials[k] : k == (int)Slot.AsphaltAlt ? materials[0] : k == (int)Slot.PaintL ? materials[1] : materials[materials.Length - 1];
            mr.sharedMaterials = mats; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = true;
        }
        var colRoot = new GameObject("Road Colliders").transform; colRoot.SetParent(root, false);
        foreach (var (region, mesh) in o.colliders)
        {
            var go = new GameObject($"{region} Collider"); go.transform.SetParent(colRoot, false);
            var mc = go.AddComponent<MeshCollider>();
            mc.cookingOptions = MeshColliderCookingOptions.CookForFasterSimulation | MeshColliderCookingOptions.EnableMeshCleaning |
                                MeshColliderCookingOptions.WeldColocatedVertices | MeshColliderCookingOptions.UseFastMidphase;
            mc.sharedMesh = save != null ? save(mesh, mesh.name) : mesh;
            onCollider?.Invoke(go, region);
        }
        return root.gameObject;
    }

    // Acceptance checks on the built meshes (ROADS_PLAN §6). Returns "" when everything passes.
    public static string Validate(Output o)
    {
        var errs = new List<string>();
        if (!(o.minForwardRatio > 0f)) errs.Add($"offset edge runs backwards (min forward ratio {o.minForwardRatio:F3})");
        if (!(o.minLateralGap > 0f)) errs.Add($"cross-section columns out of order (min gap {o.minLateralGap:F3} m)");
        foreach (var m in o.chunks)
        {
            var v = m.vertices;
            for (int sm = 0; sm < m.subMeshCount; sm++)
            {
                var t = m.GetTriangles(sm);
                for (int q = 0; q < t.Length; q += 3)
                {
                    Vector3 nn = Vector3.Cross(v[t[q + 1]] - v[t[q]], v[t[q + 2]] - v[t[q]]);
                    if (nn.magnitude < 1e-5f) { errs.Add($"{m.name}: degenerate triangle {q / 3} (submesh {sm})"); break; }
                    if (nn.normalized.y < 0.5f) { errs.Add($"{m.name}: flipped/steep triangle {q / 3} (submesh {sm}) n.y {nn.normalized.y:F2}"); break; }
                }
            }
        }
        if (o.chunks.Count > 0)
        {
            var first = o.chunks[0].vertices; var lastM = o.chunks[o.chunks.Count - 1]; var last = lastM.vertices;
            for (int k = 0; k < Cols; k++)
                if ((first[k] - last[last.Length - Cols + k]).sqrMagnitude > 1e-6f) { errs.Add("loop does not close (first row ≠ last row)"); break; }
            var uv = lastM.uv; float vEnd = uv[uv.Length - 1].y;
            float per = vEnd / Mathf.Max(1e-3f, o.uvPeriod);
            if (Mathf.Abs(per - Mathf.Round(per)) > 1e-3f) errs.Add($"V at the seam {vEnd:F4} is not a whole number of {o.uvPeriod} m periods");
        }
        return string.Join("\n", errs);
    }

    // ------------------------------------------------------------------------------------------------ helpers ----
    static float Th(float[] th, int i) => th != null ? th[i] : 0.6f;

    static Row MakeRow(Input inp, Output o, IList<Vector3> c, Vector3[] right, int a, int b, float t, float s)
    {
        float Lerp(float[] v) => Mathf.Lerp(v[a], v[b], t);
        var r = new Row
        {
            c = Vector3.Lerp(c[a], c[b], t), right = Vector3.Lerp(right[a], right[b], t).normalized, s = s,
            hw = Lerp(inp.hw), curb = Lerp(inp.curb), faceL = Lerp(o.faceL), faceR = Lerp(o.faceR), sample = t < 0.5f ? a : b,
        };
        if (inp.racingLat != null)
        {
            // wear peaks along the racing line; stored per row, evaluated per column in Chunk()
            r.wear = Mathf.Lerp(inp.racingLat[a], inp.racingLat[b], t);
        }
        return r;
    }

    static Row WithS(Row r, float s) { r.s = s; return r; }

    static float[] Offsets(Input inp, Row r)
    {
        float cb = Mathf.Max(0.2f, r.curb);
        float rin = Mathf.Min(inp.curbRampIn, 0.45f * cb), rout = Mathf.Min(inp.curbRampOut, 0.3f * cb);
        float lin = Mathf.Min(inp.lineIn, r.hw - inp.dashHalf - 0.3f), lout = Mathf.Min(inp.lineOut, lin - 0.05f);
        var o = new float[Cols];
        o[cWallL] = -Mathf.Max(r.faceL, r.hw + cb + 0.05f); o[cCurbOutL] = -(r.hw + cb); o[cCurbTopOutL] = -(r.hw + cb - rout); o[cCurbTopInL] = -(r.hw + rin);
        o[cEdgeL] = -r.hw; o[cLineOutL] = -(r.hw - lout); o[cLineInL] = -(r.hw - lin); o[cDashL] = -inp.dashHalf;
        o[cDashR] = inp.dashHalf; o[cLineInR] = r.hw - lin; o[cLineOutR] = r.hw - lout; o[cEdgeR] = r.hw;
        o[cCurbTopInR] = r.hw + rin; o[cCurbTopOutR] = r.hw + cb - rout; o[cCurbOutR] = r.hw + cb; o[cWallR] = Mathf.Max(r.faceR, r.hw + cb + 0.05f);
        return o;
    }

    static float Height(Input inp, Row r, int k, float off)
    {
        float a = Mathf.Abs(off);
        if (k >= cEdgeL && k <= cEdgeR) return inp.baseY + inp.crown * Mathf.Max(0f, r.hw - Mathf.Max(a, inp.dashHalf));   // crowned road
        if (k == cCurbTopInL || k == cCurbTopOutL || k == cCurbTopInR || k == cCurbTopOutR) return inp.baseY + inp.curbHeight;
        if (k == cCurbOutL || k == cCurbOutR) return inp.baseY;                                                          // flush with the run-off
        return inp.baseY - inp.runOffDrop;                                                                                 // wall foot
    }

    static Slot SlotOf(Input inp, List<Row> rows, int j, int k)
    {
        if (k == cWallL) return inp.verge != null && inp.verge(rows[j].sample, -1) ? Slot.Verge : Slot.RunOff;
        if (k == cCurbOutR) return inp.verge != null && inp.verge(rows[j].sample, 1) ? Slot.Verge : Slot.RunOff;
        if (k < cEdgeL || k >= cEdgeR) return Slot.Curb;
        if (k == cLineOutL && inp.edgeLines) return inp.paintLSeparate ? Slot.PaintL : Slot.Paint;
        if (k == cLineInR && inp.edgeLines) return Slot.Paint;
        if (k == cDashL && inp.dashes)
        {
            float mid = 0.5f * (rows[j].s + rows[j + 1].s);
            float p = mid - Mathf.Floor(mid / inp.dashPeriod) * inp.dashPeriod;
            if (mid >= inp.dashFirst && mid < rows[rows.Count - 1].s - inp.dashLastGap && p < inp.dashOn) return Slot.Paint;
        }
        return inp.alt != null && inp.alt(rows[j].sample) ? Slot.AsphaltAlt : Slot.Asphalt;
    }

    static Mesh Chunk(Input inp, Output o, List<Row> rows, Vector3[,] P, float[,] U, Vector3[,] N, Vector4[,] T,
                      int j0, int j1, int k0, int k1, string name, bool visual)
    {
        int nr = j1 - j0 + 1, nc = k1 - k0 + 1;
        var v = new Vector3[nr * nc]; var nrm = new Vector3[nr * nc]; var tg = new Vector4[nr * nc];
        var uv = new Vector2[nr * nc]; var col = new Color32[nr * nc];
        for (int j = 0; j < nr; j++)
            for (int k = 0; k < nc; k++)
            {
                int q = j * nc + k, J = j0 + j, K = k0 + k;
                v[q] = P[J, K]; nrm[q] = N[J, K]; tg[q] = T[J, K];
                uv[q] = new Vector2(U[J, K], rows[J].s * o.vScale);
                float wear = 0f;
                if (inp.racingLat != null) { float d = U[J, K] - rows[J].wear; wear = Mathf.Exp(-d * d / (2f * inp.wearSigma * inp.wearSigma)); }
                col[q] = new Color32((byte)(wear * 255f), 0, 0, 255);
            }
        var tris = new List<int>[visual ? SlotCount : 1];
        for (int t = 0; t < tris.Length; t++) tris[t] = new List<int>();
        for (int j = 0; j + 1 < nr; j++)
        {
            float segLen = rows[j0 + j + 1].s - rows[j0 + j].s;
            if (segLen < 1e-4f) continue;   // the duplicated seam row never makes zero-length quads, but be safe
            for (int k = 0; k + 1 < nc; k++)
            {
                int a = j * nc + k, b = a + 1, c2 = a + nc, d = c2 + 1;
                var list = tris[visual ? (int)SlotOf(inp, rows, j0 + j, k0 + k) : 0];
                list.Add(a); list.Add(c2); list.Add(b);
                list.Add(b); list.Add(c2); list.Add(d);
            }
        }
        var m = new Mesh { name = name, indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.vertices = v; m.normals = nrm; m.tangents = tg; m.uv = uv; m.colors32 = col;
        m.subMeshCount = tris.Length;
        for (int t = 0; t < tris.Length; t++) m.SetTriangles(tris[t], t, false);
        m.RecalculateBounds();
        return m;
    }

    static List<(int a, int b, bool verge)> RunsOfVerge(Input inp, List<Row> rows, int side)
    {
        var res = new List<(int, int, bool)>();
        bool V(int j) => inp.verge != null && inp.verge(rows[j].sample, side);
        int start = 0; bool cur = V(0);
        for (int j = 1; j < rows.Count; j++)
        {
            bool vj = V(j);
            if (vj != cur || j == rows.Count - 1) { res.Add((start, j, cur)); start = j; cur = vj; }
        }
        return res;
    }

    static void ReOpen(Input inp, Output o, float[] s, int n)
    {
        var rl = new float[n]; var rr = new float[n];
        for (int i = 0; i < n; i++) { rl[i] = o.faceL[i] - inp.hw[i] - inp.curb[i]; rr[i] = o.faceR[i] - inp.hw[i] - inp.curb[i]; }
        rl = Open(rl, s, inp.smoothRunOff); rr = Open(rr, s, inp.smoothRunOff);
        for (int i = 0; i < n; i++) { o.faceL[i] = inp.hw[i] + inp.curb[i] + rl[i]; o.faceR[i] = inp.hw[i] + inp.curb[i] + rr[i]; }
        for (int i = 0; i < n; i++) { o.runL[i] = rl[i]; o.runR[i] = rr[i]; }
    }

    // Morphological opening along the loop: MinFilter(w) then SmoothLoop(w). Result ≤ input everywhere and C1.
    public static float[] Open(float[] v, float[] s, float w) => SmoothLoop(MinFilter(v, s, w), s, w);

    public static float[] MinFilter(float[] v, float[] s, float w)
    {
        int n = v.Length; float L = s[n]; var o = new float[n];
        for (int i = 0; i < n; i++)
        {
            float m = v[i];
            for (int dir = -1; dir <= 1; dir += 2)
                for (int k = 1; k < n; k++)
                {
                    int j = ((i + dir * k) % n + n) % n;
                    float d = Mathf.Abs(s[j] - s[i]); d = Mathf.Min(d, L - d);
                    if (d > w) break;
                    m = Mathf.Min(m, v[j]);
                }
            o[i] = m;
        }
        return o;
    }

    // Raised-cosine smoothing along a closed loop (half window w metres) → C1 profile, same plateau values.
    public static float[] SmoothLoop(float[] v, float[] s, float w)
    {
        int n = v.Length; float L = s[n]; var o = new float[n];
        for (int i = 0; i < n; i++)
        {
            float acc = 0f, ws = 0f;
            for (int dir = -1; dir <= 1; dir += 2)
                for (int k = dir < 0 ? 0 : 1; k < n; k++)
                {
                    int j = ((i + dir * k) % n + n) % n;
                    float d = Mathf.Abs(s[j] - s[i]); d = Mathf.Min(d, L - d);
                    if (d > w) break;
                    float wt = 0.5f + 0.5f * Mathf.Cos(Mathf.PI * d / w);
                    acc += wt * v[j]; ws += wt;
                }
            o[i] = acc / Mathf.Max(1e-6f, ws);
        }
        return o;
    }

    // Menger curvature on (i-k, i, i+k), > 0 = left turn (seen from above, Unity x right / z forward).
    public static float[] SignedCurvature(IList<Vector3> c, int k)
    {
        int n = c.Count; var kap = new float[n];
        for (int i = 0; i < n; i++)
        {
            Vector3 a = c[(i - k + n) % n], b = c[i], d = c[(i + k) % n];
            float ab = Vector3.Distance(a, b), bd = Vector3.Distance(b, d), da = Vector3.Distance(d, a);
            float cr = (b.x - a.x) * (d.z - a.z) - (b.z - a.z) * (d.x - a.x);   // NOTE: Vector3.Cross(b-a, d-a).y is the NEGATIVE of this
            kap[i] = 2f * cr / Mathf.Max(1e-6f, ab * bd * da);
        }
        return kap;
    }

    // Pull the outer offset (run-off/wall face) in wherever the wall's FAR face (face + thick) would run backwards; returns samples changed.
    static int Unfold(IList<Vector3> c, Vector3[] right, float[] face, float[] th, int side, float[] hw, float[] curb)
    {
        int n = c.Count, changed = 0;
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            Vector3 a = c[j] - c[i];
            Vector3 e = (c[j] + right[j] * side * (face[j] + Th(th, j))) - (c[i] + right[i] * side * (face[i] + Th(th, i)));
            float aa = Vector3.Dot(a, a);
            if (aa < 1e-8f || Vector3.Dot(e, a) / aa > 0.2f) continue;
            for (int d = -2; d <= 3; d++)
            {
                int q = ((i + d) % n + n) % n;
                float min = hw[q] + curb[q] + 0.3f;
                float nv = Mathf.Max(min, face[q] * 0.9f);
                if (nv < face[q]) { face[q] = nv; changed++; }
            }
        }
        return changed;
    }
}

// One-off road markings (zebra, start line, grid boxes, repair patches, manholes) as URP Decal Projectors (docs/ROADS_PLAN.md §4.6).
public static class RoadDecals
{
    /// <summary>A decal lying flat on the road: centre on the surface, `size` = (width across, length along) in metres.
    /// Pass centreOnRoad at mid-crown height (y ≈ 0.05); the box is `depth` deep, so the 1 % crown under it is covered.</summary>
    public static DecalProjector Flat(string name, Transform parent, Vector3 centreOnRoad, Vector3 forward, Vector2 size,
                                      Material decalMaterial, float yawDeg = 0f, float fade = 1f, uint renderingLayers = 0, float depth = 0.18f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Vector3 f = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        if (f.sqrMagnitude < 1e-6f) f = Vector3.forward;
        // DecalProjector projects along its local +Z: point +Z down, keep local +Y along the road.
        go.transform.SetPositionAndRotation(centreOnRoad,
            Quaternion.LookRotation(Vector3.down, Quaternion.AngleAxis(yawDeg, Vector3.up) * f));
        var d = go.AddComponent<DecalProjector>();
        d.material = decalMaterial;
        d.size = new Vector3(size.x, size.y, depth);
        d.pivot = Vector3.zero;                       // centred box: ±depth/2 around centreOnRoad (keeps tyres / car bodies out)
        d.fadeFactor = fade;
        d.drawDistance = 250f;                        // markings beyond 250 m are sub-pixel anyway
        d.startAngleFade = 60f; d.endAngleFade = 80f; // never smear onto curb ramps / walls
        if (renderingLayers != 0) d.renderingLayerMask = renderingLayers;
        return d;
    }

    /// <summary>Zebra crossing as ONE decal with a striped texture (no per-stripe boxes, symmetric margins).</summary>
    public static DecalProjector Zebra(Transform parent, Vector3 centre, Vector3 forward, float roadWidth, Material zebraMat)
        => Flat("Zebra", parent, centre, forward, new Vector2(roadWidth - 1.0f, 3f), zebraMat);
}
