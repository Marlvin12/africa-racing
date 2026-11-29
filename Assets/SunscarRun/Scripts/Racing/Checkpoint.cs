using UnityEngine;

// A gate across the road. Index 0 is the start/finish line.
public class Checkpoint : MonoBehaviour
{
    public int index;
    public Renderer[] banners;
    public Transform respawnPoint;

    RaceManager manager;
    MaterialPropertyBlock mpb;
    bool isNext;
    float punch;

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    void Awake()
    {
        mpb = new MaterialPropertyBlock();
    }

    public void Bind(RaceManager owner) { manager = owner; }

    void OnTriggerEnter(Collider other)
    {
        var car = other.GetComponentInParent<CarController>();
        if (car && manager) manager.OnCheckpoint(this, car); // routed by car: each car has its own LapTracker
    }

    public void SetNext(bool next)
    {
        isNext = next;
        if (next) punch = 1f;
    }

    void Update()
    {
        punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 2f);
        float pulse = isNext ? 0.6f + 0.4f * Mathf.Sin(Time.time * 5f) : 0f;
        Color baseC = isNext ? Palette.Accent : Color.Lerp(Palette.Accent, Palette.Shadow, 0.55f);
        Color emis = Palette.Accent * (isNext ? 1.6f * pulse : 0f);
        foreach (var r in banners)
        {
            if (!r) continue;
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColor, baseC);
            mpb.SetColor(EmissionColor, emis);
            r.SetPropertyBlock(mpb);
        }
        transform.localScale = Vector3.one * (1f + 0.06f * punch);
    }
}
