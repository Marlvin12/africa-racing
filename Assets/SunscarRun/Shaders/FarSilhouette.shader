// TV-0 (TRACK_VIEWS_PLAN §3, P4/P8): far silhouette bands and horizon skirts. Unlit + vertex colour, no shadows,
// no probes, one draw per band. Fog: the scene fog factor plus a per-material extra-fog bias (_FogBias = the band's
// planned fog fraction, P4), so a band sits at a known haze step whatever the global density is.
// Pass "Band": opaque geometry. The Skirt variant (_Skirt = 1) is drawn after the skybox (queue Transparent-50,
// ZWrite off) with a vertical alpha gradient from the fog colour at the bottom to transparent at the top.
Shader "Sunscar/FarSilhouette"
{
    Properties
    {
        _Tint ("Tint (multiplies vertex colour)", Color) = (1, 1, 1, 1)
        _FogBias ("Extra fog fraction (0-1)", Range(0, 1)) = 0
        _FogTint ("Fog colour override (a = weight)", Color) = (0, 0, 0, 0)
        _SceneFog ("Scene fog weight (1 = full exp² curve, 0 = bias only)", Range(0, 1)) = 1
        _HeightFog ("Height fog weight (TV-SV: 1 = full-screen pass value)", Range(0, 1)) = 1
        [Toggle] _Skirt ("Skirt (alpha from vertex colour a)", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst blend", Float) = 0
        [Toggle] _ZWrite ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Band"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Off
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }   // TV-SV: the height-fog pass skips bit 64 (fogged here)
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SrHeightFog.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _FogTint;
                half _FogBias, _Skirt, _SceneFog, _HeightFog;
            CBUFFER_END

            struct A { float4 pos : POSITION; half4 c : COLOR; };
            struct V { float4 p : SV_POSITION; half4 c : TEXCOORD0; float fog : TEXCOORD1; float3 w : TEXCOORD2; };

            V vert(A i)
            {
                V o;
                o.w = TransformObjectToWorld(i.pos.xyz);
                o.p = TransformWorldToHClip(o.w);
                o.c = i.c;
                o.fog = ComputeFogFactor(o.p.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                half3 col = i.c.rgb * _Tint.rgb;
                half3 fogCol = lerp(unity_FogColor.rgb, _FogTint.rgb, _FogTint.a);
                // scene fog first (MixFog keeps the band on the same curve as the rest of the far scene) ...
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                    half sceneVis = lerp(1, saturate(ComputeFogIntensity(i.fog)), _SceneFog);   // TV-MB: bands past the exp² wall use bias only
                #else
                    half sceneVis = 1;
                #endif
                // ... then the band's own extra fraction on top: total fog = 1 - vis * (1 - bias)
                half vis = sceneVis * (1 - _FogBias);
                col = lerp(fogCol, col, vis);
                // TV-SV: height fog applied here (weighted) instead of by the full-screen pass; skirts draw after that pass and never got it
                if (_Skirt < 0.5) col = SrApplyHeightFog(col, i.w, _HeightFog);
                half a = _Skirt > 0.5 ? i.c.a * _Tint.a : 1;
                return half4(col, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
