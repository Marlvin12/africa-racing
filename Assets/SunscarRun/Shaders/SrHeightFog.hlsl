// TV-SV step 0: the Sunscar/HeightFog maths as an include, so far silhouettes (Sunscar/FarSilhouette, Sunscar/BackdropRock)
// can apply the same height fog themselves with a per-material weight (_HeightFog: 1 = exactly what the full-screen pass
// would add, 0.3 = 30 % of its opacity). Those shaders write stencil bit 64 and the full-screen pass skips that bit, so a
// far band is fogged once, by its own material. Globals are set by TrackAtmosphere (density 0 = neutral).
#ifndef SR_HEIGHT_FOG_INCLUDED
#define SR_HEIGHT_FOG_INCLUDED

float4 _SrFogColor, _SrFogParams, _SrFogSun, _SrFogSunColor, _SrFogVolMin, _SrFogVolMax, _SrFogMisc;

float SrOpticalHeight(float3 cam, float3 dir, float dist)
{
    float H = max(_SrFogParams.z, 1.0);
    float k = dir.y * dist / H;
    float base = exp(-(cam.y - _SrFogParams.y) / H);
    float f = abs(k) > 1e-4 ? (1.0 - exp(-k)) / k : 1.0;
    return _SrFogParams.x * dist * base * f;
}

float SrOpticalVolume(float3 cam, float3 dir, float dist)
{
    if (_SrFogVolMin.w <= 0) return 0;
    float3 inv = 1.0 / (abs(dir) > 1e-5 ? dir : 1e-5);
    float3 t0 = (_SrFogVolMin.xyz - cam) * inv, t1 = (_SrFogVolMax.xyz - cam) * inv;
    float3 tn = min(t0, t1), tf = max(t0, t1);
    float a = max(max(tn.x, tn.y), max(tn.z, 0.0)), b = min(min(tf.x, tf.y), min(tf.z, dist));
    return _SrFogVolMin.w * max(0.0, b - a);
}

// col = the surface's final colour (after its own scene fog); returns it with weight × the pass's height fog on top
half3 SrApplyHeightFog(half3 col, float3 wpos, half weight)
{
    if ((_SrFogParams.x <= 0 && _SrFogVolMin.w <= 0) || weight <= 0) return col;
    float3 cam = _WorldSpaceCameraPos;
    float3 ray = wpos - cam;
    float dist = length(ray);
    float3 dir = ray / max(dist, 1e-4);
    dist = max(0.0, dist - _SrFogMisc.y);
    float od = SrOpticalHeight(cam, dir, dist) + SrOpticalVolume(cam, dir, dist);
    float fog = saturate((1.0 - exp(-od)) * _SrFogParams.w) * weight;
    float sunAmt = pow(saturate(dot(dir, _SrFogSun.xyz)), 8.0) * _SrFogSun.w;
    half3 fc = lerp(_SrFogColor.rgb, _SrFogSunColor.rgb, sunAmt);
    return lerp(col, fc, saturate(fog));
}
#endif
