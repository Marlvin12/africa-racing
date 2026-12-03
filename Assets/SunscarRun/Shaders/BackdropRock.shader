// B03 (A018/A020): far-backdrop mountain rock (Table Mountain, Devil's Peak, Lion's Head, Signal Hill).
// Procedural, world-space: sandstone bedding lines + per-bed value, vertical joints and water streaks on steep faces,
// a maroon Graafwater band, fynbos on gentle slopes and ledges. Vertex colour: r = baked cavity AO, g = baked sun shadow
// (ray-marched over the height function at build time: the mountains are beyond the shadow distance). Scene fog + a
// height haze at the foot push the massif back.
Shader "Sunscar/BackdropRock"
{
    Properties
    {
        _NoiseTex ("Noise (RGBA tileable)", 2D) = "gray" {}
        _RockA ("Rock light", Color) = (0.62, 0.61, 0.58, 1)
        _RockB ("Rock dark", Color) = (0.34, 0.34, 0.36, 1)
        _Warm ("Warm tint", Color) = (0.66, 0.56, 0.44, 1)
        _Band ("Graafwater band", Color) = (0.48, 0.29, 0.27, 1)
        _Veg ("Fynbos", Color) = (0.43, 0.48, 0.31, 1)
        _VegDark ("Fynbos dark", Color) = (0.22, 0.28, 0.18, 1)
        _CliffBase ("Band height (m)", Float) = 390
        _BandH ("Band thickness (m)", Float) = 50
        _BandAmt ("Band amount", Range(0, 1)) = 0.5
        _VegTop ("Fynbos line (m)", Float) = 400
        _VegFade ("Fynbos fade (m)", Float) = 120
        _VegSlope ("Fynbos slope (normal y)", Range(0, 1)) = 0.62
        _Strata ("Beds per metre", Float) = 0.05
        _Tilt ("Bed tilt (m per m of x)", Float) = 0.02
        _Bump ("Bump (m)", Float) = 3.5
        _HazeColor ("Haze", Color) = (0.8, 0.86, 0.96, 1)
        _HazeTop ("Haze top (m)", Float) = 450
        _HazeAmt ("Foot haze", Range(0, 1)) = 0.22
        _Ambient ("Ambient scale", Range(0, 2)) = 1
        _FogMix ("Scene fog share (B05)", Range(0, 1)) = 0.78
        _HeightFog ("Height fog weight (TV-SV: 1 = full-screen pass value)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }   // TV-SV: the height-fog pass skips bit 64 (fogged here)
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "SrHeightFog.hlsl"
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                half4 _RockA, _RockB, _Warm, _Band, _Veg, _VegDark, _HazeColor;
                float _CliffBase, _BandH, _BandAmt, _VegTop, _VegFade, _VegSlope, _Strata, _Tilt, _Bump, _HazeTop, _HazeAmt, _Ambient, _FogMix, _HeightFog;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; half4 c : TEXCOORD2; float fog : TEXCOORD3; };
            V vert(A i)
            {
                V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(i.n); o.c = i.c; o.fog = ComputeFogFactor(o.p.z);
                return o;
            }
            float N(float2 uv, int ch) { half4 t = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv); return ch == 0 ? t.r : ch == 1 ? t.g : ch == 2 ? t.b : t.a; }
            float Hash(float x) { return frac(sin(x * 12.9898) * 43758.5453); }
            half4 frag(V i) : SV_Target
            {
                float3 wp = i.w; float3 n = normalize(i.n);
                float along = wp.x + wp.z * 0.6;
                float n1 = N(wp.xz * 0.0011, 0);
                float n2 = N(float2(along, wp.y * 1.3) * 0.0042, 1);
                float n3 = N(float2(along, wp.y) * 0.021, 3);
                float steep = 1.0 - smoothstep(0.35, 0.72, n.y);

                // bedding: one random value per bed, a dark joint between beds, lines wobble with the noise
                float sy = (wp.y + wp.x * _Tilt) * _Strata + (n1 - 0.5) * 1.3 + (n2 - 0.5) * 0.22;
                sy += 0.33 * sin(sy * 2.1) + 0.21 * sin(sy * 0.63 + 1.7);   // beds of uneven thickness
                float bed = floor(sy), fr = frac(sy);
                float bv = lerp(Hash(bed), Hash(bed + 1.0), smoothstep(0.85, 1.0, fr));
                float fw = fwidth(sy) * 1.5;
                float joint = smoothstep(0.78 - fw, 0.95, fr);
                // vertical joints / water streaks on steep faces
                float crack = N(float2(along * 0.0065, wp.y * 0.0009), 2);
                float streak = N(float2(along * 0.013, wp.y * 0.0016), 1);
                float vj = smoothstep(0.30, 0.10, crack) * steep;

                float rockV = saturate(0.22 + bv * 0.50 + n3 * 0.14 + (n2 - 0.5) * 0.45);
                half3 rock = lerp(_RockB.rgb, _RockA.rgb, rockV);
                rock = lerp(rock, rock * _Warm.rgb * 1.9, saturate(n1 * 0.9 + bv * 0.25 - 0.15));
                rock *= lerp(0.66, 1.06, streak) * (1.0 - joint * 0.30 * steep) * (1.0 - vj * 0.35);
                float gb = saturate(1.0 - abs(wp.y - _CliffBase + (n1 - 0.5) * 60.0) / max(1.0, _BandH));
                rock = lerp(rock, _Band.rgb * (0.8 + 0.4 * n3), gb * _BandAmt);

                // fynbos: gentle slopes and ledges; everything below the fynbos line unless it is very steep
                float low = saturate((_VegTop - wp.y + (n2 - 0.5) * 90.0) / max(1.0, _VegFade));
                float slopeV = smoothstep(_VegSlope - 0.10, _VegSlope + 0.10, n.y + (n3 - 0.5) * 0.22 + low * 0.30);
                float vegM = saturate(slopeV * lerp(0.80, 1.0, low));
                half3 veg = lerp(_VegDark.rgb, _Veg.rgb, saturate(n2 * 1.3 + n3 * 0.5 - 0.35));
                veg = lerp(veg, veg * half3(1.25, 1.12, 0.85), saturate(n1 * 1.4 - 0.5));   // dry restio patches
                half3 alb = lerp(rock, veg, vegM);

                // bump from the same signals (screen-space derivative bump, no tangents needed)
                float h = (n3 * 0.12 + streak * 0.7) * (1.0 - vegM) + n2 * 0.6;   // smooth signals only: ddx/ddy of a sharp joint line dashes in 2x2 blocks
                float3 dpx = ddx(wp), dpy = ddy(wp);
                float dhx = ddx(h), dhy = ddy(h);
                float3 r1 = cross(dpy, n), r2 = cross(n, dpx);
                float det = dot(dpx, r1);
                float3 grad = sign(det) * (dhx * r1 + dhy * r2);
                float3 nb = normalize(abs(det) * n - _Bump * grad);
                n = normalize(lerp(n, nb, 0.85));

                Light L = GetMainLight();
                float ndl = saturate(dot(n, L.direction));
                float sh = lerp(0.12, 1.0, i.c.g);
                half3 amb = SampleSH(n) * _Ambient * lerp(0.45, 1.0, i.c.r);
                half3 col = alb * (L.color * ndl * sh + amb);

                float dist = distance(wp, _WorldSpaceCameraPos);
                float hz = saturate((_HazeTop - wp.y) / max(1.0, _HazeTop)); hz = hz * hz * _HazeAmt * saturate(dist / 1500.0);
                col = lerp(col, MixFog(col, i.fog), _FogMix);   // exp2 scene fog is too heavy at 2-3 km: keep some rock contrast
                col = lerp(col, _HazeColor.rgb, hz);
                col = SrApplyHeightFog(col, wp, _HeightFog);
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
