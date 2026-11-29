using UnityEngine;

// Who a car is in the race. Standings (Position, Progress) are written by PositionTracker,
// laps live in the LapTracker on the same car.
[RequireComponent(typeof(CarController), typeof(LapTracker))]
public class Racer : MonoBehaviour
{
    public string driverName = "Driver";
    public bool isPlayer;

    public CarController Car { get; private set; }
    public LapTracker Laps { get; private set; }
    public int Position { get; internal set; }
    public float Progress { get; internal set; }       // metres since the start line; negative on the grid
    public int FinishPosition { get; internal set; }   // 0 until finished
    public bool Finished => Laps && Laps.Finished;

    void Awake()
    {
        Car = GetComponent<CarController>();
        Laps = GetComponent<LapTracker>();
    }
}
