// Together: the street lamps from afar (Town/LampGlows.cs): a soft light at each lamp's head, never smaller than a few dots, and a pool of light on the ground under it.
// Both come in over the meters in which the lamp's own real light goes out, and go with the evening.
Shader "Together/LampGlow"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-19" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "TownLight.hlsl"
            struct A { float4 p : POSITION; float3 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; nointerpolation half2 k : TEXCOORD2; };      // (k: how strong, 1 a pool on the ground)
            V vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.p.xyz); o.uv = i.uv.xy; float3 to = _WorldSpaceCameraPos - o.ws; float far = max(length(to), 1e-3); to /= far; half on = smoothstep(0.02, 0.10, _TgTownLit); bool pool = i.uv.z > 0.5;
                if (pool)
                {
                    on *= smoothstep(27.0, 41.0, far) * (1 - smoothstep(600.0, 1100.0, far)); o.ws += float3(i.uv.x, 0, i.uv.y) * i.uv.z + to * min(0.15 + far * 0.01, 3.0);
                }
                else
                {
                    // as far before the lamp as it is wide, so that its own head does not cut it
                    on *= smoothstep(1.5, 5.0, far) * lerp(0.35, 1, smoothstep(24.0, 42.0, far)) * (1 - smoothstep(2200.0, 3400.0, far)); float reach = max(0.95, far * 0.0050); float ahead = min(reach, far * 0.5);
                    float3 side = normalize(cross(to, float3(0, 1, 0)) + float3(1e-4, 0, 0)), up = cross(side, to); o.ws += to * ahead + (side * i.uv.x + up * i.uv.y) * reach;
                }
                o.k = half2(on, pool ? 1 : 0); o.cs = on > 0.002 ? TransformWorldToHClip(o.ws) : float4(2, 2, 2, 1); return o;
            }
            half4 frag(V i) : SV_Target
            {
                if (_TgProbe > 3.5) return half4(0, _TgProbe > 4.5 ? 0 : 2, 0, 0);
                half r = saturate(1 - length(i.uv)); r = r * r * (3 - 2 * r); half s = i.k.y > 0.5 ? r * 0.42 : r * r * 1.55 + r * 0.16;
                return half4(tgSafe(tgAirOver(_TgTownGlow.rgb * half3(1, 0.82, 0.58) * (s * i.k.x), 0, i.ws)), 0);
            }
            ENDHLSL
        }
    }
}
