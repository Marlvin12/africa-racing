using UnityEngine;
using UnityEngine.UI;

// B16 (A119 / U8): every confetti flake as one quad of ONE uGUI graphic (one mesh, one draw call), instead of 140 moving
// Image components (each one a canvas rebuild + GC per frame). PodiumConfetti simulates; this only writes vertices.
// VertexHelper is reused by uGUI, so a rebuild allocates nothing once warm.
[RequireComponent(typeof(CanvasRenderer))]
public class ConfettiMesh : MaskableGraphic
{
    public Vector2[] pos;      // canvas units from the bottom-left corner
    public Vector2[] half;     // half extents
    public float[] angle;      // spin (deg)
    public float[] flutter;    // 0..1 width squash (paper turning)
    public Color32[] cols;     // alpha 0 = hidden
    public int count;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (pos == null) return;
        var r = rectTransform.rect;
        Vector2 origin = new Vector2(r.xMin, r.yMin);
        UIVertex v = UIVertex.simpleVert;
        int q = 0;
        for (int i = 0; i < count; i++)
        {
            var c = cols[i];
            if (c.a == 0) continue;
            float a = angle[i] * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            Vector2 hx = new Vector2(cs, sn) * (half[i].x * flutter[i]), hy = new Vector2(-sn, cs) * half[i].y;
            Vector2 p = origin + pos[i];
            v.color = c;
            v.position = p - hx - hy; vh.AddVert(v);
            v.position = p - hx + hy; vh.AddVert(v);
            v.position = p + hx + hy; vh.AddVert(v);
            v.position = p + hx - hy; vh.AddVert(v);
            int b = q * 4;
            vh.AddTriangle(b, b + 1, b + 2); vh.AddTriangle(b + 2, b + 3, b);
            q++;
        }
    }
}
