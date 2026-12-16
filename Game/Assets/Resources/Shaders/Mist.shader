// Together: inside a cloud. What is near stays; what is further off is lost in white.
Shader "Together/Mist"
{
    Properties { _Color ("Colour", Color) = (1, 1, 1, 0) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+400" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Mist"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            half4 _Color;
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(float4 p : POSITION) { Varyings o; o.positionCS = float4(p.xy, UNITY_NEAR_CLIP_VALUE, 1); return o; }
            half4 frag(Varyings i) : SV_Target
            {
                float d = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams);
                return half4(_Color.rgb, _Color.a * (1 - exp(-d / 16.0)) * 0.97);
            }
            ENDHLSL
        }
    }
}
