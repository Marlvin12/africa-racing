using UnityEngine;

public enum RaceMode { CircuitRace, TimeTrial }

// Per-track race data. BuildScene creates ScriptableObjects/Tracks/<Track>.asset only if it is missing,
// so hand tuning on the asset survives rebuilds.
[CreateAssetMenu(menuName = "Sunscar Run/Track Config", fileName = "Track")]
public class TrackConfig : ScriptableObject
{
    public string trackId = "savanna";
    public string displayName = "Savanna Circuit";
    public string sceneName = "SavannaCircuit";
    [Min(1)] public int laps = 3;
    [Min(1)] public int gridSize = 6;
    [Tooltip("Time Trial target for the whole race (s). Never ends a Circuit Race.")]
    public float parSeconds = 150f;
    public float lengthMetres;
    [Tooltip("Per-track AI pace: x the corner-speed grip the AI dares (all difficulties). Skill only, never the car.")]
    [Range(0.5f, 2f)] public float aiPace = 1f;
}
