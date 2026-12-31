// Together: the light that stands in the middle of the Hall: brightest where one looks through most of it, gone at its rim.
Shader "Together/OmCore"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-12" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "OmLight.hlsl"
            struct A { float4 p : POSITION; float4 n : NORMAL; half4 c : COLOR; half4 k : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; half3 c : COLOR; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n.xyz); o.c = srgb(i.c.rgb); return o; }
            half4 frag(V i) : SV_Target
            {
                half d = saturate(abs(dot(normalize(i.n), normalize(_WorldSpaceCameraPos - i.ws)))); half a = smoothstep(0.02, 0.95, d); a *= a; half flow = 0.85 + 0.15 * sin(i.ws.y * 0.9 - _OmClock * 0.8 + sin(i.ws.y * 0.31) * 2);
                half night = omNight(); return omVeil(half4(i.c * a * flow * (0.42 + 0.85 * night), a * (0.20 + 0.10 * night)));
            }
            ENDHLSL
        }
    }
}
