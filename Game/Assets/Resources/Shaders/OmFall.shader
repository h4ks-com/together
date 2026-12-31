// Together: the brook that runs over the garden's edge: threads of water that thin out and are mist before they are anywhere.
Shader "Together/OmFall"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "OmLight.hlsl"
            struct A { float4 p : POSITION; float4 n : NORMAL; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half4 c : COLOR; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.ws.x += sin(o.ws.y * 0.21 + _OmClock * 0.9) * 0.35 * (1 - i.c.a); o.cs = TransformWorldToHClip(o.ws); o.c = half4(srgb(i.c.rgb), i.c.a); return o; }
            half4 frag(V i) : SV_Target
            {
                float y = i.ws.y + _OmClock * 7.5; half s = tn2(float2(i.ws.x * 5.5 + i.ws.z * 4.7, y * 0.8)) * 0.6 + tn2(float2(i.ws.x * 13 - i.ws.z * 11, y * 1.9)) * 0.4; half2 reach = omReach(i.ws); half a = saturate(i.c.a * (0.25 + 1.25 * s * s)) * 0.85;
                half3 c = i.c.rgb * (omSurround(half3(0, 1, 0), reach.y) * 0.95 + _OmSun.rgb * reach.x * 0.25) + 0.03; return omVeil(half4(c * a, a));
            }
            ENDHLSL
        }
    }
}
