// B04b (A030) Victoria Falls: one physically placed rainbow. The mesh is a ring of directions 40..42.5 degrees around the
// anti-solar axis, centred on the rendering camera (VfRainbow.cs). It only shows where the view ray passes through spray:
// the path length inside a world box, cut at the scene depth, and nothing closer than _Near metres is painted.
Shader "Sunscar/Rainbow"
{
    Properties
    {
        _MainTex ("Spectral ramp (u 0 inner violet, 1 outer red)", 2D) = "white" {}
        _Peak ("Peak opacity", Range(0, 1)) = 0.35
        _BoxMin ("Spray box min", Vector) = (610, -110, -430, 0)
        _BoxMax ("Spray box max", Vector) = (760, 150, 520, 0)
        _PathFull ("Path for full strength (m)", Float) = 160
        _Near ("No bow closer than (m)", Float) = 60
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+9" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _BoxMin, _BoxMax;
                float _Peak, _PathFull, _Near;
            CBUFFER_END
            struct A { float4 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; half4 c : TEXCOORD0; float2 uv : TEXCOORD1; float3 w : TEXCOORD2; };
            V vert(A i)
            {
                V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.c = i.c; o.uv = i.uv;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 ro = _WorldSpaceCameraPos;
                float3 rd = normalize(i.w - ro);
                float3 sd = sign(rd) * max(abs(rd), 1e-4);
                float3 t0 = (_BoxMin.xyz - ro) / sd, t1 = (_BoxMax.xyz - ro) / sd;
                float3 tn = min(t0, t1), tf = max(t0, t1);
                float tEnter = max(max(tn.x, tn.y), max(tn.z, 0.0)), tExit = min(tf.x, min(tf.y, tf.z));
                float2 suv = i.p.xy / _ScaledScreenParams.xy;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float3 fwd = -UNITY_MATRIX_V[2].xyz;
                float sceneDist = sceneEye / max(0.05, dot(rd, fwd));
                float path = max(0.0, min(tExit, sceneDist) - tEnter);
                half4 ramp = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(clamp(i.uv.x, 0.02, 0.98), 0.5));
                half edge = smoothstep(0.0, 0.4, i.uv.x) * (1.0 - smoothstep(0.62, 1.0, i.uv.x));
                half a = saturate(path / _PathFull) * smoothstep(_Near * 0.6, _Near * 1.4, sceneDist) * edge * ramp.a * _Peak * i.c.a;
                return half4(ramp.rgb * 1.1, saturate(a));
            }
            ENDHLSL
        }
    }
}
