using System;
using System.IO;
using UnityEngine;

// D5 ghost lap: one sample of the player car at a fixed rate (lap time = index / hz).
public struct GhostSample
{
    public Vector3 position;
    public Quaternion rotation;
    public float steer;       // -1..1 (front-wheel yaw on the clone)
    public float speedKmh;
}

// Compact binary ghost file: Application.persistentDataPath/ghost_{track}_{car}.bin (RESEARCH #2 asks < 60 KB a lap).
// Little-endian (BinaryWriter):
//   "SSGH" | u16 version (1) | u8 hz | u8 flags (bit0 = recorded with assists default) | f32 lapTime | i32 count |
//   string trackId | string carId | i64 savedUtcTicks |
//   count × { i32 x, y, z (cm) | u8 quatDropIndex | 3 × i16 smallest-three (×32767/√2⁻¹) | i8 steer×127 | u16 speed×10 }
// = 22 bytes a sample: an 80 s Mbare lap at 20 Hz is 1,600 samples ≈ 35 KB; Cape Town's ~110 s ≈ 48 KB.
public static class GhostFile
{
    public const ushort Version = 1;
    const uint Magic = 0x48475353;   // "SSGH"
    public const int SampleBytes = 22;
    const float QScale = 32767f / 0.70710678f;

    public static string PathFor(string trackId, string carId) =>
        Path.Combine(Application.persistentDataPath, $"ghost_{Safe(trackId)}_{Safe(carId)}.bin");

    static string Safe(string s)
    {
        if (string.IsNullOrEmpty(s)) return "none";
        var c = s.ToCharArray();
        for (int i = 0; i < c.Length; i++) if (!char.IsLetterOrDigit(c[i]) && c[i] != '-' && c[i] != '_') c[i] = '_';
        return new string(c);
    }

