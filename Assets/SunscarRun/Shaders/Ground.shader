// B11 (A069 A070 A072 A073 A074): terrain ground for the SceneryV2 tiles. One material per track, no extra draw calls.
// _BaseMap = the baked macro colour map (uv0 0..1 over the whole square). The HD detail set is sampled in world metres at
// two scales (the second rotated 37 deg and 3.7x larger) and the two are blended by a 30 m noise mask, so the 2 m tile
// never repeats in a grid. A world-space macro overlay (noise at _MacroTile and 4.3x _MacroTile) varies value and pushes the
// colour toward _DryColor / _PatchColor in soft patches. _Sat / _Grade are the per-track colour script (SAD §5.11).
Shader "Sunscar/Ground"
{
    Properties
    {
        _BaseMap ("Macro map", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _DetailAlbedoMap ("Detail albedo (grey, mean 0.5)", 2D) = "grey" {}
        _DetailNormalMap ("Detail normal", 2D) = "bump" {}
        _Noise ("Noise (RGBA tileable)", 2D) = "gray" {}
        _Tile ("Detail tile (m)", Float) = 2
        _Tile2Mul ("Second detail scale", Float) = 3.7
        _DetailAlbedoMapScale ("Detail albedo strength", Range(0, 2)) = 0.8
        _DetailNormalMapScale ("Detail normal strength", Range(0, 2)) = 0.8
        _MacroTile ("Macro noise tile (m)", Float) = 38
        _MacroContrast ("Baked macro map contrast", Range(0, 1)) = 1
        _MacroVar ("Macro value variation", Range(0, 1)) = 0.22
        _DryColor ("Dry patch colour", Color) = (0.55, 0.47, 0.30, 1)
        _DryAmt ("Dry patch amount", Range(0, 1)) = 0.3
        _PatchColor ("Bare patch colour", Color) = (0.45, 0.33, 0.22, 1)
        _PatchAmt ("Bare patch amount", Range(0, 1)) = 0.2
        _Grade ("Colour grade (multiply)", Color) = (1, 1, 1, 1)
        _Sat ("Saturation", Range(0, 2)) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.06
        // TV-P: far bushveld recolour (0 = off, the old look). Past _FarStart..._FarEnd (m from the camera) the albedo blends to
        // ochre / brown-rust grass and grey-green bush with dark scrub dots, so the far rim stops reading as pale sand.
        _FarAmt ("Far bush amount", Range(0, 1)) = 0
        _FarStart ("Far start (m)", Float) = 120
        _FarEnd ("Far end (m)", Float) = 450
        _FarGrass ("Far grass (ochre)", Color) = (0.42, 0.33, 0.18, 1)
        _FarRust ("Far grass (brown-rust)", Color) = (0.36, 0.22, 0.13, 1)
        _FarBush ("Far bush (grey-green)", Color) = (0.24, 0.26, 0.17, 1)
        _ScrubColor ("Scrub dots", Color) = (0.11, 0.12, 0.08, 1)
        _ScrubAmt ("Scrub dot cover", Range(0, 1)) = 0.35
        _ScrubSize ("Scrub dot size (m)", Float) = 9
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DetailAlbedoMap); SAMPLER(sampler_DetailAlbedoMap);
            TEXTURE2D(_DetailNormalMap); SAMPLER(sampler_DetailNormalMap);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _DetailAlbedoMap_ST, _DetailNormalMap_ST, _Noise_ST;
                half4 _BaseColor, _DryColor, _PatchColor, _Grade;
                float _Tile, _Tile2Mul, _DetailAlbedoMapScale, _DetailNormalMapScale, _MacroTile, _MacroContrast, _MacroVar, _DryAmt, _PatchAmt, _Sat, _Smoothness;
                half4 _FarGrass, _FarRust, _FarBush, _ScrubColor;
                float _FarAmt, _FarStart, _FarEnd, _ScrubAmt, _ScrubSize;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float fog : TEXCOORD3; };
            V vert(A i)
            {
                V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; o.fog = ComputeFogFactor(o.p.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 wp = i.w; float3 n0 = normalize(i.n);
                float2 xz = wp.xz;
                half3 macro = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                // RW1b (A072): the baked macro map's dark blotches compressed toward its low-mip mean (per track)
                half3 macroMean = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, i.uv, 6).rgb * _BaseColor.rgb;
                macro = lerp(macroMean, macro, _MacroContrast);

                // ---- macro overlay: two noise octaves in world space (38 m and ~160 m) ----
                half4 n1 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, xz / _MacroTile);
                half4 n2 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, xz / (_MacroTile * 4.3) + 0.37);
                half v = (n1.r - 0.5) * 0.6 + (n2.g - 0.5) * 0.9;
                half3 alb = macro * (1.0 + v * _MacroVar * 2.0);
                half lumM = dot(macro, half3(0.3, 0.59, 0.11));
                half dry = saturate((n2.b - 0.45) * 3.0 + (n1.a - 0.5)) * _DryAmt;
                alb = lerp(alb, _DryColor.rgb * (lumM / max(1e-3, dot(_DryColor.rgb, half3(0.3, 0.59, 0.11)))) * (0.85 + 0.3 * n1.g), dry);
                // RW1b (A072): soft wide-falloff bare patches from a rotated third sample (no hard-edged leopard print, no repeat)
                half4 n3 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, mul(float2x2(0.6018, 0.7986, -0.7986, 0.6018), xz) / (_MacroTile * 1.7) + 0.61);
                half bare = smoothstep(0.42, 0.78, (n1.b + n3.g) * 0.5) * smoothstep(0.3, 0.7, n2.r) * _PatchAmt;
                alb = lerp(alb, _PatchColor.rgb * (0.9 + 0.2 * n1.r), bare);

                // ---- detail at two scales, blended by a 30 m mask: no grid repeat ----
                float2 u1 = xz / _Tile;
                float2x2 rot = float2x2(0.7986, -0.6018, 0.6018, 0.7986);
                float2 u2 = mul(rot, xz) / (_Tile * _Tile2Mul) + 0.21;
                half m = saturate((SAMPLE_TEXTURE2D(_Noise, sampler_Noise, xz / 30.0 + 0.11).a - 0.5) * 3.0 + 0.5);
                half d1 = SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, u1).r;
                half d2 = SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, u2).r;
                half d = lerp(d1, d2, m * 0.85);
                // RW1b (A072/A069): detail contrast fades with distance (the detail map's dark blotches printed a camo pattern from height)
                float camD = distance(_WorldSpaceCameraPos, wp);
                alb *= lerp(1.0, d * 2.0, _DetailAlbedoMapScale * lerp(1.0, 0.3, saturate((camD - 35.0) / 160.0)));

                // ---- per-track colour script ----
                alb *= _Grade.rgb;
                half lum = dot(alb, half3(0.3, 0.59, 0.11));
                alb = max(0, lerp(lum.xxx, alb, _Sat));

                // ---- TV-P: far bushveld (grass tones by two noise octaves, grey-green bush clumps, dark scrub dots) ----
                float far = smoothstep(_FarStart, _FarEnd, camD) * _FarAmt;
                if (far > 0.001)
                {
                    half3 grass = lerp(_FarGrass.rgb, _FarRust.rgb, saturate((n2.r - 0.35) * 2.2));
                    half bushM = saturate((n1.g + n3.b) - 0.85) * 1.6;
                    half3 fb = lerp(grass, _FarBush.rgb, saturate(bushM)) * (0.85 + 0.3 * n1.r);
                    half sd = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, xz / _ScrubSize + 0.43).r;
                    half sd2 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, mul(rot, xz) / (_ScrubSize * 0.47) + 0.17).g;
                    half dots = smoothstep(1.0 - _ScrubAmt, 1.0 - _ScrubAmt + 0.12, max(sd, sd2 * 0.97));
                    fb = lerp(fb, _ScrubColor.rgb, dots * 0.85);
                    alb = lerp(alb, fb, far);
                }

                // ---- normal (ground is near up-facing: world-space perturbation) ----
                half3 na = UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, u1));
                half3 nb = UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, u2));
                half2 nt = lerp(na.xy, mul(transpose(rot), nb.xy), m * 0.85) * _DetailNormalMapScale;
                float3 n = normalize(n0 + float3(nt.x, 0, nt.y));

                // ---- light ----
                float4 sc = TransformWorldToShadowCoord(wp);
                Light L = GetMainLight(sc);
                float ndl = saturate(dot(n, L.direction));
                half ao = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor aof = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.p));
                    ao = aof.indirectAmbientOcclusion;
                #endif
                half3 amb = SampleSH(n) * ao;
                half3 c = alb * (L.color * ndl * L.shadowAttenuation + amb);
                float3 vd = normalize(_WorldSpaceCameraPos - wp);
                float3 hv = normalize(L.direction + vd);
                c += L.color * pow(saturate(dot(n, hv)), exp2(2.0 + _Smoothness * 9.0)) * _Smoothness * _Smoothness * L.shadowAttenuation * ndl;
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert(float4 p : POSITION, float3 nrm : NORMAL) : SV_POSITION
            {
                float3 w = TransformObjectToWorld(p.xyz); float3 nw = TransformObjectToWorldNormal(nrm);
                float4 c = TransformWorldToHClip(ApplyShadowBias(w, nw, _LightDirection));
                #if UNITY_REVERSED_Z
                    c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return c;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 p : SV_POSITION; float3 n : TEXCOORD0; };
            V vert(float4 p : POSITION, float3 n : NORMAL) { V o; o.p = TransformObjectToHClip(p.xyz); o.n = TransformObjectToWorldNormal(n); return o; }
            half4 frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
