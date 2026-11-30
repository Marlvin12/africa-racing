// B03 (A019): Table Mountain's tablecloth. An orographic cloud sheet draped over the plateau and pouring down the north
// face: stacked soft shells (one mesh, inner to outer), density eroded by two noise layers that scroll along v (the pour
// direction), soft silhouettes from a view-angle fade. Vertex colour: a = base density (spill / end / back fades),
// r = height in the cloud (0 underside, 1 top). uv = (along the mountain, along the flow) in km; uv2.x = shell 0..1.
Shader "Sunscar/Tablecloth"
{
    Properties
    {
        _NoiseTex ("Noise (RGBA tileable)", 2D) = "gray" {}
        _Lit ("Sunlit", Color) = (1, 1, 1, 1)
        _Shade ("Shade", Color) = (0.62, 0.68, 0.78, 1)
        _Scale1 ("Billow scale", Float) = 3.6
        _Scale2 ("Wisp scale", Float) = 11
        _Speed ("Flow speed (uv/s)", Float) = 0.02
        _Erode ("Erosion", Range(0, 2)) = 1.15
        _Soft ("Edge softness", Range(0.02, 1.5)) = 0.6
        _Alpha ("Opacity", Range(0, 1)) = 0.95
        _Rim ("Silhouette fade", Range(0, 4)) = 1.6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                half4 _Lit, _Shade;
                float _Scale1, _Scale2, _Speed, _Erode, _Soft, _Alpha, _Rim;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; half4 c : TEXCOORD2; float4 uv : TEXCOORD3; float fog : TEXCOORD4; };
            V vert(A i)
            {
                V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(i.n); o.c = i.c; o.uv = float4(i.uv, i.uv2); o.fog = ComputeFogFactor(o.p.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float t = _Time.y * _Speed, s = i.uv.z;
                float2 uv = i.uv.xy;
                float n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv * _Scale1 + float2(s * 0.37 + t * 0.15, -t)).r;
                float n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv * _Scale2 + float2(s * 0.61 - t * 0.4, -t * 2.3)).g;
                float n3 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv * _Scale2 * 3.1 + float2(t * 0.7, -t * 4.0)).a;
                float nz = n1 * 0.55 + n2 * 0.32 + n3 * 0.13;
                float dens = i.c.a * (1.0 + _Erode * 0.6) + saturate(i.c.r - 0.45) * i.c.a * 0.9 - (1.0 - nz) * _Erode * lerp(0.45, 0.8, s);   // the crest of the roll stays solid
                float a = smoothstep(0.0, _Soft, dens);
                float3 n = normalize(i.n); float3 v = normalize(_WorldSpaceCameraPos - i.w);
                float facing = abs(dot(n, v));
                a *= saturate(pow(facing, 0.8) * _Rim);
                Light L = GetMainLight();
                float lit = saturate(dot(n, L.direction) * 0.55 + 0.45);
                lit = saturate(lit * 0.55 + i.c.r * 0.40 + (nz - 0.5) * 0.8 - 0.08);
                half3 col = lerp(_Shade.rgb, _Lit.rgb, smoothstep(0.05, 0.95, lit)) * lerp(half3(1, 1, 1), L.color, 0.25);
                col *= 0.92 + 0.16 * n2;
                col = lerp(col, MixFog(col, i.fog), 0.6);
                return half4(col, saturate(a * _Alpha));
            }
            ENDHLSL
        }
    }
}
