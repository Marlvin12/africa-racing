using UnityEngine;

// Art bible — "Sun-baked low-poly safari rally: flat-shaded chunky cars on red-dirt
// tracks through golden savanna; acacias, rock kopjes, nothing is gray."
// Mood: late-afternoon sun low and warm across the track, violet shadow bounce,
// warm dust haze in the distance.
// Every color in the project reads from here.
public static class Palette
{
    public static readonly Color Road         = Hex("#B5562E"); // laterite red dirt
    public static readonly Color Savanna      = Hex("#D9A75B"); // dry grass gold
    public static readonly Color CarPrimary   = Hex("#2A9D8F"); // kente teal
    public static readonly Color CarSecondary = Hex("#F4E3C1"); // sand
    public static readonly Color Props        = Hex("#5B7A3A"); // acacia green
    public static readonly Color Shadow       = Hex("#4A3B5C"); // dusk violet
    public static readonly Color Accent       = Hex("#F2C14E"); // sun yellow

    // Derived roles (same family)
    public static readonly Color SkyHaze      = Hex("#F0C89A"); // warm horizon / fog
    public static readonly Color SkyTop       = Hex("#8FA3C8"); // cool zenith / ambient sky
    public static readonly Color Bark         = Hex("#6B4A32"); // trunks, termite mounds
    public static readonly Color Rock         = Hex("#A0705A"); // kopje granite, warm
    public static readonly Color Mountain     = Hex("#8C6F86"); // distant ranges in haze
    public static readonly Color SunLight     = Hex("#FFE2B8"); // key light tint
    public static readonly Color Rival        = Hex("#C8553D"); // second car (multiplayer)

    // AI rival liveries (same sun-baked family; none gray)
    public static readonly Color AiTerracotta = Hex("#C8553D"); // = Rival
    public static readonly Color AiIndigo     = Hex("#33507A"); // indigo-dyed adire cloth
    public static readonly Color AiOchre      = Hex("#E08E2B"); // ochre clay
    public static readonly Color AiPlum       = Hex("#7A3B69"); // dusk plum
    public static readonly Color AiMalachite  = Hex("#1F7A52"); // malachite green (unused: reads as the player's teal at distance)
    public static readonly Color AiZimYellow  = Hex("#FFD200"); // = ZimYellow; replaces malachite on the grid (R1)
    // Roster liveries (GAME_DESIGN_PLAN §3.2): Tendai ZimYellow, Chipo Jacaranda, Farai Falls Blue, Kwame Kente Orange, Amara Flame Red
    public static readonly Color Jacaranda    = Hex("#7E57C2");
    public static readonly Color FallsBlue    = Hex("#1E6FD9");
    public static readonly Color KenteOrange  = Hex("#E8772E");
    public static readonly Color FlameRed     = Hex("#D43A2F");
    public static readonly Color[] AiPaints   = { AiZimYellow, Jacaranda, FallsBlue, KenteOrange, FlameRed };

    // Zimbabwe flag colours (GAME_DESIGN_PLAN §6.6): RPM bar zones, call-outs, confetti
    public static readonly Color ZimGreen     = Hex("#319B42");
    public static readonly Color ZimYellow    = Hex("#FFD200");
    public static readonly Color ZimRed       = Hex("#D40000");
    public static readonly Color ZimBlack     = Hex("#1C1A1A");
    public static readonly Color Amber        = Hex("#F29F05"); // ABS / TCS pips
    public static readonly Color White        = Hex("#FFFFFF"); // neutral tint (sprites/materials keep their own colour)

    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var c);
        return c;
    }

    public static Color WithAlpha(Color c, float a) { c.a = a; return c; }
}
