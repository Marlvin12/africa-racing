// TV-0 task 0.4 (TRACK_VIEWS_PLAN §3, P4): exponential height fog as one full-screen pass. Used by URP's built-in
// Full Screen Pass Renderer Feature ("SunscarHeightFog" on PC_Renderer / PC_Medium_Renderer; off on PC_Low_Renderer),
// injected before transparents so spray, plume, particles and the falls curtain draw on top unfogged.
// Reconstructs world position from the camera depth texture and alpha-blends the fog colour over the opaque image
// (no colour copy). Optical depth of density(y) = d · exp(-(y - base) / falloff), integrated along the view ray, plus
// one optional AABB local volume (the VF spray). Sun inscatter tint: pow(saturate(dot(viewDir, sunDir)), 8).
// Sky pixels (raw depth at the far plane) are skipped except a 2° blend above the horizon.
// Parameters are globals set by TrackAtmosphere (Scripts/Core); density 0 and no volume = neutral (early out).
Shader "Sunscar/HeightFog"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Blend SrcAlpha OneMinusSrcAlpha
        Stencil { Ref 0 ReadMask 64 Comp Equal }   // TV-SV: skip far silhouettes (bit 64); they apply SrHeightFog.hlsl with their own weight
        Pass
        {
            Name "HeightFog"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _SrFogColor;     // rgb fog colour
            float4 _SrFogParams;    // x density (1/m at base), y base height (m), z falloff (m), w max opacity
            float4 _SrFogSun;       // xyz unit direction towards the sun, w inscatter strength (0-1)
            float4 _SrFogSunColor;  // rgb inscatter colour
            float4 _SrFogVolMin;    // xyz AABB min, w volume density (1/m)
            float4 _SrFogVolMax;    // xyz AABB max, w unused
            float4 _SrFogMisc;      // x horizon blend (deg), y start distance (m), z sky distance (m)

            float OpticalHeight(float3 cam, float3 dir, float dist)
            {
                float H = max(_SrFogParams.z, 1.0);
                float k = dir.y * dist / H;                               // change of exponent along the ray
                float base = exp(-(cam.y - _SrFogParams.y) / H);
                float f = abs(k) > 1e-4 ? (1.0 - exp(-k)) / k : 1.0;      // ∫0..1 exp(-k t) dt
                return _SrFogParams.x * dist * base * f;
            }

            float OpticalVolume(float3 cam, float3 dir, float dist)
            {
                if (_SrFogVolMin.w <= 0) return 0;
                float3 inv = 1.0 / (abs(dir) > 1e-5 ? dir : 1e-5);
                float3 t0 = (_SrFogVolMin.xyz - cam) * inv, t1 = (_SrFogVolMax.xyz - cam) * inv;
                float3 tn = min(t0, t1), tf = max(t0, t1);
                float a = max(max(tn.x, tn.y), max(tn.z, 0.0)), b = min(min(tf.x, tf.y), min(tf.z, dist));
                return _SrFogVolMin.w * max(0.0, b - a);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (_SrFogParams.x <= 0 && _SrFogVolMin.w <= 0) return 0;   // neutral: nothing to add
                float2 uv = input.texcoord;
                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool sky = raw <= 1e-7;
                #else
                    bool sky = raw >= 1.0 - 1e-7;
                    raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                #endif
                float3 wpos = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 cam = _WorldSpaceCameraPos;
                float3 ray = wpos - cam;
                float dist = length(ray);
                float3 dir = ray / max(dist, 1e-4);
                half skyW = 1;
                if (sky)
                {
                    float elev = degrees(asin(saturate(dir.y)));
                    skyW = saturate(1.0 - elev / max(_SrFogMisc.x, 0.01));
                    if (skyW <= 0) return 0;
                    dist = _SrFogMisc.z;
                }
                dist = max(0.0, dist - _SrFogMisc.y);
                float od = OpticalHeight(cam, dir, dist) + OpticalVolume(cam, dir, dist);
                float fog = (1.0 - exp(-od)) * _SrFogParams.w * skyW;
                float sunAmt = pow(saturate(dot(dir, _SrFogSun.xyz)), 8.0) * _SrFogSun.w;
                half3 col = lerp(_SrFogColor.rgb, _SrFogSunColor.rgb, sunAmt);
                return half4(col, saturate(fog));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
