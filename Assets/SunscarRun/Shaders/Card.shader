// B13: alpha-clipped, double-sided lit card for crowd figures and cloth flags.
// Crowd (_BobAmp > 0): each figure (one atlas cell, UVs inset inside the cell) hops on its own phase, hashed from the
// cell id + the renderer position, so neighbours never move in sync. Flag (_WaveAmp > 0): a travelling wave along the
// mesh normal, amplitude growing with uv.x (0 at the hoist), plus fake fold shading. No shadow caster (cheap, no shadows).
Shader "Sunscar/Card"
{
    Properties
    {
        _BaseMap ("Atlas", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.5
        _Cells ("Atlas cells (x, y)", Vector) = (16, 4, 0, 0)
        _BobAmp ("Bob amplitude (m)", Float) = 0
        _BobFreq ("Bob frequency (Hz)", Float) = 1.3
        _WaveAmp ("Wave amplitude (m)", Float) = 0
        _WaveFreq ("Wave speed", Float) = 5
        _WaveLen ("Waves per flag", Float) = 7
        _Wrap ("Light wrap", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; half4 _BaseColor; half _Cutoff; float4 _Cells;
                float _BobAmp, _BobFreq, _WaveAmp, _WaveFreq, _WaveLen; half _Wrap;
            CBUFFER_END
            float Hash(float n) { return frac(sin(n) * 43758.5453); }
            float3 Displace(float3 pos, float3 nrm, float2 uv, float ph, out float fold)
            {
                float3 w = TransformObjectToWorld(pos);
                float t = _Time.y; fold = 0;
                if (_BobAmp > 0)
                {
                    float3 o = UNITY_MATRIX_M._m03_m13_m23;
                    float cell = floor(uv.x * _Cells.x) + floor(uv.y * _Cells.y) * _Cells.x;
                    // per-figure phase: atlas cell id (all 4 corners agree) + the block's position
                    float h = Hash(cell * 12.9898 + ph * 37.13 + dot(o.xz, float2(0.13, 0.71)));
                    float f = _BobFreq * (0.7 + 0.6 * Hash(h * 91.7));
                    float hop = max(0, sin((t * f + h) * 6.2832));
                    w.y += _BobAmp * hop * hop * (0.4 + 0.6 * Hash(h * 17.3));
                }
                if (_WaveAmp > 0)
                {
                    float3 n = normalize(TransformObjectToWorldNormal(nrm));
                    float ph = uv.x * _WaveLen - t * _WaveFreq + dot(w.xz, float2(0.11, 0.07));
                    float a = _WaveAmp * uv.x;
                    w += n * a * (sin(ph) + 0.35 * sin(ph * 2.3 + 1.7));
                    w.y -= uv.x * uv.x * _WaveAmp * 0.6;
                    fold = cos(ph) * saturate(uv.x * 3);
                }
                return w;
            }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; float3 n : TEXCOORD2; float fog : TEXCOORD3; float fold : TEXCOORD4; };
            V vert(A i)
            {
                V o; float fold;
                o.w = Displace(i.p.xyz, i.n, i.uv, i.c.r, fold); o.fold = fold;
                o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.fog = ComputeFogFactor(o.p.z);
                return o;
            }
            half4 frag(V i, half face : VFACE) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                clip(c.a - _Cutoff);
                float3 n = normalize(i.n) * (face > 0 ? 1 : -1);
                Light L = GetMainLight(TransformWorldToShadowCoord(i.w));
                half nl = saturate((dot(n, L.direction) + _Wrap) / (1 + _Wrap));
                half3 col = c.rgb * (SampleSH(n) + L.color * nl * L.shadowAttenuation);
                col *= 1 + 0.22 * i.fold;
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; float f; o.p = TransformWorldToHClip(Displace(i.p.xyz, i.n, i.uv, i.c.r, f)); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o; }
            half4 frag(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; };
            V vert(A i) { V o; float f; o.p = TransformWorldToHClip(Displace(i.p.xyz, i.n, i.uv, i.c.r, f)); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag(V i, half face : VFACE) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff); return half4(normalize(i.n) * (face > 0 ? 1 : -1), 0); }
            ENDHLSL
        }
    }
}
