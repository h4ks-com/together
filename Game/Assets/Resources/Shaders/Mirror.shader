// Together: a real mirror. Mirrors.cs films the room from behind the glass (the nearest two mirrors in view) and this
// shows that picture where the glass is on screen, with a faint cool tint and a soft sheen toward the edges of view.
Shader "Together/Mirror"
{
    Properties
    {
        _MirrorTex ("Reflection", 2D) = "black" {}
        _Tint ("Tint", Color) = (0.93, 0.96, 0.97, 1)
        _Sheen ("Edge sheen", Range(0, 0.5)) = 0.1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Back

        Pass
        {
            Name "Mirror"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MirrorTex); SAMPLER(sampler_MirrorTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Sheen;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                uv.x = 1.0 - uv.x;      // the picture is filmed un-mirrored from behind the glass; turning it over makes the mirror image
                half3 c = SAMPLE_TEXTURE2D(_MirrorTex, sampler_MirrorTex, uv).rgb * _Tint.rgb;
                half3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half fres = pow(1.0 - saturate(abs(dot(normalize(input.normalWS), v))), 4.0);
                c = lerp(c, half3(0.9, 0.95, 1.0), fres * _Sheen);
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Sheen;
            CBUFFER_END
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Sheen;
            CBUFFER_END
            struct V { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            V vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                V o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                return o;
            }
            half4 frag(V i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
