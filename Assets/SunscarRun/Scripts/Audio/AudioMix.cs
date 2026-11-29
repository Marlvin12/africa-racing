// Static gain layer (GAME_DESIGN_PLAN §6.7): mixer authoring is editor-UI work, so every synthesized source multiplies
// these in. Settings sliders bind here until a real AudioMixer exists.
public static class AudioMix
{
    public static float Master = 1f;
    public static float Sfx = 0.8f;
    public static float Ambient = 0.35f;
    public static float Music = 0.5f;
    /// <summary>Engine share of the SFX bus.</summary>
    public const float Engine = 0.55f;
}
