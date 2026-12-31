// Together: plankton, a soft point of light each (World/SeaTown.Life.cs). In the town's water it is dimmed by what lies between.
Shader "Together/SeaSpeck"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+465" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SeaWater.hlsl"
            struct A { float4 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; half w : TEXCOORD1; };
            V vert(A i) { V o; float3 ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(ws); o.c = i.c; o.uv = i.uv * 2 - 1; float d = distance(ws, _WorldSpaceCameraPos); o.w = lerp(exp(-d * 0.10), 1 - seaThick(d), _TgSea.x) * smoothstep(0.25, 0.9, d); return o; }
            half4 frag(V i) : SV_Target { half r = length(i.uv); half g = smoothstep(1, 0.15, r); return half4(i.c.rgb * i.c.rgb * (g * g * 2.6 * i.c.a * i.w), 0); }
            ENDHLSL
        }
    }
}
