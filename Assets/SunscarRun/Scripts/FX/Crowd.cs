using UnityEngine;

// Spectator block (20 people merged into one mesh): idle sine bob, and an excited ×3 bob for 1.5 s when a car
// passes within 40 m (GAME_DESIGN_PLAN §2.7). Not static: the transform moves.
public class Crowd : MonoBehaviour
{
    public float freq = 1f, amp = 0.05f, phase;
    static Transform[] cars;
    static int carsFrame = -1;
    Vector3 basePos;
    float excitedUntil, nextCheck;

    void Start() { basePos = transform.localPosition; }

    void Update()
    {
        float t = Time.time;
        if (t >= nextCheck)
        {
            nextCheck = t + 0.2f;
            if (cars == null || carsFrame < 0 || (cars.Length > 0 && cars[0] == null))
            {
                var cc = FindObjectsByType<CarController>(FindObjectsSortMode.None);
                cars = new Transform[cc.Length];
                for (int i = 0; i < cc.Length; i++) cars[i] = cc[i].transform;
                carsFrame = Time.frameCount;
            }
            Vector3 p = transform.position;
            foreach (var c in cars)
                if (c && (c.position - p).sqrMagnitude < 1600f) { excitedUntil = t + 1.5f; break; }
        }
        float a = t < excitedUntil ? amp * 3f : amp;
        float f = t < excitedUntil ? freq * 1.6f : freq;
        transform.localPosition = basePos + Vector3.up * (Mathf.Abs(Mathf.Sin((t * f + phase) * Mathf.PI)) * a);
    }
}
