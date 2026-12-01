// B08 (A025/A028, VICFALLS_SPEC §3.2): wet, fractured, columnar-jointed Batoka basalt for the gorge walls.
// World-space triplanar `basalt_dark_rock` at two scales (no tile grid), warm brown value per lava bench, vertical joint
// cracks between columns, horizontal flow joints, F10 seep streaks below the benches, moss/fern on ledges and in cracks,
// a green fringe hanging over the rim on the spray side, spray darkening + wet sheen (First Gorge), mist at the foot.
// Shade is lifted warm (the spec's shade #2A2420, never neutral black).
Shader "Sunscar/Basalt"
{
    Properties
    {
        _Albedo ("Basalt albedo", 2D) = "gray" {}
        _Normal ("Basalt normal (GL)", 2D) = "bump" {}
        _Seep ("Seep streaks (F10)", 2D) = "white" {}
        _Noise ("Noise (RGBA tileable)", 2D) = "gray" {}
        _TexMean ("Albedo mean (linear)", Vector) = (0.0157, 0.0121, 0.0091, 0)
        _Sun ("Sunlit rock", Color) = (0.37, 0.29, 0.23, 1)
        _Dark ("Dark rock", Color) = (0.17, 0.14, 0.12, 1)
        _Rust ("Rust / iron stain", Color) = (0.45, 0.27, 0.16, 1)
        _Moss ("Moss", Color) = (0.20, 0.27, 0.10, 1)
        _MossDark ("Moss dark / fern", Color) = (0.08, 0.13, 0.05, 1)
        _MossAmt ("Moss amount", Range(0, 1)) = 0.8
        _Fringe ("Rim fringe amount", Range(0, 1)) = 1
        _Wet ("Wetness (spray)", Range(0, 1)) = 0.8
        _Smooth ("Dry smoothness", Range(0, 1)) = 0.15
        _WetSmooth ("Wet smoothness", Range(0, 1)) = 0.55
        _Tile ("Detail tile (m)", Float) = 3.2
        _Macro ("Macro tile (m)", Float) = 21
        _Joint ("Column width (m)", Float) = 3.4
        _NormalStr ("Normal strength", Range(0, 2)) = 0.9
        _ShadeLift ("Warm shade lift", Color) = (0.055, 0.040, 0.030, 1)
        _Ambient ("Ambient scale", Range(0, 2)) = 1
        _MistColor ("Mist", Color) = (0.78, 0.82, 0.84, 1)
        _MistTop ("Mist starts (m below rim)", Float) = 55
        _MistDepth ("Mist depth (m)", Float) = 45
        _MistAmt ("Mist amount", Range(0, 1)) = 0.6
        _RimY ("Rim height (y)", Float) = -1.2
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Albedo); SAMPLER(sampler_Albedo);
            TEXTURE2D(_Normal); SAMPLER(sampler_Normal);
            TEXTURE2D(_Seep); SAMPLER(sampler_Seep);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Albedo_ST, _Normal_ST, _Seep_ST, _Noise_ST, _TexMean;
                half4 _Sun, _Dark, _Rust, _Moss, _MossDark, _ShadeLift, _MistColor;
                float _MossAmt, _Fringe, _Wet, _Smooth, _WetSmooth, _Tile, _Macro, _Joint, _NormalStr, _Ambient, _MistTop, _MistDepth, _MistAmt, _RimY;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; float3 wn : TEXCOORD1; };   // RW1a: uv1 = the wall's smooth outward normal
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float fog : TEXCOORD2; float3 wn : TEXCOORD3; };
            V vert(A i)
            {
                V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(i.n); o.fog = ComputeFogFactor(o.p.z); o.wn = i.wn;
                return o;
            }
            float Hash(float x) { return frac(sin(x * 12.9898) * 43758.5453); }
            half4 N4(float2 uv) { return SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv); }
            // triplanar: x/z faces use (along, y); the top uses xz
            half3 Tri(TEXTURE2D_PARAM(t, s), float3 wp, float3 bw, float scale)
            {
                half3 a = SAMPLE_TEXTURE2D(t, s, wp.zy / scale).rgb, b = SAMPLE_TEXTURE2D(t, s, wp.xy / scale).rgb, c = SAMPLE_TEXTURE2D(t, s, wp.xz / scale).rgb;
                return a * bw.x + b * bw.z + c * bw.y;
            }
            half4 frag(V i) : SV_Target
            {
                float3 wp = i.w; float3 n0 = normalize(i.n);
                float3 bw = pow(abs(n0), 4.0); bw /= (bw.x + bw.y + bw.z);
                float along = bw.x > bw.z ? wp.z : wp.x;          // horizontal coordinate on the face
                float depth = _RimY - wp.y;                        // metres below the rim
                half4 nz = N4(float2(along, wp.y * 0.6) * 0.011);
                half4 nm = N4(float2(along * 0.0023, wp.y * 0.004));
                // RW1a (A025/A028): the per-bench / per-column value steps and the flat-shaded column facets read as a light/dark
                // checkerboard from 100 m+. Both fade out with distance; continuous tall streak noise carries the variation instead.
                float camD = distance(_WorldSpaceCameraPos, wp);
                float far = saturate((camD - 45.0) / 150.0);
                float cellW = 1.0 - far;
                half4 ns = N4(float2(along * 0.043, wp.y * 0.0031) + 0.37);
                half4 ns2 = N4(float2(along * 0.19, wp.y * 0.012) + 0.71);
                float streakV = (ns.r - 0.5) * 0.55 + (ns2.g - 0.5) * 0.3;

                // ---- rock value: texture at two scales normalised by its mean, one value per lava bench, per column ----
                half3 t1 = Tri(TEXTURE2D_ARGS(_Albedo, sampler_Albedo), wp, bw, _Tile);
                half3 t2 = Tri(TEXTURE2D_ARGS(_Albedo, sampler_Albedo), wp + 17.3, bw, _Macro);
                half l1 = dot(t1, half3(0.33, 0.34, 0.33)) / max(1e-4, dot(_TexMean.xyz, float3(0.33, 0.34, 0.33)));
                half l2 = dot(t2, half3(0.33, 0.34, 0.33)) / max(1e-4, dot(_TexMean.xyz, float3(0.33, 0.34, 0.33)));
                float bed = floor((depth + (nm.r - 0.5) * 9.0) / 29.0);
                float col = floor((along + (nz.g - 0.5) * 1.2) / _Joint);
                float bedV = Hash(bed * 3.7 + 1.3), colV = Hash(col * 1.91 + bed * 7.3);
                float v = saturate(0.31 + 0.30 * saturate(l1 * 0.55) + 0.22 * saturate(l2 * 0.5) + (0.12 * (bedV - 0.5) + 0.14 * (colV - 0.5)) * cellW + streakV * 0.6 + (nm.g - 0.5) * 0.4);
                half3 alb = lerp(_Dark.rgb, _Sun.rgb, v);
                alb = lerp(alb, _Rust.rgb * (0.7 + 0.5 * nz.b), saturate((nm.b - 0.58) * 3.0) * 0.2);      // iron-oxide patches

                // ---- columnar joints (vertical cracks between columns) + flow joints (horizontal, at the benches) ----
                float cu = (along + (nz.g - 0.5) * 1.2) / _Joint;
                float fw = max(fwidth(cu), 1e-4);
                float jv = 1.0 - smoothstep(0.0, 0.05 + fw * 1.5, min(frac(cu), 1.0 - frac(cu)));
                jv *= step(0.4, Hash(col * 5.1 + floor(wp.y / 4.0)));                                       // joints break up, not ruler lines
                float bu = (depth + (nm.r - 0.5) * 9.0) / 29.0;
                float fwb = max(fwidth(bu), 1e-4);
                float jh = 1.0 - smoothstep(0.0, 0.012 + fwb * 1.5, min(frac(bu), 1.0 - frac(bu)));
                float face = 1.0 - smoothstep(0.55, 0.8, n0.y);
                float crack = saturate(max(jv, jh) * face);

                // ---- seep streaks: dark vertical stains running down from the benches and the rim ----
                float2 suv = float2(along / 7.0 + col * 0.37, depth / 31.0 + bedV);
                half seepT = SAMPLE_TEXTURE2D(_Seep, sampler_Seep, suv).r;
                float seep = saturate((1.0 - seepT) * 1.4) * face * saturate(0.35 + nz.a);
                alb *= 1.0 - seep * 0.5;
                // RW1a: pale mineral / lichen streaks running down the face (continuous), so the wall is not one dark value
                float pale = smoothstep(0.60, 0.82, ns2.b) * smoothstep(0.35, 0.6, ns.a) * face;
                alb = lerp(alb, _Sun.rgb * half3(1.45, 1.4, 1.3), pale * 0.45);

                // ---- spray: wet darkening (wetter low down and on the falls side) ----
                float wet = saturate(_Wet * (0.75 + 0.25 * saturate(depth / 60.0)) + seep * 0.4);
                alb *= lerp(1.0, 0.74, wet);

                // ---- moss / ferns: ledges (up-facing), cracks, and a green fringe over the rim (spray side) ----
                float ledge = smoothstep(0.35, 0.7, n0.y + (nz.r - 0.5) * 0.3);
                float ledgeRaw = ledge;
                ledge *= smoothstep(0.30, 0.62, ns2.a * 0.6 + nz.g * 0.6);                    // RW1a: patchy scrub on the shelves, not one painted band
                float inCrack = crack * smoothstep(0.35, 0.65, nz.b) * 0.95;
                inCrack = max(inCrack, face * smoothstep(0.66, 0.8, ns2.r) * smoothstep(0.4, 0.7, nz.a) * 0.7 * _Wet);   // fern / moss pockets on the wet face
                float fringe = _Fringe * saturate(1.0 - (depth - 0.5) / (2.5 + 6.0 * nz.r)) * smoothstep(0.30, 0.55, nz.g + nm.a * 0.3);
                float mossM = saturate(max(max(ledge, inCrack), fringe) * _MossAmt * (0.6 + 0.6 * nz.a));
                half3 moss = lerp(_MossDark.rgb, _Moss.rgb, saturate(nz.r * 1.4 - 0.2));
                alb *= lerp(1.0, 0.62, ledgeRaw);                                           // shelves hold dark scree / soil
                alb = lerp(alb * (1.0 - crack * 0.6), moss, mossM);

                // ---- normal: triplanar map + bump from cracks/columns ----
                half3 na = UnpackNormal(SAMPLE_TEXTURE2D(_Normal, sampler_Normal, wp.zy / _Tile));
                half3 nb2 = UnpackNormal(SAMPLE_TEXTURE2D(_Normal, sampler_Normal, wp.xy / _Tile));
                half3 nc = UnpackNormal(SAMPLE_TEXTURE2D(_Normal, sampler_Normal, wp.xz / _Tile));
                float3 n = n0;
                if (dot(i.wn, i.wn) > 0.2) n = normalize(lerp(n0, normalize(i.wn + float3(0, 0.12, 0)), far * 0.8 * face));   // RW1a: facets melt into one wall far away
                float3 tx = float3(0, na.y, na.x) * bw.x + float3(nb2.x, nb2.y, 0) * bw.z + float3(nc.x, 0, nc.y) * bw.y;
                n = normalize(n + tx * _NormalStr * (1.0 - mossM * 0.5));
                float h = (colV - 0.5) * 0.35 * cellW + seepT * 0.08;   // smooth signals only: a sharp crack in the bump lit up as white lines
                float3 dpx = ddx(wp), dpy = ddy(wp);
                float dhx = ddx(h), dhy = ddy(h);
                float3 r1 = cross(dpy, n), r2 = cross(n, dpx);
                float det = dot(dpx, r1);
                float3 nb = normalize(abs(det) * n - 0.35 * sign(det) * (dhx * r1 + dhy * r2));
                n = normalize(lerp(n, nb, 0.5));

                // ---- light: main light with shadows, warm-lifted ambient, wet sheen ----
                float4 sc = TransformWorldToShadowCoord(wp);
                Light L = GetMainLight(sc);
                float ndl = saturate(dot(n, L.direction));
                float shadow = L.shadowAttenuation;
                half3 amb = SampleSH(n) * _Ambient * half3(1.08, 0.97, 0.86);
                // RW1a: shade was near-black. Sky fill on up/out-facing rock + a warm bounce off the sunlit wall opposite (wrap term).
                float wrapL = saturate(dot(n, L.direction) * 0.5 + 0.5);
                half3 bounce = L.color * half3(0.46, 0.39, 0.33) * 0.10 * (0.5 + 0.5 * wrapL);
                alb = lerp(dot(alb, half3(0.3, 0.59, 0.11)).xxx, alb, lerp(0.5, 1.0, mossM));   // basalt is brown-black, not orange
                half3 c = alb * (L.color * ndl * shadow + amb + bounce) + _ShadeLift.rgb * (1.0 - mossM * 0.5) * (1.0 - ndl * shadow);
                float3 vd = normalize(_WorldSpaceCameraPos - wp);
                float sm = lerp(_Smooth, _WetSmooth, wet) * (1.0 - mossM * 0.7) * (1.0 - crack * 0.5);
                float3 hv = normalize(L.direction + vd);
                float spec = pow(saturate(dot(n, hv)), exp2(2.0 + sm * 9.0)) * sm * sm * 1.2 * (1.0 - crack);
                c += L.color * spec * shadow * ndl;
                float fr = pow(1.0 - saturate(dot(n, vd)), 4.0);
                half3 refl = GlossyEnvironmentReflection(reflect(-vd, n), 1.0 - sm, 1.0);
                c += refl * fr * sm * 0.3 * (1.0 - crack);

                // ---- mist at the foot (First Gorge) ----
                float mist = saturate((depth - _MistTop + (nm.r - 0.5) * 18.0) / max(1.0, _MistDepth)) * _MistAmt;
                c = lerp(c, _MistColor.rgb * (amb * 0.6 + L.color * 0.35), mist);
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert(float4 p : POSITION, float3 nrm : NORMAL) : SV_POSITION
            {
                float3 w = TransformObjectToWorld(p.xyz); float3 nw = TransformObjectToWorldNormal(nrm);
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
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 p : SV_POSITION; float3 n : TEXCOORD0; };
            V vert(float4 p : POSITION, float3 n : NORMAL) { V o; o.p = TransformObjectToHClip(p.xyz); o.n = TransformObjectToWorldNormal(n); return o; }
            half4 frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
