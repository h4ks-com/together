// Together: see-through window glass with a faint tint and soft painted reflection streaks.
Shader "Together/Glass"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.85, 0.95, 1.0, 0.025)
        _Streak ("Streak strength", Range(0, 0.4)) = 0.018
        _Edge ("Edge-on opacity", Range(0, 0.6)) = 0.05
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Glass"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Resources/Shaders/SkyCommon.hlsl"
            half4 _TgLook2;     // the look on this computer (World/Looks.cs): y, real glass mirroring the sky of the moment

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Streak;
                half _Edge;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half fres = pow(1.0 - abs(dot(normalize(input.normalWS), v)), 3.0);
                UNITY_BRANCH if (_TgLook2.y > 0.5)
                {
                    // real glass: almost nothing looking straight through, the sky of the moment mirrored more and more toward the edge
                    half3 n = normalize(input.normalWS); n = dot(n, v) < 0 ? -n : n;
                    half k = 1.0 - saturate(dot(n, v)); half f = 0.04 + 0.96 * k * k * k * k * k;
                    half3 sky = tgSkyMirrored(reflect(-v, n), 0.0h);
                    half ra = saturate(_Tint.a + f);
                    return half4((sky * f + _Tint.rgb * _Tint.a) / max(ra, 1e-3), ra);
                }
                // two soft diagonal bands, as glass is drawn in animation
                float t = (input.positionWS.x + input.positionWS.z) * 0.9 + input.positionWS.y * 1.4;
                float band = smoothstep(0.42, 0.5, frac(t * 0.35)) * smoothstep(0.62, 0.54, frac(t * 0.35));
                band += 0.5 * smoothstep(0.72, 0.76, frac(t * 0.35)) * smoothstep(0.82, 0.78, frac(t * 0.35));
                half a = _Tint.a + fres * _Edge + band * _Streak;
                half3 c = lerp(_Tint.rgb, half3(1, 1, 1), saturate(band + fres * 0.5));
                return half4(c, saturate(a));
            }
            ENDHLSL
        }
    }
}
