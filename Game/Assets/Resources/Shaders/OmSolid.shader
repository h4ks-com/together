// Together: the sky town. Every corner says what it is made of (World/SkyTown.cs has the list): cloth and paint, mother of pearl,
// gold, things that shine, rooms, awnings, a lawn, a brook, leaves.
Shader "Together/OmSolid"
{
    Properties { _InkRef ("64: no ink on it", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "OmLight.hlsl"
        struct A { float4 p : POSITION; float4 n : NORMAL; half4 c : COLOR; half4 k : TEXCOORD0; };
        // grass and leaves move a little in the air that always moves here
        float3 sway(float3 ws, half kind, half tip) { if (kind > 7.5 && kind < 8.5) { float a = _OmClock * 1.7 + ws.x * 0.6 + ws.z * 0.43; ws.xz += float2(sin(a), cos(a * 0.83 + 1)) * 0.045 * tip * tip; } return ws; }
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            Stencil { Ref [_InkRef] WriteMask 64 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; half ao : TEXCOORD2; nointerpolation half2 k : TEXCOORD3; half3 c : COLOR; };
            V vert(A i) { V o; half kind = floor(i.k.x * 255 + 0.5); o.ws = sway(TransformObjectToWorld(i.p.xyz), kind, i.c.a); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n.xyz); o.ao = i.c.a; o.k = half2(kind, i.k.y); o.c = srgb(i.c.rgb); return o; }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                tgOpen(i.ws); half3 n = normalize(i.n) * (front ? 1 : -1); float3 v = normalize(_WorldSpaceCameraPos - i.ws); int kind = (int)(i.k.x + 0.5); half par = i.k.y, ao = i.ao, night = omNight(); half3 base = i.c, glow = 0; half gloss = par;
                if (kind == 8) { ao = lerp(0.72, 1, ao); if (n.y < 0) n = -n; n = normalize(n + half3(0, 0.9, 0)); }
                half2 reach = omReach(i.ws); half f = saturate(1 - dot(n, v));
                if (kind == 6)
                {
                    // the lawn: broad soft patches, a little of everything, mown by nobody
                    float2 q = i.ws.xz; half a = tn2(q * 0.16), b = tn2(q * 0.55 + 7), c = tn2(q * 2.7 + 3); base = lerp(half3(0.235, 0.52, 0.145), half3(0.62, 0.78, 0.30), saturate(a * 0.55 + b * 0.45)); base *= 0.86 + 0.26 * c; base = lerp(base, half3(0.80, 0.86, 0.50), smoothstep(0.72, 0.95, b) * 0.35); gloss = 0.02;
                }
                if (kind == 7)
                {
                    float2 q = i.ws.xz; float t = _OmClock * 0.55; half2 w = half2(tn2(q * 3.1 + float2(t * 1.7, t)), tn2(q * 3.3 + float2(-t, t * 1.4) + 9)) - 0.5; n = normalize(n + half3(w.x, 0, w.y) * 0.55); f = saturate(1 - dot(n, v)); gloss = 1; base = lerp(half3(0.20, 0.58, 0.64), half3(0.40, 0.80, 0.82), tn2(q * 1.3 + t * 0.4));
                }
                if (kind == 1) base *= omPearl(saturate(f * 1.15));
                if (kind == 4) { half a = tn2(i.ws.xy * 0.9 + i.ws.z * 0.6), b = tn2(float2(i.ws.x + i.ws.z, i.ws.y * 2.2) * 3.4 + 5), c = tn2(float2(i.ws.z - i.ws.x * 0.4, i.ws.y) * 11); base *= 0.87 + 0.13 * a + 0.09 * b + 0.05 * c; }      // (felted by hand: thicker here, thinner there)
                half3 sun, light = omLit(i.ws, n, i.cs, reach, sun);
                if (kind == 5 || kind == 8) { half3 s2; light = light * 0.62 + omLit(i.ws, -n, i.cs, reach, s2) * 0.46; }      // (thin: light comes through)
            #if defined(_SCREEN_SPACE_OCCLUSION)
                half so = smoothstep(0.25, 0.8, SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs))); light *= lerp(lookShadeTint(half3(0.78, 0.70, 0.86)), 1, so);
            #endif
                light *= lerp(lookShadeTint(half3(0.40, 0.35, 0.52)), 1, saturate(ao * 1.12));
                half3 c = base * light;
                if (kind == 1 || kind == 0 || kind == 7)
                {
                    half k = f * f; k *= k * f; half3 r = reflect(-v, n); half3 m = omMirror(r, reach); half much = (kind == 1 ? 0.05 + 0.55 * k : kind == 7 ? 0.10 + 0.85 * k : gloss * (0.03 + 0.4 * k)) * lerp(0.55, 1, ao); c = c * (1 - much * 0.6) + m * much;
                    half3 h = normalize(_OmSunDir.xyz + v); c += sun * pow(saturate(dot(n, h)), lerp(18, 130, gloss)) * gloss * gloss * 0.7;
                    if (kind == 1) c += base * (0.035 + 0.05 * night);      // (light goes in under its skin and comes out again)
                }
                else if (kind == 2)
                {
                    half3 r = reflect(-v, n), h = normalize(_OmSunDir.xyz + v); c = base * (light * 0.42 + omMirror(r, reach) * 0.85 + 0.12) + sun * base * pow(saturate(dot(n, h)), 40) * 1.6 + base * half3(1, 0.86, 0.55) * night * 0.10;
                }
                else if (kind == 3) c = base * base * 0.25 + base * (0.75 + par * (0.75 + 0.95 * night));
                else if (kind == 4) c = c * 0.62 + base * half3(1.0, 0.72, 0.42) * par * (0.42 + 0.55 * night) * lerp(0.55, 1, ao);
                else if (kind == 5) c += base * (0.06 + 0.16 * night);
                return half4(omAir(c, i.ws), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vertS
            #pragma fragment fragS
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 vertS(A i) : SV_POSITION
            {
                float3 ws = sway(TransformObjectToWorld(i.p.xyz), floor(i.k.x * 255 + 0.5), i.c.a), n = TransformObjectToWorldNormal(i.n.xyz);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 d = normalize(_LightPosition - ws);
            #else
                float3 d = _LightDirection;
            #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, d)));
            }
            half4 fragS(float4 p : SV_POSITION) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vertD
            #pragma fragment fragD
            struct D { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; };
            D vertD(A i) { D o; o.ws = sway(TransformObjectToWorld(i.p.xyz), floor(i.k.x * 255 + 0.5), i.c.a); o.cs = TransformWorldToHClip(o.ws); return o; }
            half fragD(D i) : SV_Target { tgOpen(i.ws); return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vertN
            #pragma fragment fragN
            struct N { float4 cs : SV_POSITION; half3 n : TEXCOORD0; float3 ws : TEXCOORD1; };
            N vertN(A i) { N o; o.ws = sway(TransformObjectToWorld(i.p.xyz), floor(i.k.x * 255 + 0.5), i.c.a); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n.xyz); return o; }
            half4 fragN(N i, bool front : SV_IsFrontFace) : SV_Target { tgOpen(i.ws); return half4(normalize(i.n) * (front ? 1 : -1), 0); }
            ENDHLSL
        }
    }
}
