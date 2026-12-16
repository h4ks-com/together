// Together: a lighthouse's beam through the night air: added on top, brightest near the lamp, soft at its sides.
// uv.x 0..1 along the beam. _Strength 0 by day.
Shader "Together/Beam"
{
    Properties { _Color ("Colour", Color) = (1, 0.93, 0.72, 1) _Strength ("Strength", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One ZWrite Off Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Strength;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; float3 ws : TEXCOORD1; float u : TEXCOORD2; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.u = i.uv.x; return o; }
            half4 frag(V i) : SV_Target
            {
                half f = saturate(dot(normalize(i.n), normalize(_WorldSpaceCameraPos - i.ws)));
                half a = f * f * pow(saturate(1 - i.u), 1.6) * _Strength;
                return half4(_Color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
}
