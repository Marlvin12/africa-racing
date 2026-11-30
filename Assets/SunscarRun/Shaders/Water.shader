// B03 (A023) sea / B04 (A026) river. Opaque water: two scrolling normal maps, Fresnel to the sky reflection, sun glitter,
// shallow-to-deep colour by shore distance, an animated foam band at the shore plus sparse whitecaps, distance blend to the
// horizon haze. Shore distance: _ShoreMode 0 = analytic (land = {x >= _Shore.x, z <= _Shore.y} U {z <= _Shore.z}, the
// Cape Town coast), 1 = mesh uv2.x in metres (rivers: uv2.x = distance to the nearer bank, flow along _FlowA).
Shader "Sunscar/Water"
{
    Properties
    {
        [Normal] _NormalA ("Normal A", 2D) = "bump" {}
        [Normal] _NormalB ("Normal B", 2D) = "bump" {}
        _FoamTex ("Foam mask", 2D) = "white" {}
        _CrestTex ("Crest mask", 2D) = "black" {}
        _Deep ("Deep", Color) = (0.03, 0.14, 0.22, 1)
        _Shallow ("Shallow", Color) = (0.10, 0.42, 0.46, 1)
        _Horizon ("Horizon haze", Color) = (0.75, 0.84, 0.92, 1)
        _FoamColor ("Foam", Color) = (0.95, 0.97, 0.98, 1)
        _TileA ("Tile A (m)", Float) = 38
        _TileB ("Tile B (m)", Float) = 13
        _FlowA ("Flow A (m/s, xz)", Vector) = (0.9, 0.5, 0, 0)
        _FlowB ("Flow B (m/s, xz)", Vector) = (-0.5, 0.7, 0, 0)
        _NormalStrength ("Normal strength", Range(0, 2)) = 0.7
        _Shore ("Shore (seaX, seaZ, seaSouth)", Vector) = (-214, 380, -550, 0)
        _ShoreMode ("Shore mode (0 analytic, 1 uv2.x)", Float) = 0
        _DepthDist ("Shallow to deep (m)", Float) = 34
        _FoamWidth ("Shore foam width (m)", Float) = 5
        _Caps ("Whitecaps", Range(0, 1)) = 0.16
        _Spec ("Sun glitter", Range(0, 8)) = 2.5
        _HorizonStart ("Horizon blend start (m)", Float) = 1500
        _HorizonEnd ("Horizon blend end (m)", Float) = 3300
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+5" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_NormalA); SAMPLER(sampler_NormalA);
            TEXTURE2D(_NormalB); SAMPLER(sampler_NormalB);
            TEXTURE2D(_FoamTex); SAMPLER(sampler_FoamTex);
            TEXTURE2D(_CrestTex); SAMPLER(sampler_CrestTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _NormalA_ST, _NormalB_ST, _FoamTex_ST, _CrestTex_ST;
                half4 _Deep, _Shallow, _Horizon, _FoamColor;
                float4 _FlowA, _FlowB, _Shore;
                float _TileA, _TileB, _NormalStrength, _ShoreMode, _DepthDist, _FoamWidth, _Caps, _Spec, _HorizonStart, _HorizonEnd;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv2 : TEXCOORD1; };
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float2 uv2 : TEXCOORD1; float fog : TEXCOORD2; };
            V vert(A i)
            {
                V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.uv2 = i.uv2; o.fog = ComputeFogFactor(o.p.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 wp = i.w; float t = _Time.y;
                float dist = distance(wp, _WorldSpaceCameraPos);
                float2 uvA = (wp.xz + _FlowA.xy * t) / _TileA, uvB = (wp.xz + _FlowB.xy * t) / _TileB;
                float3 na = UnpackNormal(SAMPLE_TEXTURE2D(_NormalA, sampler_NormalA, uvA));
                float3 nb = UnpackNormal(SAMPLE_TEXTURE2D(_NormalB, sampler_NormalB, uvB));
                float3 nc = UnpackNormal(SAMPLE_TEXTURE2D(_NormalA, sampler_NormalA, uvA * 0.23 + 0.31));   // long swell
                float fade = 1.0 / (1.0 + dist / 500.0);
                float2 sl = (na.xy * 0.55 + nb.xy * 0.45 * fade + nc.xy * 0.6) * _NormalStrength * lerp(0.35, 1.0, fade);
                float3 n = normalize(float3(sl.x, 1.0, sl.y));
                float3 v = normalize(_WorldSpaceCameraPos - wp);

                float sd = _ShoreMode > 0.5 ? i.uv2.x
                    : min(length(float2(max(_Shore.x - wp.x, 0.0), max(wp.z - _Shore.y, 0.0))), max(wp.z - _Shore.z, 0.0));
                float depth = smoothstep(0.0, _DepthDist, sd + (nc.x + nc.y) * 14.0);
                half3 body = lerp(_Shallow.rgb, _Deep.rgb, depth);

                Light L = GetMainLight();
                float ndl = saturate(dot(n, L.direction));
                half3 amb = SampleSH(float3(0, 1, 0));
                half3 col = body * (amb * 0.9 + L.color * (0.25 + 0.5 * ndl));
                col += _Shallow.rgb * L.color * pow(saturate(sl.x * 1.5 + sl.y * 1.5 + 0.2), 2.0) * 0.20 * (1.0 - depth * 0.6);   // light through the crests

                float fres = 0.02 + 0.98 * pow(1.0 - saturate(dot(n, v)), 5.0);
                float3 r = reflect(-v, n); r.y = abs(r.y);
                half3 refl = GlossyEnvironmentReflection(r, 0.08, 1.0);
                col = lerp(col, min(refl, 1.6), saturate(fres) * 0.7);
                float3 hv = normalize(L.direction + v);
                col += L.color * pow(saturate(dot(n, hv)), 260.0) * _Spec * fade;

                // shore foam: a band that breathes in and out, broken up by the foam mask; a second thinner line further out
                float fm = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, wp.xz / 7.0 + float2(0.013, 0.009) * t).r;
                float fm2 = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, wp.xz / 19.0 - float2(0.008, 0.011) * t).r;
                float wob = sin(t * 0.7 + wp.x * 0.05 + wp.z * 0.045) * 0.5 + 0.5;
                float w = _FoamWidth * (0.55 + 0.6 * wob);
                float band = 1.0 - smoothstep(w * 0.25, w, sd + (fm2 - 0.5) * w * 0.8);
                float ring = saturate(1.0 - abs(sd - w * 2.2 - wob * 2.0) / (w * 0.35)) * 0.6;
                float foam = saturate(band * (0.45 + fm * 0.9) + ring * smoothstep(0.35, 0.7, fm));
                // whitecaps where the wave slope is high (Cape Doctor chop)
                float cr = SAMPLE_TEXTURE2D(_CrestTex, sampler_CrestTex, uvA).r;
                float caps = smoothstep(0.55, 0.85, cr * (0.6 + 0.8 * fm2)) * _Caps * saturate(1.3 - dist / 700.0);
                foam = saturate(foam + caps);
                col = lerp(col, _FoamColor.rgb * (amb * 0.6 + L.color * 0.7), foam);

                col = MixFog(col, i.fog);
                col = lerp(col, _Horizon.rgb, smoothstep(_HorizonStart, _HorizonEnd, dist));
                return half4(col, 1);
            }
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
    }
}
