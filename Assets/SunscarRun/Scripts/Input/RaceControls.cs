// D6: wires controls and assists onto the player car when a race scene starts. Called once from RaceManager.Start
// (replacing GameSettings.ApplyAssists). No scene rebuild is needed: every component is added at runtime.
//   DriverInput    on the player car (CarController adds it lazily too)
//   RumbleFeedback on the player car
//   BrakingLine    one GameObject in the scene (hidden while AssistSettings.Line is Off)
//   LookBackView   on the Main Camera
// Re-applies assists to the car whenever AssistSettings changes (a future in-race Settings page).
using UnityEngine;

public static class RaceControls
{
    static CarController current;
    static bool hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { current = null; hooked = false; }

    public static void Attach(RaceManager manager, CarController car)
    {
        if (!car) return;
        SunscarInput.Ensure();
        ControlSettings.Ensure();
        AssistSettings.Refresh();   // picks up GameSettings.Abs / AutoGearbox written by the menu rows
        current = car;

        if (!car.GetComponent<DriverInput>()) car.gameObject.AddComponent<DriverInput>();
        var rum = car.GetComponent<RumbleFeedback>();
        if (!rum) rum = car.gameObject.AddComponent<RumbleFeedback>();
        rum.car = car; rum.manager = manager;

        var line = Object.FindFirstObjectByType<BrakingLine>();
        if (!line) line = new GameObject("Braking Line").AddComponent<BrakingLine>();
        line.car = car; line.manager = manager;
        if (!line.line)
        {
            var ai = Object.FindFirstObjectByType<AIDriver>();
            line.line = ai && ai.line ? ai.line : Object.FindFirstObjectByType<RacingLine>();
        }

        var cam = Camera.main;
        if (cam)
        {
            var lb = cam.GetComponent<LookBackView>();
            if (!lb) lb = cam.gameObject.AddComponent<LookBackView>();
            lb.car = car;
        }

        AssistSettings.ApplyToCar(car);
        if (!hooked) { AssistSettings.Changed += OnAssistsChanged; hooked = true; }
    }

    static void OnAssistsChanged() { if (current) AssistSettings.ApplyToCar(current); }
}
