// B04a (A024/A026/A027) Victoria Falls: one unlit transparent shader for the curtain layers (body, ropes), the green-gold
// lip roll-over, the river foam streaks before the lip and the gorge fog sheets. uv.y runs 0 (lip) .. 1 (foot) and is
// mapped with a power so streaks stretch as they fall; the texture scrolls down in v. Vertex colour: rgb tint, a density.
// uv2.x: 0 = flat vertex colour (the glassy lip), 1 = texture. _Lum 1: single-channel texture, alpha from luminance.
Shader "Sunscar/Falls"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Lit ("Lit", Color) = (1, 1, 1, 1)
        _Shadow ("Shadow (lum mode)", Color) = (0.72, 0.78, 0.8, 1)
        _TileV ("V tiles", Float) = 1
        _Speed ("V speed (tiles/s)", Float) = 0
        _ScrollU ("U speed (tiles/s)", Float) = 0
        _Pow ("V power", Float) = 1
        _Lum ("Alpha from luminance", Float) = 0
        _Cut0 ("Lum cut low", Float) = 0
        _Cut1 ("Lum cut high", Float) = 1
        _Alpha ("Opacity", Range(0, 1)) = 1
        _SoftDist ("Soft depth fade (m, 0 = off)", Float) = 0
        _SunMix ("Sun hue mix", Range(0, 1)) = 0.3
        _StreakTex ("Ribbon texture (alpha)", 2D) = "white" {}
        _Streak ("Ribbon strength", Range(0, 1)) = 0
        _StreakCol ("Ribbon (shadowed water)", Color) = (0.5, 0.6, 0.65, 1)
        _VCol ("Tint by vertex colour", Float) = 0
        _FogMul ("Scene fog amount", Range(0, 1)) = 1
        _EdgeFade ("Fade when seen edge-on (0 = off)", Range(0, 1)) = 0
        _TopFade ("Fade when seen from high above (0 = off)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_StreakTex); SAMPLER(sampler_StreakTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Lit, _Shadow;
                float _TileV, _Speed, _ScrollU, _Pow, _Lum, _Cut0, _Cut1, _Alpha, _SoftDist, _SunMix;
                half4 _StreakCol; float _Streak, _VCol, _FogMul, _EdgeFade, _TopFade;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct V { float4 p : SV_POSITION; half4 c : TEXCOORD0; float4 uv : TEXCOORD1; float fog : TEXCOORD2; float eye : TEXCOORD3; float nv : TEXCOORD4; float up : TEXCOORD5; };
            V vert(A i)
            {
                V o; float3 w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(w);
                o.c = i.c; o.uv = float4(i.uv, i.uv2); o.fog = ComputeFogFactor(o.p.z); o.eye = -TransformWorldToView(w).z;
                o.nv = abs(dot(TransformObjectToWorldNormal(i.n), normalize(_WorldSpaceCameraPos - w)));
                o.up = normalize(_WorldSpaceCameraPos - w).y;   // FIX2: > 0 when the camera looks down on this point
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float vy = abs(_Pow - 1.0) > 0.001 ? pow(saturate(i.uv.y), _Pow) : i.uv.y;
                float2 uv = float2(i.uv.x + _Time.y * _ScrollU, vy * _TileV - _Time.y * _Speed);
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                half3 col; half a;
                if (_Lum > 0.5) { half l = smoothstep(_Cut0, _Cut1, t.r); col = lerp(_Shadow.rgb, _Lit.rgb, l) * i.c.rgb; a = l; }
                else
                {
                    col = t.rgb * _Lit.rgb; a = t.a;
                    if (_Streak > 0.0)
                    {
                        // B04b: break the even white. Wide slow ribbons + narrow fast striations of darker, thinner water.
                        half r1 = SAMPLE_TEXTURE2D(_StreakTex, sampler_StreakTex, float2(i.uv.x * 0.37 + 0.21, vy * _TileV * 0.22 - _Time.y * _Speed * 0.3)).a;
                        half r2 = SAMPLE_TEXTURE2D(_StreakTex, sampler_StreakTex, float2(i.uv.x * 2.9 + 0.63, vy * _TileV * 0.6 - _Time.y * _Speed * 0.8)).a;
                        half rib = smoothstep(0.16, 0.5, r1 * 0.65 + r2 * 0.5);
                        half k = (1.0 - rib) * _Streak;
                        col = lerp(col, _StreakCol.rgb * (0.85 + 0.3 * r2), k);
                        a *= 1.0 - 0.45 * k;
                    }
                    col *= lerp(half3(1, 1, 1), i.c.rgb, _VCol);
                }
                half mixT = saturate(i.uv.z);
                col = lerp(i.c.rgb, col, mixT);
                a = lerp(1.0, a, mixT) * i.c.a * _Alpha;
                Light L = GetMainLight();
                half3 hue = L.color / max(max(L.color.r, L.color.g), max(L.color.b, 1e-3));
                col *= lerp(half3(1, 1, 1), hue, _SunMix);
                if (_EdgeFade > 0.0) a *= smoothstep(0.02, _EdgeFade, i.nv);   // B04b: a flat mist card must vanish before it is seen edge-on
                if (_TopFade > 0.0) a *= 1.0 - _TopFade * smoothstep(0.12, 0.45, i.up);   // FIX2 (A133): plume cards give way to puffs from the air
                if (_SoftDist > 0.0)
                {
                    float2 suv = i.p.xy / _ScaledScreenParams.xy;
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                    a *= saturate((sceneEye - i.eye) / _SoftDist);
                }
                col = lerp(col, MixFog(col, i.fog), _FogMul);
                return half4(col, saturate(a));
            }
            ENDHLSL
        }
    }
}
