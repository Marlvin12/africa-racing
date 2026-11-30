// WildlifeDive — hippos surface, sink out of sight and come back up (WL1, docs/WILDLIFE_PLAN.md §5).
using UnityEngine;

/// <summary>Hippos: surface for a while, sink out of sight, come back up. Drives WildlifeAgent.sink.</summary>
public class WildlifeDive : MonoBehaviour
{
    public float surfaced = 1f, dived = 1.75f;
    public Vector2 upSeconds = new Vector2(14f, 30f), downSeconds = new Vector2(6f, 14f);
    WildlifeAgent agent; float next; bool up = true; uint rng = 0x3C6EF372u;
    float Rand(float a, float b) { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return a + (b - a) * ((rng & 0xFFFFFF) / 16777216f); }
    void Start() { agent = GetComponent<WildlifeAgent>(); rng ^= (uint)GetInstanceID(); next = Time.time + Rand(0f, upSeconds.y); }
    void Update()
    {
        if (!agent || Time.time < next) return;
        up = !up;
        agent.sink = up ? surfaced : dived;
        next = Time.time + (up ? Rand(upSeconds.x, upSeconds.y) : Rand(downSeconds.x, downSeconds.y));
    }
}
