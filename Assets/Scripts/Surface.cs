using UnityEngine;

// Tags a collider as a driving surface. The dirt road is fast; the savanna slows you down.
public class Surface : MonoBehaviour
{
    [Range(0f, 1.5f)] public float grip = 1f;
    [Range(0f, 1f)] public float topSpeedFactor = 1f;
    public float extraDrag = 0f;
    public bool kicksDust = true;
}
