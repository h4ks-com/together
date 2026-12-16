// Together: the island's ground. One picture says how far inside the paving, the cobbles, the sand and the grass strips
// each spot is (so their edges stay crisp however near you stand); each has its own stones or grain.
Shader "Together/TownGround"
{
    Properties { _Ctl ("Where", 2D) = "black" {} _Flag ("Flagstones", 2D) = "grey" {} _Cob ("Cobbles", 2D) = "grey" {} _Area ("Area", Vector) = (0, 0, 1, 1) _Wall ("A quay wall", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "TownLight.hlsl"
            TEXTURE2D(_Ctl); SAMPLER(sampler_Ctl); TEXTURE2D(_Flag); SAMPLER(sampler_Flag); TEXTURE2D(_Cob); SAMPLER(sampler_Cob);
            float4 _Area; float _Wall;
            struct A { float4 p : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half3 stones(half4 m, half3 base, half3 joint, half3 other) { return lerp(lerp(base, joint, m.r * 0.8), other, m.g * 0.5) * m.b * 2.0; }
            half4 frag(V i) : SV_Target
            {
                half3 n = normalize(i.n); float2 p = -i.ws.xz; float3 col;
                if (_Wall > 0.5 && n.y < 0.5)
                {
                    float2 q = float2(dot(i.ws.xz, float2(-n.z, n.x)), i.ws.y);
                    half4 m = SAMPLE_TEXTURE2D(_Cob, sampler_Cob, float2(q.x, q.y * 1.5) / 4.2);
                    col = stones(m, half3(0.70, 0.66, 0.61), half3(0.40, 0.38, 0.38), half3(0.80, 0.75, 0.68));
                    col = lerp(col * half3(0.55, 0.66, 0.52), col, smoothstep(-1.15, -0.65, i.ws.y));      // green where the water wets it
                }
                else
                {
                    float4 d = (SAMPLE_TEXTURE2D(_Ctl, sampler_Ctl, (p - _Area.xy) / (_Area.zw - _Area.xy)) - 0.5) * 16.0;
                    float e = max(length(fwidth(p)) * 0.6, 0.03);
                    float big = tn2(p * 0.021), mid = tn2(p * 0.19), fine = tn2(p * 2.3), blades = tn2(p * 13.0);
                    half3 grass = lerp(half3(0.50, 0.68, 0.40), half3(0.62, 0.74, 0.44), big) * (0.90 + 0.13 * mid + 0.07 * fine) * (0.95 + 0.1 * blades * saturate(1 - e * 4));
                    half3 rock = half3(0.66, 0.61, 0.56) * (0.8 + 0.35 * tn2(p * 0.7 + i.ws.y));
                    col = lerp(rock, grass, smoothstep(0.80, 0.90, n.y + (mid - 0.5) * 0.06));
                    float sd = d.b + (mid - 0.5) * 1.2 + (fine - 0.5) * 0.3;
                    half3 sand = half3(0.93, 0.85, 0.68) * (0.93 + 0.08 * mid + 0.05 * fine + 0.03 * sin(dot(p, float2(1.7, 2.9)) + 3 * mid));
                    sand = lerp(sand * half3(0.70, 0.68, 0.70), sand, smoothstep(-1.1, -0.72, i.ws.y));      // wet by the water
                    col = lerp(col, sand, smoothstep(-0.25 - e, 0.25 + e, sd));
                    col = lerp(col, half3(0.52, 0.62, 0.50) * (0.8 + 0.3 * mid), smoothstep(-2.6, -4.5, i.ws.y));      // the bottom, deeper
                    float c = smoothstep(-e, e, d.g);
                    half3 cob = stones(SAMPLE_TEXTURE2D(_Cob, sampler_Cob, p / 1.9), half3(0.66, 0.62, 0.59), half3(0.40, 0.38, 0.39), half3(0.76, 0.71, 0.65));
                    cob *= lerp(0.80, 1, smoothstep(0.0, 0.5, d.g)); col = lerp(col * lerp(0.86, 1, smoothstep(0, -0.5, d.g)), cob, c);
                    float f = smoothstep(-e, e, d.r);
                    half3 flag = stones(SAMPLE_TEXTURE2D(_Flag, sampler_Flag, p / 3.4), half3(0.87, 0.81, 0.72), half3(0.58, 0.53, 0.46), half3(0.79, 0.72, 0.63));
                    half kerb = smoothstep(0.34 + e, 0.34 - e, d.r); flag = lerp(flag, half3(0.80, 0.76, 0.70) * (0.95 + 0.06 * fine), kerb * 0.9); flag *= lerp(0.78, 1, smoothstep(0.30, 0.40 + e, abs(d.r - 0.34) + 0.3));
                    col = lerp(col * lerp(0.86, 1, smoothstep(0, -0.4, d.r)), flag, f);
                    float g = smoothstep(-e, e, d.a); col = lerp(col, grass * 0.97, g); col *= lerp(1, 0.85, saturate(1 - abs(d.a) / (0.12 + e)) * step(-7.5, d.a));
                }
                half3 light = townLight(i.ws, n, i.cs);
            #if defined(_SCREEN_SPACE_OCCLUSION)
                half ao = smoothstep(0.25, 0.8, SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs))); light *= lerp(half3(0.74, 0.66, 0.84), 1, ao);
            #endif
                return half4(townAir(col * light, i.ws), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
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
            struct V { float4 cs : SV_POSITION; half3 n : TEXCOORD0; };
            V vert(float4 p : POSITION, float3 n : NORMAL) { V o; o.cs = TransformObjectToHClip(p.xyz); o.n = TransformObjectToWorldNormal(n); return o; }
            half4 frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
