// B01 (A006): best-lap ghost. Pass 1 writes depth only (SRPDefaultUnlit draws before UniversalForward in URP), so
// pass 2 shades only the nearest surface: no self-overdraw of the clone's inner parts over the road. Low base alpha +
// a Fresnel rim in the same green: reads as a clean hologram outline, not a noisy smear. _BaseColor.a is the fade.
Shader "Sunscar/GhostRim"
{
    Properties
    {
        _BaseColor ("Tint (alpha = fade)", Color) = (0.165, 0.616, 0.561, 0.35)
        [HDR] _RimColor ("Rim", Color) = (0.45, 1.6, 1.25, 1)
        _BaseAlpha ("Base alpha (x tint alpha)", Range(0, 1)) = 0.32
        _RimPower ("Rim power", Range(0.5, 8)) = 2.6
        _RimAlpha ("Rim alpha (x tint alpha)", Range(0, 3)) = 2.4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "GhostDepth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _RimColor; half _BaseAlpha, _RimPower, _RimAlpha;
            CBUFFER_END
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "GhostColor"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _RimColor; half _BaseAlpha, _RimPower, _RimAlpha;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; };
            struct V { float4 p : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; };
            V vert(A i)
            {
                V o; float3 w = TransformObjectToWorld(i.p.xyz);
                o.p = TransformWorldToHClip(w); o.n = TransformObjectToWorldNormal(i.n); o.v = GetWorldSpaceViewDir(w);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half f = 1.0 - saturate(abs(dot(normalize(i.n), normalize(i.v))));
                half rim = pow(f, _RimPower);
                half3 col = lerp(_BaseColor.rgb, _RimColor.rgb, rim);
                half a = saturate(_BaseColor.a * (_BaseAlpha + rim * _RimAlpha));
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
