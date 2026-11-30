// B05 (A033): Harare CBD towers. One mesh per skyline layer; every facade samples one cell of the F8 facade atlas
// (4 x 4 cells of 256 px: RGB = wall/frame/glass colour, A = glass mask), tiled per bay and floor.
// uv0 = (bays across, floors up), uv1 = atlas cell (column, row from the top); uv1.x < 0 = plain surface (roofs, plant,
// masts, crowns) in the vertex colour. Vertex colour rgb = the tower's wall tint, a = glass darkness.
// Far skyline: no shadows, no probes; scene fog + a distance haze push the layers apart.
Shader "Sunscar/CbdFacade"
{
    Properties
    {
        _Atlas ("Facade atlas", 2D) = "white" {}
        _GlassSky ("Glass sky reflection", Color) = (0.62, 0.72, 0.82, 1)
        _HazeColor ("Haze", Color) = (0.8, 0.84, 0.84, 1)
        _HazeStart ("Haze start (m)", Float) = 300
        _HazeEnd ("Haze end (m)", Float) = 1600
        _HazeMax ("Haze max", Range(0, 1)) = 0.55
        _FogMix ("Scene fog share", Range(0, 1)) = 0.7
        _Ambient ("Ambient scale", Range(0, 2)) = 1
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Atlas); SAMPLER(sampler_Atlas);
            CBUFFER_START(UnityPerMaterial)
                float4 _Atlas_ST;
                half4 _GlassSky, _HazeColor;
                float _HazeStart, _HazeEnd, _HazeMax, _FogMix, _Ambient;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; float2 uv : TEXCOORD0; float2 cell : TEXCOORD1; };
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; half4 c : TEXCOORD2; float2 uv : TEXCOORD3; float2 cell : TEXCOORD4; float fog : TEXCOORD5; };
            V vert(A i)
            {
                V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(i.n); o.c = i.c; o.uv = i.uv; o.cell = i.cell; o.fog = ComputeFogFactor(o.p.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 vdir = normalize(_WorldSpaceCameraPos - i.w);
                half3 alb; float glass = 0;
                if (i.cell.x < -0.5)
                {
                    alb = i.c.rgb;
                }
                else
                {
                    float2 f = frac(i.uv);
                    float2 auv = float2((i.cell.x + f.x) * 0.25, 1.0 - (i.cell.y + 1.0 - f.y) * 0.25);
                    float2 g = i.uv * 0.25;
                    half4 t = SAMPLE_TEXTURE2D_GRAD(_Atlas, sampler_Atlas, auv, ddx(g), ddy(g));
                    glass = t.a;
                    // per-floor / per-bay variation: blinds and lit offices break the grid
                    float2 id = floor(i.uv);
                    float h = frac(sin(dot(id + i.cell * 7.0, float2(12.9898, 78.233))) * 43758.5453);
                    half3 wall = t.rgb * i.c.rgb * 0.9;   // plaster / precast, not paper white
                    half3 gl = t.rgb * lerp(0.55, 1.05, h) * (1.0 - i.c.a * 0.5);
                    alb = lerp(wall, gl, glass);
                }
                Light L = GetMainLight();
                float ndl = saturate(dot(n, L.direction));
                half3 amb = SampleSH(n) * _Ambient;
                half3 col = alb * (L.color * ndl + amb);
                // glass: sky reflection by fresnel (towers read as glass against the haze, not as flat paint)
                float fr = pow(1.0 - saturate(dot(n, vdir)), 3.0) * 0.6 + 0.12;
                col = lerp(col, _GlassSky.rgb * (0.65 + 0.35 * saturate(n.y + 0.5)), glass * fr);
                float3 hv = normalize(L.direction + vdir);
                col += glass * L.color * pow(saturate(dot(n, hv)), 64.0) * 0.6;

                float dist = distance(i.w, _WorldSpaceCameraPos);
                col = lerp(col, MixFog(col, i.fog), _FogMix);
                float hz = saturate((dist - _HazeStart) / max(1.0, _HazeEnd - _HazeStart)) * _HazeMax;
                hz *= lerp(1.0, 0.75, saturate(i.w.y / 140.0));   // dust sits low: tower tops stand out of it
                col = lerp(col, _HazeColor.rgb, hz);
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
