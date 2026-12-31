// Together: the sky town's glass: the Hall's clear walls and the rails (a breath of color, what it mirrors, the sun's glint), and the smoked
// sea-colored glass of the lids and windows.
Shader "Together/OmGlass"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-15" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "OmLight.hlsl"
            struct A { float4 p : POSITION; float4 n : NORMAL; half4 c : COLOR; half4 k : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; nointerpolation half kind : TEXCOORD2; half3 c : COLOR; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n.xyz); o.kind = floor(i.k.x * 255 + 0.5); o.c = srgb(i.c.rgb); return o; }
            half4 frag(V i) : SV_Target
            {
                tgOpen(i.ws); half3 n = normalize(i.n); float3 v = normalize(_WorldSpaceCameraPos - i.ws); if (dot(n, v) < 0) n = -n; half f = 1 - saturate(dot(n, v)), k = f * f; k *= k * f; half2 reach = omReach(i.ws); half3 r = reflect(-v, n), m = omMirror(r, reach);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws), i.ws, half4(1, 1, 1, 1)); half3 glint = sun.color * sun.shadowAttenuation * reach.x * pow(saturate(dot(r, _OmSunDir.xyz)), 340) * 2.4; half3 c; half a;
                if (i.kind > 9.5) { half s = 0.10 + 0.75 * k; half3 body = i.c * omSurround(half3(0, 0.6, 0), reach.y); a = saturate(0.60 + s * 0.35); c = body * 0.62 + m * s + glint; }      // (sea-colored)
                else { half s = 0.035 + 0.80 * k; half3 rim = omPearl(f) * smoothstep(0.55, 1, f) * 0.10; a = saturate(s * 0.75 + 0.03); c = m * s + glint + rim * _OmLight.rgb; }
                return omVeil(half4(lerp(c, _OmFar.rgb * a, (1 - exp(-distance(_WorldSpaceCameraPos, i.ws) * 0.0011)) * 0.8), a));
            }
            ENDHLSL
        }
    }
}
