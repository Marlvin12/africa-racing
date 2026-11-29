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

    // Premium garage paints (GAME_DESIGN_PLAN §7.3); the free ones reuse CarPrimary, ZimGreen, CarSecondary, Road,
    // and Jacaranda Chrome is Mbare.JacarandaLight.
    public static readonly Color PaintMidnight     = Hex("#253057");
    public static readonly Color PaintZambeziMist  = Hex("#8FD3E8");
    public static readonly Color PaintGoldCoast    = Hex("#E8A33D");

    // Zimbabwe flag colours (GAME_DESIGN_PLAN §6.6): RPM bar zones, call-outs, confetti
    public static readonly Color ZimGreen     = Hex("#319B42");
    public static readonly Color ZimYellow    = Hex("#FFD200");
    public static readonly Color ZimRed       = Hex("#D40000");
    public static readonly Color ZimBlack     = Hex("#1C1A1A");
    public static readonly Color Amber        = Hex("#F29F05"); // ABS / TCS pips
    public static readonly Color White        = Hex("#FFFFFF"); // neutral tint (sprites/materials keep their own colour)

    // Juice (GAME_DESIGN_PLAN §6.1-§6.3): skid rubber, sparks (HDR x3 in the material), nitro flame
    public static readonly Color SkidRubber   = Hex("#231E1F"); // skid marks on asphalt (alpha 0.55)
    public static readonly Color SkidLaterite = Hex("#5E2C18"); // Road x ~0.52: skid marks on red dirt
    public static readonly Color SparkHot     = Hex("#FFD36B");
    public static readonly Color SparkCool    = Hex("#FF7A2B");

    // Mbare Street Circuit, Harare (GAME_DESIGN_PLAN §2.5): "Sun-baked low-poly Harare street race: flat-shaded
    // chunky blocks of concrete, tin and tarp, jacaranda purple and flag colours against warm charcoal asphalt."
    public static class Mbare
    {
        public static readonly Color Asphalt           = Hex("#4A4344"); // road base (warm charcoal)
        public static readonly Color AsphaltPatch      = Hex("#6A5E58"); // repair patches, worn line
        public static readonly Color LanePaint         = Hex("#F4EFE6"); // lines, curb white
        public static readonly Color CurbRed           = Hex("#D43A2F"); // curb red, tyre-wall tops
        public static readonly Color Earth             = Hex("#A8553A"); // red-earth verge and ground (Harare soil)
        public static readonly Color EarthGreyBrown    = Hex("#8C7560"); // southern grey-brown sandy patches (TERRAIN_RESEARCH §1.1)
        public static readonly Color Concrete          = Hex("#D8C7A8"); // jersey walls, durawalls, plinths
        public static readonly Color PlasterOchre      = Hex("#E3B98A");
        public static readonly Color PlasterTerracotta = Hex("#C9826B");
        public static readonly Color PlasterMint       = Hex("#B7C4B0");
        public static readonly Color Balcony           = Hex("#8C5A3C");
        public static readonly Color TinRust           = Hex("#A65E3A");
        public static readonly Color TinGalv           = Hex("#B9B2A6");
        public static readonly Color TarpBlue          = Hex("#2E86AB");
        public static readonly Color TarpRed           = Hex("#E94F37");
        public static readonly Color TarpGreen         = Hex("#3BA55C");
        public static readonly Color Jacaranda         = Hex("#8E6CC7");
        public static readonly Color JacarandaLight    = Hex("#B497E0");
        public static readonly Color KombiBlue         = Hex("#2B5FA8");
        public static readonly Color Glass             = Hex("#33404D");
        public static readonly Color Tyre              = Hex("#1F1B1C"); // tyres, power lines (warm black)
        public static readonly Color KopjeGranite      = Hex("#8A8378"); // TERRAIN_RESEARCH §1.1 backdrop kopje
        public static readonly Color KopjeLichen       = Hex("#B8923A");
        public static readonly Color SunLight          = Hex("#FFC98F"); // key light
        public static readonly Color SkyTop            = Hex("#7F9CC9"); // ambient sky
        public static readonly Color Haze              = Hex("#E9B98C"); // fog, horizon
        public static readonly Color Skyline           = Hex("#9C7E8E"); // distant CBD towers (violet haze)
        public static readonly Color Smoke             = Hex("#EADFD3");
        public static readonly Color Skin1             = Hex("#5A3825");
        public static readonly Color Skin2             = Hex("#7B4A2E");
        public static readonly Color Skin3             = Hex("#3E2618");
    }

    // Victoria Falls — Zambezi Circuit (TERRAIN_RESEARCH §2.6): "Humid April morning on the Zambezi: dark basalt gorges,
    // a white wall of water and its smoke, rainforest greens and olive mopane on red Kalahari sand."
    public static class VicFalls
    {
        public static readonly Color WetTar        = Hex("#2F3133"); // spray-soaked road (rainforest sector)
        public static readonly Color Tar           = Hex("#45403F"); // dry two-lane tar (warm)
        public static readonly Color KalahariSand  = Hex("#B5582F"); // "distinctive red sands": verges, ground
        public static readonly Color Basalt        = Hex("#3B3A3C"); // Jurassic basalt cliffs
        public static readonly Color BasaltWet     = Hex("#26282B"); // wet black where the spray reaches
        public static readonly Color Spray         = Hex("#E8EEF0"); // Mosi-oa-Tunya cloud, cascade
        public static readonly Color River         = Hex("#5E7A6E"); // green-grey Zambezi
        public static readonly Color RiverTeal     = Hex("#3F7F7A"); // deeper teal in the gorge
        public static readonly Color Rainforest    = Hex("#2E5B2A"); // waterberry, ebony, figs
        public static readonly Color RainforestDeep= Hex("#1F4220"); // understorey / ebony
        public static readonly Color Palm          = Hex("#4F7A2E"); // ivory / wild date palm fronds
        public static readonly Color Mopane        = Hex("#7C8A3F"); // mopane foliage
        public static readonly Color MopaneDry     = Hex("#A39248"); // drying mopane, grass
        public static readonly Color BaobabBark    = Hex("#8E7A6A"); // grey-brown baobab bark (warm)
        public static readonly Color Steel         = Hex("#6E7275"); // bridge steel [build]
        public static readonly Color StoneWall     = Hex("#8A7B6A"); // low rim stone wall (basalt + sandstone mix)
        public static readonly Color HotelWhite    = Hex("#F1EDE4"); // Edwardian columns, lane paint
        public static readonly Color FlameLily     = Hex("#E0452B"); // national flower, curbs
        public static readonly Color SunLight      = Hex("#FFF0D8"); // soft humid morning key
        public static readonly Color SkyTop        = Hex("#9FB4CC"); // milky humid zenith
        public static readonly Color Haze          = Hex("#DCE3E2"); // fog, spray haze
    }

    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var c);
        return c;
    }

    public static Color WithAlpha(Color c, float a) { c.a = a; return c; }
}
