// Together: clear window glass in the town's houses. Adds what it mirrors and lets the rest through.
Shader "Together/TownPane"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "TownGlass.hlsl"
            struct A { float4 p : POSITION; float4 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n.xyz); return o; }
            half4 frag(V i) : SV_Target
            {
                half3 n = normalize(i.n); float3 v = normalize(_WorldSpaceCameraPos - i.ws); half2 w = half2(tn2(i.ws.xy * 2.3 + i.ws.z * 1.7), tn2(i.ws.zy * 2.1 + 5.0)) - 0.5; n = normalize(n + half3(w.x, w.y, -w.x) * 0.022);      // (old glass is never quite flat)
                half f = townFresnel(n, v); half3 m = townMirror(i.ws, n, v); Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws), i.ws, half4(1, 1, 1, 1)); half3 c = m * f + sun.color * sun.shadowAttenuation * pow(saturate(dot(reflect(-v, n), sun.direction)), 420) * 2.2; half a = saturate(f + 0.05);
                float d = distance(_WorldSpaceCameraPos, i.ws); c = lerp(c, _TgTownFar.rgb * a, (1 - exp(-d * _TgTownHaze)) * (0.9 + _TgLook.w)); return half4(c, a);
            }
            ENDHLSL
        }
    }
}
