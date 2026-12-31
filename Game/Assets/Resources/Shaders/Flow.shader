// Together: water that runs down something small (a wayside shrine's leaf, a basin's lip): clear as glass, threads of light sliding down it, its sides
// lighter toward the edge with the sky in them, what is behind it seen through. _Foam: what stands and churns instead. Further off its threads run together.
Shader "Together/Flow"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.80, 0.94, 0.95, 1)
        _Foam ("Foam (it churns where it is)", Range(0, 1)) = 0
        _Speed ("How fast it falls (m a second)", Float) = 1.5
        _Fine ("How fine its bands are (to the meter)", Float) = 34
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Flow"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Foam;
                float _Speed;
                float _Fine;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; };

            float hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float noise(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1, 0, 0)), f.x), lerp(hash(i + float3(0, 1, 0)), hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0, 0, 1)), hash(i + float3(1, 0, 1)), f.x), lerp(hash(i + float3(0, 1, 1)), hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            Varyings vert(Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i);
                o.ws = TransformObjectToWorld(i.positionOS.xyz); o.n = TransformObjectToWorldNormal(i.normalOS);
                float t = _Time.y;
                // falling: it swells and thins as it goes; foam: it heaves
                float w = _Foam > 0.5 ? sin(o.ws.x * 41.0 + t * 7.0) * sin(o.ws.z * 37.0 - t * 5.3) * 0.0045
                                      : sin((o.ws.y + t * _Speed) * 23.0) * 0.0022 + sin((o.ws.y + t * _Speed * 0.8) * 61.0 + o.ws.x * 30.0) * 0.0011;
                o.ws += o.n * w; o.positionCS = TransformWorldToHClip(o.ws); return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.n), v = normalize(GetWorldSpaceViewDir(i.ws)); float t = _Time.y;
                float3 q = _Foam > 0.5 ? i.ws * 60.0 + float3(t * 2.1, t * 1.3, -t * 1.7) : float3(i.ws.x * _Fine, (i.ws.y + t * _Speed) * _Fine * 0.16, i.ws.z * _Fine);
                float3 dq = fwidth(q); float dots = max(dq.x, max(dq.y, dq.z)); float a = lerp(noise(q), 0.5, smoothstep(0.35, 0.95, dots)) * 0.65 + lerp(noise(q * 2.1 + 7.3), 0.5, smoothstep(0.17, 0.45, dots)) * 0.35, band = lerp(smoothstep(0.48, 0.72, a), 0.42, smoothstep(0.35, 0.95, dots));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws)); half3 light = SampleSH(n) + sun.color * (saturate(dot(n, sun.direction)) * 0.7 + 0.25) * lerp(0.45, 1.0, sun.shadowAttenuation);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint count = GetAdditionalLightsCount(); InputData inputData = (InputData)0; inputData.positionWS = i.ws; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS); inputData.positionCS = i.positionCS;
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, i.ws); light += l.color * l.distanceAttenuation * (saturate(dot(n, l.direction)) * 0.6 + 0.3);
                    LIGHT_LOOP_END
                #endif
                half rim = pow(1.0 - saturate(dot(n, v)), 2.0); half3 h = normalize(sun.direction + v); half spark = smoothstep(0.1, 0.9, pow(saturate(dot(n, h)), 22.0)) * (0.5 + 0.5 * band); half3 sky = SampleSH(half3(reflect(-v, n).x * 0.3, 1, reflect(-v, n).z * 0.3)) * 1.25;
                half3 c = lerp(_BaseColor.rgb * lerp(0.78, 1.0, a), half3(0.97, 1.0, 1.0), saturate(band * (_Foam > 0.5 ? 0.85 : 0.50))) * min(light, 1.5); c = lerp(c, sky, rim * (_Foam > 0.5 ? 0.15 : 0.55)) + sun.color * (spark * 0.28 * sun.shadowAttenuation);
                return half4(c, saturate((_Foam > 0.5 ? 0.86 : 0.42) + band * 0.40 + rim * 0.40 + spark * 0.2));
            }
            ENDHLSL
        }
    }
}
