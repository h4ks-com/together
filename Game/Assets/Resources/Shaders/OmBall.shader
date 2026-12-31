// Together: a ball of water that hangs in the air: clear in the middle, bright toward its skin, a net of light in it. From inside one looks out through it.
Shader "Together/OmBall"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-14" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "OmLight.hlsl"
            struct A { float4 p : POSITION; float4 n : NORMAL; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; half3 c : COLOR; };
            float wob(float3 p) { return sin(p.x * 0.9 + _OmClock * 1.1) * sin(p.y * 1.1 - _OmClock * 0.9) * sin(p.z * 0.8 + _OmClock * 0.7); }
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n.xyz); o.ws += o.n * wob(o.ws) * 0.11; o.cs = TransformWorldToHClip(o.ws); o.c = srgb(i.c.rgb); return o; }
            // light through moving water: thin bright lines that cross and part
            half net(float3 p)
            {
                float t = _OmClock * 0.35; half a = tg_noise(p * 0.55 + float3(t, 0, -t)), b = tg_noise(p * 0.62 + float3(-t, t * 0.7, 3)); half q = abs(a - b); return smoothstep(0.10, 0.0, q);
            }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(i.n); float3 v = normalize(_WorldSpaceCameraPos - i.ws); float3 e = float3(0.35, 0, 0); half3 g = half3(tg_noise(i.ws * 1.3 + e.xyy + _OmClock * 0.4), tg_noise(i.ws * 1.3 + e.yxy + 5), tg_noise(i.ws * 1.3 + e.yyx + 9)) - 0.5; n = normalize(n + g * 0.22);
                if (dot(n, v) < 0) n = -n; half f = 1 - saturate(dot(n, v)), k = f * f; k *= k; half2 reach = omReach(i.ws); half up = n.y * 0.5 + 0.5; half3 deep = lerp(half3(0.030, 0.23, 0.44), half3(0.42, 0.86, 0.88), smoothstep(0.1, 1, up)), air = omSurround(half3(0, 1, 0), reach.y);
                half3 body = deep * air * (0.55 + 0.5 * f) + net(i.ws - v * 1.4) * half3(0.55, 0.95, 0.92) * (0.18 + 0.5 * reach.x) * (_OmLight.rgb * 0.6 + 0.12) + half3(0.05, 0.30, 0.38) * omNight() * (0.5 + f);
                half a = saturate(0.34 + 0.55 * f * f); if (!front) a *= 0.55; half3 r = reflect(-v, n); half3 c = body * a + omMirror(r, reach) * (0.04 + 0.7 * k) + _OmSun.rgb * reach.x * pow(saturate(dot(r, _OmSunDir.xyz)), 220) * 2;
                return omVeil(half4(omAir(c, i.ws), saturate(a + 0.5 * k)));
            }
            ENDHLSL
        }
    }
}
