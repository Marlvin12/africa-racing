// RW2-VF (A025/A028, VICFALLS_SPEC §7.3): one shader for the scanned gorge walls and their backing core.
// Base = the scan's own baked albedo, unified toward one basalt tint through its luminance; world-space triplanar Rock031
// (value + height + normal) at 4 m and 23 m gives the 10 cm - 1 m fracture; a wetness mask from the world position
// (distance to the falls line, depth below the lip) darkens the rock, blends Rock037 and raises smoothness; far from the
// spray the sun-facing rock takes a red-brown cliff_side cast; moss on up-facing wet rock and under the rim; the foot of
// the First Gorge fades into the mist colour by world Y. No streak noise (that read as bark).
// Not SRP-Batcher compatible on purpose (_InstPad lives outside UnityPerMaterial): the modules draw GPU-instanced.
Shader "Sunscar/BasaltScan"
{
    Properties
    {
        _BaseMap ("Scan albedo", 2D) = "gray" {}
        _Rock ("Rock031 albedo", 2D) = "gray" {}
        _RockN ("Rock031 normal (GL)", 2D) = "bump" {}
        _RockH ("Rock031 height", 2D) = "gray" {}
        _WetRock ("Rock037 albedo", 2D) = "gray" {}
        _DryRock ("cliff_side albedo", 2D) = "gray" {}
        _LumMean ("Scan mean luminance (linear)", Float) = 0.12
        _RockMean ("Rock031 mean luminance", Float) = 0.1
        _Unify ("Unify toward tint", Range(0, 1)) = 0.6
        _DryTint ("Sunlit dry tint", Color) = (0.37, 0.29, 0.23, 1)
        _WetTint ("Wet tint", Color) = (0.118, 0.106, 0.102, 1)
        _RedTint ("Dry-leg red-brown", Color) = (0.42, 0.27, 0.18, 1)
        _Moss ("Moss", Color) = (0.31, 0.42, 0.18, 1)
        _Value ("Value scale", Float) = 1
        _Detail ("Rock031 overlay", Range(0, 1)) = 0.5
        _NormalStr ("Normal strength", Range(0, 2)) = 0.9
        _Smooth ("Dry smoothness", Range(0, 1)) = 0.15
        _WetSmooth ("Wet smoothness", Range(0, 1)) = 0.55
        _FallsX ("Falls line x", Float) = 730
        _SprayNear ("Spray full (m from falls)", Float) = 135
        _SprayFar ("Spray gone (m from falls)", Float) = 300
        _RimY ("Rim height (y)", Float) = -1.2
        _MistColor ("Mist", Color) = (0.78, 0.82, 0.84, 1)
        _MistY ("Mist top (world y)", Float) = -58
        _MistDepth ("Mist depth (m)", Float) = 40
        _MistAmt ("Mist amount", Range(0, 1)) = 0.7
        _ShadeLift ("Warm shade lift", Color) = (0.05, 0.04, 0.032, 1)
        _Ambient ("Ambient scale", Range(0, 2)) = 1.3
        _MossAmt ("Moss amount", Range(0, 1)) = 0.8
        _Fringe ("Green fringe under the rim", Range(0, 1)) = 0.8
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull (scans are open shells: Off)", Float) = 0
        _InstPad ("(instancing pad)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Rock); SAMPLER(sampler_Rock);
            TEXTURE2D(_RockN); SAMPLER(sampler_RockN);
            TEXTURE2D(_RockH); SAMPLER(sampler_RockH);
            TEXTURE2D(_WetRock); SAMPLER(sampler_WetRock);
            TEXTURE2D(_DryRock); SAMPLER(sampler_DryRock);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _DryTint, _WetTint, _RedTint, _Moss, _MistColor, _ShadeLift;
                float _LumMean, _RockMean, _Unify, _Value, _Detail, _NormalStr, _Smooth, _WetSmooth, _FallsX, _SprayNear, _SprayFar, _RimY, _MistY, _MistDepth, _MistAmt, _Ambient, _MossAmt, _Fringe;
            CBUFFER_END
            float _InstPad;
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float fog : TEXCOORD2; float2 uv : TEXCOORD3; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i);
                o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(i.n); o.fog = ComputeFogFactor(o.p.z); o.uv = i.uv;
                return o;
            }
            // wall-plane uv rotated 25 deg so the diagonal grain of Rock031/037 lies level
            float2 Rot(float2 u) { return float2(u.x * 0.9063 - u.y * 0.4226, u.x * 0.4226 + u.y * 0.9063); }
            half4 frag(V i, half facing : VFACE) : SV_Target
            {
                float3 wp = i.w; float3 n0 = normalize(i.n) * (facing < 0 ? -1.0 : 1.0);
                float3 bw = pow(abs(n0), 4.0); bw /= (bw.x + bw.y + bw.z);
                float depth = _RimY - wp.y;
                float2 ua = Rot(wp.zy), ub = Rot(wp.xy), uc = wp.xz;

                // ---- wetness: spray side of the falls line, wetter low down ----
                float dF = abs(_FallsX - wp.x);
                float spray = 1.0 - smoothstep(_SprayNear, _SprayFar, dF);
                float wet = saturate(spray * (0.7 + 0.3 * saturate(depth / 50.0)));
                float dry = 1.0 - spray;

                // ---- Rock031 at 4 m and 23 m: value, height, normal ----
                half r4 = dot(SAMPLE_TEXTURE2D(_Rock, sampler_Rock, ua / 4.0).rgb * bw.x + SAMPLE_TEXTURE2D(_Rock, sampler_Rock, ub / 4.0).rgb * bw.z + SAMPLE_TEXTURE2D(_Rock, sampler_Rock, uc / 4.0).rgb * bw.y, half3(0.3, 0.59, 0.11));
                half r23 = dot(SAMPLE_TEXTURE2D(_Rock, sampler_Rock, ua / 23.0 + 0.37).rgb * bw.x + SAMPLE_TEXTURE2D(_Rock, sampler_Rock, ub / 23.0 + 0.37).rgb * bw.z + SAMPLE_TEXTURE2D(_Rock, sampler_Rock, uc / 23.0 + 0.37).rgb * bw.y, half3(0.3, 0.59, 0.11));
                half h4 = SAMPLE_TEXTURE2D(_RockH, sampler_RockH, ua / 4.0).r * bw.x + SAMPLE_TEXTURE2D(_RockH, sampler_RockH, ub / 4.0).r * bw.z + SAMPLE_TEXTURE2D(_RockH, sampler_RockH, uc / 4.0).r * bw.y;
                half h23 = SAMPLE_TEXTURE2D(_RockH, sampler_RockH, ua / 23.0 + 0.37).r * bw.x + SAMPLE_TEXTURE2D(_RockH, sampler_RockH, ub / 23.0 + 0.37).r * bw.z + SAMPLE_TEXTURE2D(_RockH, sampler_RockH, uc / 23.0 + 0.37).r * bw.y;
                float camD = distance(_WorldSpaceCameraPos, wp);
                float nearW = 1.0 - saturate((camD - 60.0) / 160.0);          // the 4 m layer fades out with distance (it shimmers there)
                half det = lerp(1.0, saturate(r4 / max(1e-3, _RockMean)) , 0.75 * nearW) * lerp(1.0, clamp(r23 / max(1e-3, _RockMean), 0.4, 1.7), 0.6);
                half crev = lerp(1.0, smoothstep(0.12, 0.55, h4), 0.55 * nearW) * lerp(1.0, smoothstep(0.1, 0.6, h23), 0.4);   // height blend: crevices go dark

                // ---- scan albedo unified through its luminance ----
                half3 scan = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half lum = dot(scan, half3(0.3, 0.59, 0.11)) / max(1e-3, _LumMean);
                half3 tint = lerp(_DryTint.rgb, _WetTint.rgb * 2.2, wet);
                float sunFace = saturate(dot(n0, _MainLightPosition.xyz) * 0.5 + 0.5);
                half3 dryC = SAMPLE_TEXTURE2D(_DryRock, sampler_DryRock, (bw.x > bw.z ? ua : ub) / 9.0).rgb;
                tint = lerp(tint, _RedTint.rgb * (0.6 + 1.6 * dot(dryC, half3(0.33, 0.34, 0.33))), dry * 0.45 * sunFace);
                half3 alb = lerp(scan * (0.11 / max(1e-3, _LumMean)), clamp(lum, 0.15, 2.6) * tint, _Unify);
                alb *= lerp(1.0, det * crev, _Detail * 1.6) * _Value;
                half3 wr = SAMPLE_TEXTURE2D(_WetRock, sampler_WetRock, (bw.y > 0.5 ? uc : (bw.x > bw.z ? ua : ub)) / 7.0).rgb;
                alb = lerp(alb, alb * (0.45 + 4.0 * dot(wr, half3(0.33, 0.34, 0.33))), wet * 0.5);
                alb *= lerp(1.0, 0.55, wet);

                // ---- moss / fern green: up-facing wet rock, the top 3 m under the rim, and where the scan itself is green ----
                float scanGreen = saturate((scan.g - max(scan.r, scan.b)) * 14.0);
                float up = smoothstep(0.45, 0.8, n0.y);
                float mossM = saturate((up * (0.08 + 0.42 * spray) + (1.0 - smoothstep(1.0, 4.5, depth)) * spray * _Fringe) * smoothstep(0.25, 0.6, h23 + (r4 / max(1e-3, _RockMean)) * 0.2) + scanGreen * 0.35) * _MossAmt;
                half3 dryGrass = half3(0.36, 0.31, 0.15);
                half3 mossC = lerp(dryGrass, _Moss.rgb, saturate(spray * 1.5)) * (0.2 + 0.45 * saturate(lum * 0.6)) * (0.5 + 0.7 * saturate(det * crev));
                alb = lerp(alb, mossC, mossM * 0.8);

                // ---- normal: geometry + triplanar Rock031 ----
                half3 na = UnpackNormal(SAMPLE_TEXTURE2D(_RockN, sampler_RockN, ua / 4.0));
                half3 nb2 = UnpackNormal(SAMPLE_TEXTURE2D(_RockN, sampler_RockN, ub / 4.0));
                half3 nc = UnpackNormal(SAMPLE_TEXTURE2D(_RockN, sampler_RockN, uc / 4.0));
                float3 tx = float3(0, na.y, na.x) * bw.x + float3(nb2.x, nb2.y, 0) * bw.z + float3(nc.x, 0, nc.y) * bw.y;
                float3 n = normalize(n0 + tx * _NormalStr * (0.35 + 0.65 * nearW) * (1.0 - mossM * 0.5));

                // ---- light ----
                float4 sc = TransformWorldToShadowCoord(wp);
                Light L = GetMainLight(sc);
                float ndl = saturate(dot(n, L.direction));
                float shadow = L.shadowAttenuation;
                half3 amb = SampleSH(n) * _Ambient * half3(1.08, 0.97, 0.86);
                float wrapL = saturate(dot(n, L.direction) * 0.5 + 0.5);
                half3 bounce = L.color * half3(0.46, 0.39, 0.33) * 0.10 * (0.5 + 0.5 * wrapL);
                half3 c = alb * (L.color * ndl * shadow + amb + bounce) + _ShadeLift.rgb * (1.0 - mossM * 0.5) * (1.0 - ndl * shadow) * crev;
                float3 vd = normalize(_WorldSpaceCameraPos - wp);
                float sm = lerp(_Smooth, _WetSmooth, wet) * (1.0 - mossM * 0.7) * crev;
                float3 hv = normalize(L.direction + vd);
                float spec = pow(saturate(dot(n, hv)), exp2(2.0 + sm * 9.0)) * sm * sm * 1.2;
                c += L.color * spec * shadow * ndl;
                float fr = pow(1.0 - saturate(dot(n, vd)), 4.0);
                c += GlossyEnvironmentReflection(reflect(-vd, n), 1.0 - sm, 1.0) * fr * sm * 0.3;

                // ---- the foot of the First Gorge is lost in mist (world Y), lighter in the dry legs ----
                float mist = saturate((_MistY - wp.y) / max(1.0, _MistDepth)) * _MistAmt * (0.25 + 0.75 * spray);
                c = lerp(c, _MistColor.rgb * (amb * 0.6 + L.color * 0.35), mist);
                c *= 1.0 + _InstPad;
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct A { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert(A i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 w = TransformObjectToWorld(i.p.xyz); float3 nw = TransformObjectToWorldNormal(i.n);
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
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert(A i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.p.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 n : TEXCOORD0; };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); o.p = TransformObjectToHClip(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
