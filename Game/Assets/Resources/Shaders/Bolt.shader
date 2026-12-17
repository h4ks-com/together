// Together: electricity. A thin white-hot line with coloured light round it; the band turns its face to whoever looks (as the
// streak's does: the normal is the way it runs, the second uv how far this edge stands from the middle).
Shader "Together/Bolt"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+30" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 along : NORMAL; float2 uv : TEXCOORD0; float2 off : TEXCOORD1; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings vert(Attributes i)
            {
                Varyings o; float3 w = TransformObjectToWorld(i.positionOS.xyz), t = normalize(i.along), side = cross(t, GetCameraPositionWS() - w);
                side = side / max(length(side), 1e-4); o.positionCS = TransformWorldToHClip(w + side * i.off.x); o.uv = i.uv; o.color = i.color; return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float x = abs(i.uv.x * 2 - 1), hot = 1 - smoothstep(0.06, 0.22, x), round_ = pow(saturate(1 - x), 2.2);
                return half4((i.color.rgb * round_ * 1.3 + hot * 1.5) * i.color.a, 0);
            }
            ENDHLSL
        }
    }
}
