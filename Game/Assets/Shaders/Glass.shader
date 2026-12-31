// Together: see-through window glass with a faint tint and soft painted reflection streaks.
Shader "Together/Glass"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.85, 0.95, 1.0, 0.025)
        _Streak ("Streak strength", Range(0, 0.4)) = 0.018
        _Edge ("Edge-on opacity", Range(0, 0.6)) = 0.05
        [Toggle] _Plain ("Plain: no drawn bands of light (the windows of trains, which move)", Float) = 0
        _VertexPaint ("Painted by its points (wings somebody designed)", Float) = 0
        [HDR] _Glow ("Glow (a: how much less see-through it makes it)", Color) = (0, 0, 0, 0)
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
            #include "Assets/Resources/Shaders/Air.hlsl"      // (the rooms, the look on this computer, and the air between here and far away)

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Streak;
                half _Edge;
                half _VertexPaint;
                half _Plain;
                half4 _Glow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : COLOR;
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
                o.color = input.color;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half fres = pow(1.0 - abs(dot(normalize(input.normalWS), v)), 3.0);
                half3 tint = _VertexPaint > 0.5 ? input.color.rgb : _Tint.rgb;
                half3 glow = _Glow.rgb * (_VertexPaint > 0.5 && _VertexPaint < 1.5 ? input.color.rgb : half3(1, 1, 1));
                UNITY_BRANCH if (_TgLook2.y > 0.5)
                {
                    // real glass: almost nothing looking straight through, the sky of the moment mirrored more and more toward the edge
                    half3 n = normalize(input.normalWS); n = dot(n, v) < 0 ? -n : n;
                    half k = 1.0 - saturate(dot(n, v)); half f = 0.04 + 0.96 * k * k * k * k * k;
                    half3 sky = tgSkyMirrored(reflect(-v, n), 0.0h);
                    half ra = saturate(_Tint.a + f);
                    float far = distance(_WorldSpaceCameraPos, input.positionWS); half3 day = tgSkyMirrored(normalize(half3(-v.x, max(-v.y, 0.12), -v.z)), 0.0h) * (_TgRoom.x * lerp(0.0, 0.95, smoothstep(2.2, 5.0, far)) * (1.0 - smoothstep(9.0, 16.0, far)));      // (from across the room a window is a field of light; close to it one looks out)
                    return half4(tgAir((sky * f + tint * _Tint.a + day) / max(ra, 1e-3) + glow, input.positionWS), saturate(ra + _Glow.a));
                }
                if (_Plain > 0.5) return half4(tgAir(tint + glow, input.positionWS), saturate(_Tint.a + fres * _Edge + _Glow.a));
                // two soft diagonal bands, as glass is drawn in animation
                float t = (input.positionWS.x + input.positionWS.z) * 0.9 + input.positionWS.y * 1.4;
                float band = smoothstep(0.42, 0.5, frac(t * 0.35)) * smoothstep(0.62, 0.54, frac(t * 0.35));
                band += 0.5 * smoothstep(0.72, 0.76, frac(t * 0.35)) * smoothstep(0.82, 0.78, frac(t * 0.35));
                half a = _Tint.a + fres * _Edge + band * _Streak;
                half3 c = lerp(tint, half3(1, 1, 1), saturate(band + fres * 0.5));
                return half4(tgAir(c + glow, input.positionWS), saturate(a + _Glow.a));
            }
            ENDHLSL
        }
    }
}
