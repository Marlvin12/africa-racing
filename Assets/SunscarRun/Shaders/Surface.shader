// B11 (A071 A075 A076 A008): road tar and wall surfaces. Uses the URP Lit property names (_BaseMap, _BaseColor, _BumpMap,
// _OcclusionMap, _MetallicGlossMap, _DetailAlbedoMap, ...) so HDVisuals.Materials keeps writing the same values and a
// material switched to this shader keeps its HD set. On top of URP-Lit-like shading it adds, all in the one pass:
//   * macro variation: the base map sampled a second time at 1/_MacroMul tiling (ROADS P2.8) + world noise value drift;
//   * tyre wear (roads): darker, smoother rubbered bands either side of the centre line (uv.x = lateral metres from RoadGen)
//     plus the RoadGen wear mask in vertex colour R when a build fills it (ROADS P1.7);
//   * repair patches (rectangles of fresher or older tar with a sealed seam), hairline cracks, oil stains;
//   * walls: vertical rain/dirt streaks and a dirt band toward the foot (world y below _DirtY + _DirtH);
//   * _Triplanar = 1 samples base/normal in world metres (_TriTile) for box-UV walls (the Tex() brick replacement).
Shader "Sunscar/Surface"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal scale", Float) = 1
        _OcclusionMap ("Mask (G = AO)", 2D) = "white" {}
        _OcclusionStrength ("AO strength", Range(0, 1)) = 1
        _MetallicGlossMap ("Mask (A = smoothness)", 2D) = "white" {}
        _Smoothness ("Smoothness", Range(0, 1)) = 0.3
        _UseGlossMap ("Smoothness from mask", Float) = 0
        _DetailAlbedoMap ("Detail albedo", 2D) = "grey" {}
        _DetailNormalMap ("Detail normal", 2D) = "bump" {}
        _DetailAlbedoMapScale ("Detail albedo strength", Range(0, 2)) = 0
        _DetailNormalMapScale ("Detail normal strength", Range(0, 2)) = 0
        _Noise ("Noise (RGBA tileable)", 2D) = "gray" {}
        _Triplanar ("World triplanar base", Float) = 0
        _TriTile ("Triplanar tile (m)", Float) = 2
        _MacroMul ("Macro sample scale", Float) = 20
        _MacroVar ("Macro noise variation", Range(0, 1)) = 0.25
        _MacroTex ("Macro second-sample strength", Range(0, 1)) = 0
        _Wear ("Tyre wear darkening", Range(0, 1)) = 0
        _WearOff ("Wear band offset (m)", Float) = 0.85
        _WearW ("Wear band width (m)", Float) = 0.55
        _Patch ("Repair patches", Range(0, 1)) = 0
        _Crack ("Cracks", Range(0, 1)) = 0
        _Oil ("Oil stains", Range(0, 1)) = 0
        _Streak ("Wall streaks", Range(0, 1)) = 0
        _DirtY ("Dirt base y", Float) = -1000
        _DirtH ("Dirt band height (m)", Float) = 0.5
        _DirtColor ("Dirt colour", Color) = (0.36, 0.27, 0.19, 1)
        _Sat ("Saturation", Range(0, 2)) = 1
        _CellTint ("Per-cell (panel) tint variation", Range(0, 1)) = 0
        _CellSize ("Tint cell size (m)", Float) = 2.6
        _Joint ("Saw-cut slab joints (horizontal faces)", Range(0, 1)) = 0
        _JointSize ("Slab size (m)", Float) = 7
        _Wet ("Damp / grime blotches (horizontal faces)", Range(0, 1)) = 0
        _Canopy ("Canopy clumps from the air (dark-green blobs, horizontal faces)", Range(0, 1)) = 0
        _Khaki ("Large-scale fade to khaki woodland", Range(0, 1)) = 0
        _KhakiColor ("Khaki colour", Color) = (0.42, 0.38, 0.25, 1)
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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_DetailAlbedoMap); SAMPLER(sampler_DetailAlbedoMap);
            TEXTURE2D(_DetailNormalMap); SAMPLER(sampler_DetailNormalMap);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _BumpMap_ST, _OcclusionMap_ST, _MetallicGlossMap_ST, _DetailAlbedoMap_ST, _DetailNormalMap_ST, _Noise_ST;
                half4 _BaseColor, _DirtColor;
                float _BumpScale, _OcclusionStrength, _Smoothness, _UseGlossMap, _DetailAlbedoMapScale, _DetailNormalMapScale;
                float _Triplanar, _TriTile, _MacroMul, _MacroVar, _MacroTex, _Wear, _WearOff, _WearW, _Patch, _Crack, _Oil, _Streak, _DirtY, _DirtH, _Sat, _CellTint, _CellSize, _Joint, _JointSize, _Wet, _Canopy, _Khaki; float4 _KhakiColor;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float4 t : TEXCOORD2; float2 uv : TEXCOORD3; half4 c : TEXCOORD4; float fog : TEXCOORD5; };
            V vert(A i)
            {
                V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(i.n);
                o.t = float4(TransformObjectToWorldDir(i.t.xyz), i.t.w * GetOddNegativeScale());
                o.uv = i.uv; o.c = i.c; o.fog = ComputeFogFactor(o.p.z);
                return o;
            }
            float Hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            half4 frag(V i) : SV_Target
            {
                float3 wp = i.w; float3 n0 = normalize(i.n);
                float3 bw = pow(abs(n0), 4.0); bw /= (bw.x + bw.y + bw.z);
                bool tri = _Triplanar > 0.5;
                float2 uvB = i.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                float along = bw.x > bw.z ? wp.z : wp.x;
                float2 nUV = tri ? float2(along, wp.y) : (abs(n0.y) > 0.7 ? wp.xz : float2(along, wp.y));

                // ---- base albedo (uv or world triplanar) + a second, much larger sample for macro variation ----
                half3 b1, b2, nTs; half4 mask;
                if (tri)
                {
                    float3 q = wp / _TriTile;
                    b1 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, q.zy).rgb * bw.x + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, q.xy).rgb * bw.z + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, q.xz).rgb * bw.y;
                    float3 q2 = q / _MacroMul + 0.37;
                    b2 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, q2.zy).rgb * bw.x + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, q2.xy).rgb * bw.z + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, q2.xz).rgb * bw.y;
                    half3 na = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, q.zy)), nb = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, q.xy)), nc = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, q.xz));
                    float3 tx = float3(0, na.y, na.x) * bw.x + float3(nb.x, nb.y, 0) * bw.z + float3(nc.x, 0, nc.y) * bw.y;
                    nTs = tx * _BumpScale;   // world-space offset in this branch
                    mask = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, q.xz * bw.y + q.zy * bw.x + q.xy * bw.z);
                    mask.g = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, q.xz * bw.y + q.zy * bw.x + q.xy * bw.z).g;
                }
                else
                {
                    b1 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvB).rgb;
                    b2 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvB / _MacroMul + 0.37).rgb;
                    nTs = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvB), _BumpScale);
                    mask = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uvB);
                    mask.g = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uvB).g;
                }
                half l1 = dot(b1, half3(0.3, 0.59, 0.11)), l2 = dot(b2, half3(0.3, 0.59, 0.11));
                half3 alb = b1 * lerp(1.0, clamp(l2 / max(1e-4, l1) * 0.5 + 0.5, 0.6, 1.5), _MacroTex) * _BaseColor.rgb;
                half4 nz = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, nUV / 23.0);
                half4 nm = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, nUV / 97.0 + 0.53);
                alb *= 1.0 + ((nz.r - 0.5) * 0.5 + (nm.g - 0.5) * 0.8) * _MacroVar;
                // RW1b (A083/A075): per-cell (≈ per-panel) value + warm/cool shift, so repeated panels never match
                float2 cellId = floor(wp.xz / max(0.1, _CellSize));
                half ch = frac(sin(dot(cellId, float2(12.9898, 78.233))) * 43758.5453), ch2 = frac(ch * 7.13 + 0.31);
                alb *= lerp(half3(1, 1, 1), (0.8 + 0.32 * ch) * lerp(half3(1.04, 0.98, 0.9), half3(0.95, 0.98, 1.03), ch2), _CellTint);

                // B18b (A075): world-space slab joints + damp/grime blotches on flat faces (no UV tiling, so nothing repeats)
                half flat = smoothstep(0.7, 0.9, n0.y);
                half wetM = 0;
                if (_Joint > 0)
                {
                    float js = max(0.5, _JointSize);
                    float2 jq = wp.xz / float2(js * 1.15, js);
                    float2 row = floor(jq);
                    jq.x += Hash2(float2(row.y, 3.7)) * 0.6;   // joints across rows are staggered, not a grid
                    float2 dm = abs(frac(jq) - 0.5) * float2(js * 1.15, js);   // metres from the slab centre lines
                    float2 dj = float2(js * 1.15, js) * 0.5 - dm;                  // metres to the nearest joint
                    float2 fw = max(fwidth(wp.xz), 1e-4);
                    half2 ln = 1.0 - smoothstep(0.004, 0.004 + fw * 1.5, dj);
                    half fade = saturate(1.0 - max(fw.x, fw.y) * 12.0);           // no moire at distance
                    half j = max(ln.x, ln.y) * fade * (0.7 + 0.6 * nz.g);
                    half slab = Hash2(floor(wp.xz / float2(js * 1.15, js)) + 11.3);
                    alb *= lerp(1.0, (1.0 - j * 0.38) * (0.95 + 0.1 * slab), _Joint * flat);
                }
                if (_Wet > 0)
                {
                    half w1 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, wp.xz / 13.0 + 0.21).a;
                    half w2 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, wp.xz / 3.7 + 0.63).r;
                    wetM = smoothstep(0.58, 0.82, w1 + (w2 - 0.5) * 0.1) * smoothstep(0.35, 0.65, nm.b) * _Wet * flat;
                    half grime = smoothstep(0.62, 0.8, SAMPLE_TEXTURE2D(_Noise, sampler_Noise, wp.xz / 31.0 + 0.11).g) * _Wet * flat;
                    alb *= (1.0 - wetM * 0.2) * (1.0 - grime * 0.12);
                }

                // B18b (A133): VF rim from the air — ragged canopy clumps (two noise scales, soft edges) and a 100 m-scale
                // fade toward khaki woodland, in world space so no patch edge or tile repeats
                if (_Canopy > 0 || _Khaki > 0)
                {
                    float2 rq = float2(wp.x * 0.8 - wp.z * 0.6, wp.x * 0.6 + wp.z * 0.8);   // rotated: no rows along the world axes
                    half c1 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, rq / 53.0 + 0.13).r * 0.6 + SAMPLE_TEXTURE2D(_Noise, sampler_Noise, wp.xz / 29.0 + 0.31).a * 0.4;
                    half c2 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, rq / 13.0 + 0.77).g;
                    half can = smoothstep(0.42, 0.62, c1 * 0.75 + c2 * 0.45 - 0.1) * _Canopy * flat;
                    alb = lerp(alb, alb * half3(0.42, 0.55, 0.36), can);
                    half k1 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, wp.xz / 170.0 + 0.41).b;
                    half kh = smoothstep(0.45, 0.75, k1 + (c2 - 0.5) * 0.25) * _Khaki * (1.0 - can * 0.8);
                    alb = lerp(alb, _KhakiColor.rgb * (0.85 + 0.3 * c2), kh);
                }

                // ---- detail (URP Lit convention: detail uv = base uv x detail ST) ----
                float2 uvD = uvB * _DetailAlbedoMap_ST.xy + _DetailAlbedoMap_ST.zw;
                half dA = SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, uvD).r;
                alb *= lerp(1.0, dA * 2.0, _DetailAlbedoMapScale);
                half3 dN = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, uvD), _DetailNormalMapScale);

                half smooth = _UseGlossMap > 0.5 ? mask.a * _Smoothness : _Smoothness;
                smooth = lerp(smooth, 0.55, wetM);
                half ao = lerp(1.0, mask.g, _OcclusionStrength);

                // ---- road: tyre wear, patches, cracks, oil (uv.x = lateral metres from the centre line, uv.y = metres along) ----
                float lat = i.uv.x, s = i.uv.y;
                half wob = (SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(s / 61.0, 0.3)).r - 0.5) * 1.6;
                float dl = abs(abs(lat - wob) - _WearOff);
                half wear = saturate(max(exp(-dl * dl / (2.0 * _WearW * _WearW)) * (0.75 + 0.5 * nz.b), i.c.r)) * _Wear;
                alb *= 1.0 - wear * 0.32;
                smooth = lerp(smooth, saturate(smooth + 0.12), wear);

                float2 cell = floor(float2(lat / 3.1 + 7.0, s / 7.3));
                float h = Hash2(cell);
                float2 f = frac(float2(lat / 3.1 + 7.0, s / 7.3));
                float2 ext = float2(0.15 + 0.3 * Hash2(cell + 3.1), 0.1 + 0.35 * Hash2(cell + 5.7));
                float2 dd = abs(f - 0.5) - ext;
                // FIX-OOB (owner 18:09): patches read as subtle repairs, not black squares — soft noisy edge,
                // ±8-10 % value (was 0.72 / 1.18 on a hard step) and a faint seam (was 45 % dark).
                half edgeN = (SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(lat, s) / 1.3 + 0.37).r - 0.5) * 0.05;
                half pd = max(dd.x, dd.y) + edgeN;
                half isPatch = step(h, _Patch * 0.22);
                half inPatch = isPatch * (1.0 - smoothstep(-0.03, 0.0, pd));
                half seam = isPatch * (1.0 - smoothstep(0.0, 0.03, abs(pd)));
                alb *= lerp(1.0, Hash2(cell + 9.2) > 0.5 ? 0.9 : 1.08, inPatch);
                alb *= 1.0 - seam * 0.12;

                half cr = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(lat, s) / 5.7 + 0.17).g;
                half cw = max(fwidth(cr), 1e-3);
                half crack = (1.0 - smoothstep(0.0, cw * 1.6 + 0.004, abs(cr - 0.5))) * smoothstep(0.55, 0.75, nm.b) * _Crack;
                alb *= 1.0 - crack * 0.6;

                half oilN = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(lat, s) / 4.3 + 0.71).a;
                half oil = smoothstep(0.68, 0.78, oilN) * smoothstep(0.5, 0.7, nm.r) * (1.0 - smoothstep(0.8, 2.2, abs(lat))) * _Oil;
                alb *= 1.0 - oil * 0.45;
                smooth = lerp(smooth, 0.55, oil);

                // ---- walls: vertical streaks + dirt toward the foot ----
                half st = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(along / 2.3, wp.y / 19.0)).b;
                half face = 1.0 - smoothstep(0.5, 0.8, abs(n0.y));
                alb *= 1.0 - saturate((st - 0.55) * 3.0) * 0.35 * _Streak * face;
                half foot = 1.0 - smoothstep(0.0, _DirtH * (0.7 + 0.6 * nz.g), wp.y - _DirtY);
                alb = lerp(alb, _DirtColor.rgb * (0.8 + 0.4 * nz.r), foot * 0.65 * face);

                half lum = dot(alb, half3(0.3, 0.59, 0.11));
                alb = max(0, lerp(lum.xxx, alb, _Sat));

                // ---- normal ----
                float3 n;
                if (tri) n = normalize(n0 + nTs);
                else
                {
                    float3 t = normalize(i.t.xyz); float3 bt = cross(n0, t) * i.t.w;
                    half3 nt = normalize(half3(nTs.xy + dN.xy, nTs.z));
                    n = normalize(t * nt.x + bt * nt.y + n0 * nt.z);
                }
                n = normalize(lerp(n, n0, saturate(inPatch * 0.12 + oil * 0.6)));

                // ---- light (URP Lit-like: Lambert + Blinn spec + SH + reflection) ----
                float4 sc = TransformWorldToShadowCoord(wp);
                Light L = GetMainLight(sc);
                float ndl = saturate(dot(n, L.direction));
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor aof = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.p));
                    ao = min(ao, aof.indirectAmbientOcclusion);
                #endif
                half3 amb = SampleSH(n) * ao;
                half3 c = alb * (L.color * ndl * L.shadowAttenuation + amb);
                float3 vd = normalize(_WorldSpaceCameraPos - wp);
                float3 hv = normalize(L.direction + vd);
                c += L.color * pow(saturate(dot(n, hv)), exp2(2.0 + smooth * 9.0)) * smooth * smooth * 0.9 * L.shadowAttenuation * ndl;
                float fr = pow(1.0 - saturate(dot(n, vd)), 5.0) * 0.96 + 0.04;
                c += GlossyEnvironmentReflection(reflect(-vd, n), 1.0 - smooth, ao) * fr * smooth * smooth;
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