    /// <summary>Writes samples[0..count) to path. Returns the file size in bytes, or -1 on an IO error (logged).</summary>
    public static long Write(string path, string trackId, string carId, int hz, float lapTime, GhostSample[] samples, int count)
    {
        try
        {
            string tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 64 * 1024))
            using (var w = new BinaryWriter(fs))
            {
                w.Write(Magic); w.Write(Version); w.Write((byte)hz); w.Write((byte)0);
                w.Write(lapTime); w.Write(count);
                w.Write(trackId ?? ""); w.Write(carId ?? ""); w.Write(DateTime.UtcNow.Ticks);
                for (int i = 0; i < count; i++)
                {
                    var s = samples[i];
                    w.Write(Mathf.RoundToInt(s.position.x * 100f));
                    w.Write(Mathf.RoundToInt(s.position.y * 100f));
                    w.Write(Mathf.RoundToInt(s.position.z * 100f));
                    PackQuat(s.rotation, out byte drop, out short a, out short b, out short c);
                    w.Write(drop); w.Write(a); w.Write(b); w.Write(c);
                    w.Write((sbyte)Mathf.Clamp(Mathf.RoundToInt(s.steer * 127f), -127, 127));
                    w.Write((ushort)Mathf.Clamp(Mathf.RoundToInt(s.speedKmh * 10f), 0, 65535));
                }
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            return new FileInfo(path).Length;
        }
        catch (Exception e) { Debug.LogWarning($"Ghost: save failed ({e.Message})"); return -1; }
    }

    /// <summary>Reads a ghost into samples (capacity = samples.Length). False when missing, corrupt, or for another track/car.</summary>
    public static bool Read(string path, string trackId, string carId, GhostSample[] samples, out int count, out int hz, out float lapTime)
    {
        count = 0; hz = 20; lapTime = 0f;
        try
        {
            if (!File.Exists(path)) return false;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024))
            using (var r = new BinaryReader(fs))
            {
                if (r.ReadUInt32() != Magic || r.ReadUInt16() != Version) return false;
                hz = r.ReadByte(); r.ReadByte();
                lapTime = r.ReadSingle();
                int n = r.ReadInt32();
                string t = r.ReadString(), c = r.ReadString(); r.ReadInt64();
                if (hz <= 0 || n <= 1 || n > samples.Length || lapTime <= 0f) return false;
                if (t != (trackId ?? "") || c != (carId ?? "")) return false;
                if (fs.Length - fs.Position < (long)n * SampleBytes) return false;
                for (int i = 0; i < n; i++)
                {
                    var p = new Vector3(r.ReadInt32() * 0.01f, r.ReadInt32() * 0.01f, r.ReadInt32() * 0.01f);
                    byte drop = r.ReadByte(); short a = r.ReadInt16(), b = r.ReadInt16(), cc = r.ReadInt16();
                    samples[i] = new GhostSample { position = p, rotation = UnpackQuat(drop, a, b, cc), steer = r.ReadSByte() / 127f, speedKmh = r.ReadUInt16() * 0.1f };
                }
                count = n;
                return true;
            }
        }
        catch (Exception e) { Debug.LogWarning($"Ghost: load failed ({e.Message})"); count = 0; return false; }
    }

    // smallest-three: drop the largest component (sign-normalised positive), store the other three in [-1/√2, 1/√2].
    static void PackQuat(Quaternion q, out byte drop, out short a, out short b, out short c)
    {
        q = Normalize(q);
        float ax = Mathf.Abs(q.x), ay = Mathf.Abs(q.y), az = Mathf.Abs(q.z), aw = Mathf.Abs(q.w);
        drop = 3; float m = aw;
        if (ax > m) { m = ax; drop = 0; }
        if (ay > m) { m = ay; drop = 1; }
        if (az > m) { m = az; drop = 2; }
        float s = q[drop] < 0f ? -1f : 1f;
        float x = q.x * s, y = q.y * s, z = q.z * s, w = q.w * s;
        float c0, c1, c2;
        switch (drop)
        {
            case 0: c0 = y; c1 = z; c2 = w; break;
            case 1: c0 = x; c1 = z; c2 = w; break;
            case 2: c0 = x; c1 = y; c2 = w; break;
            default: c0 = x; c1 = y; c2 = z; break;
        }
        a = Q(c0); b = Q(c1); c = Q(c2);
    }

    static short Q(float v) => (short)Mathf.Clamp(Mathf.RoundToInt(v * QScale), -32767, 32767);

    static Quaternion UnpackQuat(byte drop, short a, short b, short c)
    {
        float c0 = a / QScale, c1 = b / QScale, c2 = c / QScale;
        float d = Mathf.Sqrt(Mathf.Max(0f, 1f - c0 * c0 - c1 * c1 - c2 * c2));
        switch (drop)
        {
            case 0: return new Quaternion(d, c0, c1, c2);
            case 1: return new Quaternion(c0, d, c1, c2);
            case 2: return new Quaternion(c0, c1, d, c2);
            default: return new Quaternion(c0, c1, c2, d);
        }
    }

    static Quaternion Normalize(Quaternion q)
    {
        float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
        return m > 1e-6f ? new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m) : Quaternion.identity;
    }

    /// <summary>Pose at lap time t (s), interpolated; false past the end.</summary>
    public static bool Sample(GhostSample[] s, int count, int hz, float t, out Vector3 pos, out Quaternion rot, out float steer)
    {
        pos = default; rot = Quaternion.identity; steer = 0f;
        if (count < 2 || t < 0f) return false;
        float f = t * hz;
        int i = (int)f;
        if (i >= count - 1) return false;
        float u = f - i;
        var a = s[i]; var b = s[i + 1];
        pos = Vector3.LerpUnclamped(a.position, b.position, u);
        rot = Quaternion.SlerpUnclamped(a.rotation, b.rotation, u);
        steer = Mathf.LerpUnclamped(a.steer, b.steer, u);
        return true;
    }
}
