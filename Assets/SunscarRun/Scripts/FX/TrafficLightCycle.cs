using UnityEngine;

// RW1b (A102): a Mbare "robot" (traffic signal) runs a real cycle — red, green, amber — instead of all three lamps lit.
// lamps[0] = red, [1] = amber, [2] = green; each is a small emissive lens disc that is switched on/off (no material edits).
public class TrafficLightCycle : MonoBehaviour
{
    public Renderer[] lamps = new Renderer[3];
    public float offset;          // seconds: neighbouring robots are out of phase
    public float red = 9f, green = 8f, amber = 2.5f;
    int lit = -1;

    void Update()
    {
        float cycle = red + green + amber, t = Mathf.Repeat(Time.time + offset, cycle);
        int want = t < red ? 0 : t < red + green ? 2 : 1;
        if (want == lit) return;
        lit = want;
        for (int i = 0; i < lamps.Length; i++) if (lamps[i]) lamps[i].enabled = i == want;
    }
}
