// Together: sunlight (or moonlight) coming in at a window. Added on top of the room.
// _Kind 0: a sheet of the shaft through the air (uv.x across 0..1, uv.y along 0..1 from the window; uv1.x its length
//          in metres, uv1.y a seed). Many crossed sheets make one soft shaft from any angle; each fades when seen edge-on.
// _Kind 1: the pool of light where the shaft lands (uv 0..1 over the window's shape; uv1.x = panes across).
// _Kind 2: a mote of dust glinting in the shaft (position = its place, uv = corner -1..1, uv1.x size, uv1.y seed).
// _TgRay: rgb the light's colour, a its strength (0 = none). _TgRayBoost: more in a smoke machine's haze.
Shader "Together/SunRay"
{
    Properties
    {
        [Enum(Sheet,0,Pool,1,Mote,2)] _Kind ("Kind", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "SunRay"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Kind;
            CBUFFER_END
            half4 _TgRay;
            half _TgRayBoost;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 info : TEXCOORD1; float eye : TEXCOORD2; float facing : TEXCOORD3; float3 positionWS : TEXCOORD4; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                o.facing = 1;
                if (_Kind > 1.5)
                {
                    // a mote: drifts a little, and is turned to face the eye
                    float seed = i.uv1.y;
                    ws += float3(sin(_Time.y * 0.21 + seed * 7.0), sin(_Time.y * 0.17 + seed * 3.0) * 0.6, cos(_Time.y * 0.19 + seed * 5.0)) * 0.12;
                    float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                    ws += (right * i.uv.x + up * i.uv.y) * i.uv1.x;
                }
                else if (_Kind < 0.5)
                {
                    float3 n = normalize(TransformObjectToWorldNormal(i.normalOS));
                    float3 v = normalize(_WorldSpaceCameraPos - ws);
                    o.facing = abs(dot(n, v));
                }
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.eye = -TransformWorldToView(ws).z;
                o.uv = i.uv;
                o.info = i.uv1;
                return o;
            }

            float hash(float p) { return frac(sin(p * 127.1) * 43758.5453); }
            float noise1(float p) { float i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f); return lerp(hash(i), hash(i + 1.0), f); }

            half4 frag(Varyings i) : SV_Target
            {
                half3 c = _TgRay.rgb;
                half k = _TgRay.a;
                if (k <= 0.0005) discard;
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float scene = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                if (_Kind < 0.5)
                {
                    float x = i.uv.x, y = i.uv.y, len = max(i.info.x, 0.1), seed = i.info.y;
                    float across = smoothstep(0.0, 0.22, x) * smoothstep(1.0, 0.78, x);
                    float d = y * len;
                    float along = smoothstep(0.0, 0.25, d) * smoothstep(1.0, 0.55, y) * (1.0 / (1.0 + d * 0.16));
                    // streaks down its length, slowly shifting, as light does through dusty air
                    float streak = 0.55 + 0.45 * noise1(x * 9.0 + seed * 13.0 + _Time.y * 0.03);
                    streak *= 0.8 + 0.2 * noise1(x * 31.0 + seed * 5.0 - _Time.y * 0.05);
                    float soft = saturate((scene - i.eye) / 0.5) * saturate((i.eye - 0.25) / 0.8);
                    float face = smoothstep(0.05, 0.6, i.facing);
                    return half4(c * k * _TgRayBoost * across * along * streak * soft * face * 0.2, 1);
                }
                if (_Kind < 1.5)
                {
                    // the window's shape on the floor: soft-edged, with the shadows of its bars
                    float2 p = i.uv;
                    float edge = smoothstep(0.0, 0.1, p.x) * smoothstep(1.0, 0.9, p.x) * smoothstep(0.0, 0.1, p.y) * smoothstep(1.0, 0.9, p.y);
                    float panes = max(i.info.x, 1.0);
                    float bx = abs(frac(p.x * panes) - 0.5) * 2.0;
                    float bars = lerp(1.0, smoothstep(1.0, 0.86, bx), step(1.5, panes));
                    bars *= smoothstep(0.0, 0.05, abs(p.y - 0.5));
                    return half4(c * k * edge * bars * 0.55, 1);
                }
                float r = length(i.uv);
                float seed = i.info.y;
                float tw = 0.35 + 0.65 * pow(saturate(sin(_Time.y * (0.7 + seed) + seed * 40.0) * 0.5 + 0.5), 3.0);
                float dotv = saturate(1.0 - r); dotv *= dotv;
                float soft = saturate((scene - i.eye) / 0.1);
                return half4(c * k * _TgRayBoost * dotv * tw * soft * 2.2, 1);
            }
            ENDHLSL
        }
    }
}
