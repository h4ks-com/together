// Together: how far away what one sees is (HowFar.hlsl), for the count of what flashes (Town/FlashTest.cs). The game itself never draws with it.
Shader "Hidden/Together/HowFar"
{
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            Name "How far, 1"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment frag
            #define DOTS 1
            #include "HowFar.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "How far, 2"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment frag
            #define DOTS 2
            #include "HowFar.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "How far, 4"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment frag
            #define DOTS 4
            #include "HowFar.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "How far, 8"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment frag
            #define DOTS 8
            #include "HowFar.hlsl"
            ENDHLSL
        }
    }
}
