// Together: a tree, bush or rock of the big land close by (World/Forest.cs), drawn many at a time. Painted by its corners;
// colour.a 255: something glowing. uv.x: 1 a leaf or petal (it flutters, light comes through it, no ink lines round it),
// 0 bark or stone; uv.y: how far up the whole thing a corner is, 0 to 1.
Shader "Together/Flora"
{
    Properties { [HideInInspector] _Dummy ("", Float) = 0 }
    HLSLINCLUDE
    #pragma multi_compile_instancing
    ENDHLSL
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "TownLight.hlsl"
            #include "Flora.hlsl"
            float _Sway; half4 _Lit;      // (_Lit: a little light of its own: the pointer is on it)
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; half2 uv : TEXCOORD2; half4 c : COLOR; nointerpolation half2 band : TEXCOORD3; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); float3 foot = TransformObjectToWorld(float3(0, 0, 0)); o.ws = TransformObjectToWorld(i.p.xyz);
                o.ws += tgWind(o.ws, i.uv.y * i.uv.y * _Sway, i.uv.x * 0.022 * step(0.0001, _Sway), frac(foot.x * 0.13 + foot.z * 0.17));
                o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; o.c = half4(srgb(i.c.rgb), i.c.a);
                float d = distance(foot, _TgFloraEye); o.band = half2(saturate((d - _Band.x) / max(_Band.y - _Band.x, 0.01)), saturate((d - _Band.z) / max(_Band.w - _Band.z, 0.01))); return o;
            }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float dz = tgDither(i.cs.xy); if (dz >= i.band.x && i.band.x < 0.999 || dz < i.band.y) discard;
                half3 n = normalize(i.n); if (!front && i.uv.x < 0.5) n = -n; half paint = lerp(townBrush(i.ws, 2.2, 0.07), 1.0, _TgCel.w);
                half3 light = townLight(i.ws, n, i.cs); half3 c = i.c.rgb * paint * light;
                // the sun through a leaf, seen against it
                if (i.uv.x > 0.5) { Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws), i.ws, half4(1, 1, 1, 1)); half3 v = normalize(i.ws - _WorldSpaceCameraPos); half t = pow(saturate(dot(v, sun.direction) * 0.75 + 0.25), 3); c += i.c.rgb * half3(1.05, 1.1, 0.6) * sun.color * (t * 0.42 * sun.shadowAttenuation); }
                if (i.c.a * 255.0 > 250.0) c += i.c.rgb * max(_TgTownGlow.rgb, 0.8) * 1.6;
                return half4(townAir(c + _Lit.rgb, i.ws), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "TownShadow.hlsl"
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
            #include "Flora.hlsl"
            float _Sway;
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; half3 n : TEXCOORD0; half leaf : TEXCOORD1; nointerpolation half2 band : TEXCOORD2; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); float3 foot = TransformObjectToWorld(float3(0, 0, 0)), ws = TransformObjectToWorld(i.p.xyz);
                ws += tgWind(ws, i.uv.y * i.uv.y * _Sway, 0, frac(foot.x * 0.13 + foot.z * 0.17)); o.cs = TransformWorldToHClip(ws); o.n = TransformObjectToWorldNormal(i.n); o.leaf = i.uv.x;
                float d = distance(foot, _TgFloraEye); o.band = half2(saturate((d - _Band.x) / max(_Band.y - _Band.x, 0.01)), saturate((d - _Band.z) / max(_Band.w - _Band.z, 0.01))); return o;
            }
            half4 frag(V i) : SV_Target { clip(0.5 - i.leaf); clip(i.band.x - 0.999); clip(0.001 - i.band.y); return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
