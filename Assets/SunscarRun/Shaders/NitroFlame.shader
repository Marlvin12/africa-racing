// B01 (A004): nitro exhaust flame on a cone mesh (NitroSystem). Additive, unlit. Two scrolling samples of the generated
// flame noise (G ridged tongues, R soft fBm) cut a ragged tip; colour runs blue-white core -> amber -> orange-red tip,
// and the view-facing term keeps the hot core in the middle and fades the silhouette (no hard cone edge).
Shader "Sunscar/NitroFlame"
{
    Properties
    {
        _Noise ("Flame noise (R fBm, G ridged)", 2D) = "gray" {}
        [HDR] _CoreColor ("Core (blue-white)", Color) = (0.45, 0.68, 1.7, 1)
        [HDR] _MidColor ("Mid (amber)", Color) = (1.8, 0.75, 0.16, 1)
        [HDR] _TipColor ("Tip (orange-red)", Color) = (1.2, 0.22, 0.03, 1)
        _Intensity ("Intensity", Float) = 1.7
        _Scroll ("Scroll speed", Float) = 3.2
        _Boost ("Boost 0..1 (per renderer)", Range(0, 1)) = 1
        _Seed ("Noise offset (per renderer)", Float) = 0
        _CoreMix ("Core cone (per renderer, 1 = stays blue-white)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Flame"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Noise_ST;
                half4 _CoreColor, _MidColor, _TipColor;
                half _Intensity, _Scroll, _Boost, _Seed, _CoreMix;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 viewWS : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                o.uv = i.uv;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.viewWS = GetWorldSpaceViewDir(w);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _Scroll;
                float v = i.uv.y;                                   // 0 at the nozzle, 1 at the tip
                float2 uv1 = float2(i.uv.x + _Seed, v * 0.55 - t);
                float2 uv2 = float2(i.uv.x * 2.0 + 0.37 + _Seed, v * 1.25 - t * 1.6);
                half n = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv1).g * 0.6 + SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv2).r * 0.4;
                half facing = abs(dot(normalize(i.normalWS), normalize(i.viewWS)));   // 1 mid-cone, 0 at the silhouette
                half body = saturate(1.0 - v);
                half cut = saturate((n + 0.62 - v * 1.15) * 3.0);   // ragged, licking tip
                half a = body * cut * smoothstep(0.0, 0.3, facing) * saturate(v * 12.0 + 0.25);
                half3 col = lerp(_CoreColor.rgb, _MidColor.rgb, saturate(v * 3.2));
                col = lerp(col, _TipColor.rgb, saturate(v * 1.7 - 0.45));
                col = lerp(col, _CoreColor.rgb * 1.25 + 0.15, pow(facing, 6.0) * saturate(1.0 - v * 2.6));   // hot blue-white core
                col = lerp(col, _CoreColor.rgb * 1.2 + 0.12, _CoreMix * saturate(1.0 - v * 0.7));
                return half4(col * (a * _Intensity * _Boost), 0);
            }
            ENDHLSL
        }
    }
}
