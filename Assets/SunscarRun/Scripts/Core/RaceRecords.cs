using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

// One record per track + mode + car (TECH_PLAN T10, GAME_DESIGN_PLAN §4.3). mode is "TT" (Time Trial) or "Race".
[Serializable]
public class TrackRecord
{
    public string trackId, mode, carId;
    public float bestLap, bestRace;
    public float[] bestSplits = new float[0];   // cumulative lap time at each sector end on the best lap
    public float[] bestSectors = new float[0];  // best-ever time of each sector (any lap)
    public int medal;                           // 0 none, 1 bronze, 2 silver, 3 gold (Time Trial; paid once)
}

[Serializable]
public class SaveData
{
    public int version = 2;
    public List<TrackRecord> records = new List<TrackRecord>();
    public float bestLap, bestRace;             // legacy (v1 cloud BestTimes payload); migrated into savanna TT
    public int credits;
    public List<string> ownedPaints = new List<string>();
}

// Local save (PlayerPrefs JSON) + Cloud Save (PlayerSave "progress" slot), merged by best (min time, max credits).
// Signed out: the cloud calls return early / log warnings only (PlayerSave), never throw.
public static class RaceRecords
{
    public const string PrefKey = "sunscar.records.v2";
    public const string LegacyLap = "africa_racing.bestLap", LegacyRace = "africa_racing.bestRace";
    public const string DefaultCar = "gt3r";
    public const string TT = "TT", Race = "Race";
    public const int Sectors = 3;

    static SaveData data;
    public static SaveData Data { get { Ensure(); return data; } }
    public static int Credits => Data.credits;

    public static string ModeId(RaceMode m) => m == RaceMode.TimeTrial ? TT : Race;

    /// <summary>Medal lap times (s) Gold, Silver, Bronze (GAME_DESIGN_PLAN §4.2). Savanna = Medium AI median 42.7 s × 0.97/1.02/1.10; vicfalls the same rule on 95.95 s, capetown on its T17 median.</summary>
    const float VicFallsMedian = 95.95f;   // T16: Medium AI median flying lap (Race3Laps, Zambezi Circuit)
    const float CapeTownMedian = 109.64f;     // T17: Medium AI median flying lap (Race3Laps, Atlantic Circuit)
    public static float[] Medals(string trackId) => trackId switch
    {
        "mbare" => new[] { 80.0f, 84.0f, 90.0f },
        "savanna" => new[] { 41.42f, 43.55f, 46.97f },
        "vicfalls" => new[] { VicFallsMedian * 0.97f, VicFallsMedian * 1.02f, VicFallsMedian * 1.10f },
        "capetown" => new[] { CapeTownMedian * 0.97f, CapeTownMedian * 1.02f, CapeTownMedian * 1.10f },
        _ => new float[0],
    };

    public static int MedalFor(string trackId, float lap)
    {
        var m = Medals(trackId);
        if (lap <= 0f || m.Length < 3) return 0;
        return lap <= m[0] ? 3 : lap <= m[1] ? 2 : lap <= m[2] ? 1 : 0;
    }

    public static string MedalName(int medal) => medal == 3 ? "GOLD" : medal == 2 ? "SILVER" : medal == 1 ? "BRONZE" : "";

    static void Ensure()
    {
        if (data != null) return;
        data = Parse(PlayerPrefs.GetString(PrefKey, "")) ?? new SaveData();
        bool changed = MigrateLegacy(data);
        // Pre-T10 global prefs (set on any track, any mode): fold into savanna TT once, then drop them.
        if (PlayerPrefs.HasKey(LegacyLap) || PlayerPrefs.HasKey(LegacyRace))
        {
            var r = GetOrAdd("savanna", TT, DefaultCar);
            changed |= Better(ref r.bestLap, PlayerPrefs.GetFloat(LegacyLap, 0f));
            changed |= Better(ref r.bestRace, PlayerPrefs.GetFloat(LegacyRace, 0f));
            PlayerPrefs.DeleteKey(LegacyLap); PlayerPrefs.DeleteKey(LegacyRace);
            changed = true;
        }
        if (changed) SaveLocal();
    }

    static SaveData Parse(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try { return JsonUtility.FromJson<SaveData>(json); }
        catch (Exception e) { Debug.LogWarning($"RaceRecords: bad local save ignored ({e.Message})"); return null; }
    }

