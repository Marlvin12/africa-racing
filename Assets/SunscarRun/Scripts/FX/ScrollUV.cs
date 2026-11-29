using UnityEngine;

/// Scrolls a renderer's _BaseMap UV (tiling + offset) every frame through a MaterialPropertyBlock,
/// so shared materials are never modified. Used for the Victoria Falls water curtains. No per-frame allocations.
[RequireComponent(typeof(Renderer))]
public class ScrollUV : MonoBehaviour
{
    public Vector2 tiling = Vector2.one;
    public Vector2 speed = new Vector2(0f, 0.25f);   // UV units per second
    static readonly int StId = Shader.PropertyToID("_BaseMap_ST");
    Renderer rend;
    MaterialPropertyBlock mpb;
    Vector2 offset;

    void Awake()
    {
        rend = GetComponent<Renderer>();
        mpb = new MaterialPropertyBlock();
    }

    void Update()
    {
        offset += speed * Time.deltaTime;
        offset.x -= Mathf.Floor(offset.x); offset.y -= Mathf.Floor(offset.y);
        rend.GetPropertyBlock(mpb);
        mpb.SetVector(StId, new Vector4(tiling.x, tiling.y, offset.x, offset.y));
        rend.SetPropertyBlock(mpb);
    }
}
