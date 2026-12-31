// Together: the light of the Bell on the sea above it at night: a moon jelly's four rings, broken up by the waves (World/SeaTown.Market.cs). From
// far away one sees it as a light in the air low over the water (_Stand 1), and as a path of light on the waves towards oneself (_Stand 2).
Shader "Together/SeaGlow"
{
    Properties { _Much ("How much", Float) = 1 _Stand ("0 on the water, 1 over it, 2 towards the eye", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+440" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One Cull Off ZWrite Off Offset -2, -2
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SeaWater.hlsl"
            float _Much, _Stand, _TgWaterTime;
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; };
            V vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.p.xyz); float3 c = TransformObjectToWorld(float3(0, 0, 0)), to = _WorldSpaceCameraPos - c; to.y = 0; float far = max(length(to), 1); to /= far; float3 side = float3(to.z, 0, -to.x);
                if (_Stand > 1.5) o.ws = c + side * i.p.x * 26 + to * lerp(12, clamp(far - 25, 14, 190), i.p.z * 0.5 + 0.5); else if (_Stand > 0.5) o.ws = c + side * i.p.x * 62 + float3(0, (i.p.z * 0.5 + 0.5) * 21, 0);
                o.cs = TransformWorldToHClip(o.ws); o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                if (_Stand > 0.5)
                {
                    float3 c = TransformObjectToWorld(float3(0, 0, 0)); float far = distance(_WorldSpaceCameraPos.xz, c.xz), x = i.uv.x, h = i.uv.y * 0.5 + 0.5; half see = smoothstep(60, 190, far) * _Much;
                    if (_Stand > 1.5) { float k = seaNoise(i.ws.xz * float2(0.30, 0.30) + _TgWaterTime * 0.35) * 0.6 + seaNoise(i.ws.xz * 1.1 - _TgWaterTime * 0.5) * 0.4; return half4((half3(0.03, 0.42, 0.52) + half3(0.42, 0.10, 0.30) * exp(-x * x * 10)) * (exp(-x * x * 4.5) * smoothstep(0.42, 0.72, k) * (1 - h) * (1 - h) * smoothstep(0, 0.06, h) * 0.75 * see), 0); }
                    half air = exp(-x * x * 5.5) * pow(1 - h, 3) * smoothstep(1, 0.75, abs(x)); return half4((half3(0.02, 0.30, 0.38) + half3(0.42, 0.09, 0.29) * exp(-x * x * 20)) * (air * 0.85 * see), 0);
                }
                float t = _TgWaterTime; float2 w = float2(seaNoise(i.ws.xz * 0.55 + t * 0.5), seaNoise(i.ws.zx * 0.62 - t * 0.42)) - 0.5, f = float2(seaNoise(i.ws.xz * 2.1 - t * 0.9), seaNoise(i.ws.zx * 2.4 + t * 0.8)) - 0.5; float2 p = i.uv + w * 0.16 + f * 0.05; float r = length(p);
                float ring = smoothstep(1.0, 0.62, r) * (0.35 + 0.65 * smoothstep(0.25, 0.70, r)), four = 0; [unroll] for (int k = 0; k < 4; k++) { float a = k * 1.5708 + 0.5; float e = length(p - 0.27 * float2(cos(a), sin(a))); four += smoothstep(0.10, 0.0, abs(e - 0.17)); }
                float sparkle = 0.55 + 0.9 * smoothstep(0.55, 0.9, seaNoise(i.ws.xz * 3.3 + t * 0.7)); half3 c = half3(0.03, 0.52, 0.66) * ring * sparkle + half3(0.75, 0.16, 0.52) * saturate(four) * (0.6 + 0.5 * sparkle) + half3(0.01, 0.10, 0.15) * smoothstep(1.0, 0.0, length(i.uv)); return half4(c * _Much * 0.8, 0);
            }
            ENDHLSL
        }
    }
}