    // v1 payload (cloud BestTimes {bestLap, bestRace}) or v2 with stray legacy fields → savanna TT.
    static bool MigrateLegacy(SaveData d)
    {
        if (d.records == null) d.records = new List<TrackRecord>();
        if (d.ownedPaints == null) d.ownedPaints = new List<string>();
        if (d.bestLap <= 0f && d.bestRace <= 0f && d.version >= 2) return false;
        var target = Find(d, "savanna", TT, DefaultCar);
        if (target == null) { target = New("savanna", TT, DefaultCar); d.records.Add(target); }
        Better(ref target.bestLap, d.bestLap);
        Better(ref target.bestRace, d.bestRace);
        d.bestLap = 0f; d.bestRace = 0f; d.version = 2;
        return true;
    }

    static bool Better(ref float field, float candidate)
    {
        if (candidate <= 0f || (field > 0f && field <= candidate)) return false;
        field = candidate; return true;
    }

    static TrackRecord New(string track, string mode, string car) =>
        new TrackRecord { trackId = track, mode = mode, carId = car, bestSplits = new float[Sectors], bestSectors = new float[Sectors] };

    static TrackRecord Find(SaveData d, string track, string mode, string car)
    {
        foreach (var r in d.records)
            if (r != null && r.trackId == track && r.mode == mode && r.carId == car) return r;
        return null;
    }

    /// <summary>The record, or an empty one (not stored) when there is none yet.</summary>
    public static TrackRecord Get(string track, string mode, string car = DefaultCar) =>
        Find(Data, track, mode, car) ?? New(track, mode, car);

    public static TrackRecord GetOrAdd(string track, string mode, string car = DefaultCar)
    {
        var r = Find(Data, track, mode, car);
        if (r == null) { r = New(track, mode, car); data.records.Add(r); }
        if (r.bestSplits == null || r.bestSplits.Length != Sectors) r.bestSplits = new float[Sectors];
        if (r.bestSectors == null || r.bestSectors.Length != Sectors) r.bestSectors = new float[Sectors];
        return r;
    }

    public static void AddCredits(int amount) { if (amount != 0) Data.credits = Mathf.Max(0, Data.credits + amount); }

    /// <summary>Writes PlayerPrefs now and pushes to Cloud Save in the background (signed out: no-op).</summary>
    public static void Save()
    {
        SaveLocal();
        if (CloudEnabled) _ = SaveCloud();
    }

    /// <summary>Verify harness switch (FIX-RF1-1): false = no Cloud Save push or pull, so Play-mode tests never touch
    /// the signed-in owner's cloud slot. Static: resets to true on every domain reload.</summary>
    public static bool CloudEnabled = true;

    static void SaveLocal()
    {
        PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    static async Task SaveCloud()
    {
        try { await PlayerSave.SaveAsync(data); }
        catch (Exception e) { Debug.LogWarning($"RaceRecords: cloud save skipped ({e.Message})"); }
    }

    /// <summary>Pulls the cloud slot and merges it (min times, max credits/medal). Returns true if local changed.</summary>
    public static async Task<bool> SyncFromCloud()
    {
        if (!CloudEnabled) return false;
        SaveData cloud;
        try { cloud = await PlayerSave.LoadAsync<SaveData>(null); }
        catch (Exception e) { Debug.LogWarning($"RaceRecords: cloud load skipped ({e.Message})"); return false; }
        if (cloud == null) return false;
        MigrateLegacy(cloud);
        bool changed = false;
        foreach (var c in cloud.records)
        {
            if (c == null || string.IsNullOrEmpty(c.trackId)) continue;
            var l = GetOrAdd(c.trackId, c.mode, string.IsNullOrEmpty(c.carId) ? DefaultCar : c.carId);
            if (c.bestLap > 0f && (l.bestLap <= 0f || c.bestLap < l.bestLap))
            {
                l.bestLap = c.bestLap; changed = true;
                if (c.bestSplits != null && c.bestSplits.Length == Sectors) l.bestSplits = (float[])c.bestSplits.Clone();
            }
            changed |= Better(ref l.bestRace, c.bestRace);
            if (c.bestSectors != null)
                for (int i = 0; i < Mathf.Min(Sectors, c.bestSectors.Length); i++) changed |= Better(ref l.bestSectors[i], c.bestSectors[i]);
            if (c.medal > l.medal) { l.medal = c.medal; changed = true; }
        }
        if (cloud.credits > data.credits) { data.credits = cloud.credits; changed = true; }
        if (cloud.ownedPaints != null)
            foreach (var p in cloud.ownedPaints) if (!data.ownedPaints.Contains(p)) { data.ownedPaints.Add(p); changed = true; }
        if (changed) SaveLocal();
        return changed;
    }

    /// <summary>Drops the in-memory copy so the next read comes from PlayerPrefs (a fresh launch).</summary>
    public static void ReloadLocal() => data = null;
}
