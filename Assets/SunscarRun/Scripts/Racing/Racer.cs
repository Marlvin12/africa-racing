using UnityEngine;

// Who a car is in the race. Standings (Position, Progress) are written by PositionTracker,
// laps live in the LapTracker on the same car.
[RequireComponent(typeof(CarController), typeof(LapTracker))]
public class Racer : MonoBehaviour
{
    public string driverName = "Driver";
    public int number;
    public string code = "";
    public string team = "";
    public bool isPlayer;

    /// <summary>The standings board's 3-letter code ("YOU" for the player); callouts and name tags use the same (B18a, A130).</summary>
    public string BoardCode => isPlayer ? "YOU" : !string.IsNullOrEmpty(code) ? code.ToUpperInvariant()
                             : driverName.Length > 3 ? driverName.Substring(0, 3).ToUpperInvariant() : driverName.ToUpperInvariant();

    public CarController Car { get; private set; }
    public LapTracker Laps { get; private set; }
    public int Position { get; internal set; }
    public float Progress { get; internal set; }       // metres since the start line; negative on the grid
    public int FinishPosition { get; internal set; }   // 0 until finished
    public bool Finished => Laps && Laps.Finished;
    public float ProjectedTime { get; internal set; }   // > 0 once RaceManager projects a still-running car's finish

    void Awake()
    {
        Car = GetComponent<CarController>();
        Laps = GetComponent<LapTracker>();
    }
}
