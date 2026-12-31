// Together: foam lying on the sea behind a ship. Each strip is laid down once and only thins: whole and white where it is new, with pale green water full of air
// under it; then holes open in it, it is lace, threads, and gone. It lies on the water it was made on and moves as slowly as that does.
// uv: across, and how old it is (s). Point color's alpha: how much of it there is.
Shader "Together/ShipFoam"
{
    Properties { _Tint ("Tint", Color) = (0.95, 0.98, 1, 0.9) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-15" "RenderPipeline" = "UniversalPipeline" }
        Blend One OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "TogetherWater.hlsl"
            #include "Air.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END
            struct A { float4 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.positionCS = TransformWorldToHClip(o.ws); o.c = i.c; o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float dots = tgwDot(i.ws.xz), t = _TgWaterTime; half across = 1 - abs(i.uv.x * 2 - 1);
                // (its edge is no line: it frays, more the older it is)
                // (whoever stands on the ship sees all of it run by: what lies crosswise is long and faint, and the streaks go along with her)
                float torn = tgwNoise(i.ws.xz * 0.13) * 0.65 + tgwNoise(float2(i.uv.x * 7, i.uv.y * 0.30)) * 0.35; half soft = smoothstep(0, 0.95, across - (torn - 0.35) * 0.45 * saturate(0.35 + i.uv.y * 0.10));
                half much = saturate(i.c.a * 1.25) * soft, air = much * much * 0.42;
                float2 lace = TgLace(i.ws.xz, t * 0.12, saturate(much * 1.15), 0.85, dots); float streak = tgwNoise(float2(i.uv.x * 11 + 3, i.uv.y * 0.22)) * 0.6 + tgwNoise(float2(i.uv.x * 23 + 9, i.uv.y * 0.35 + 5)) * 0.4; half even = much * (0.55 + 0.45 * smoothstep(0.75 - 0.75 * much, 1.0 - 0.45 * much, streak)); lace = lerp(float2(even, 0.35 + 0.5 * even), lace, 0.12); half f = lace.x * _Tint.a; Light sun = GetMainLight(); half3 lit = SampleSH(half3(0, 1, 0)) + sun.color * (tgCloud(i.ws) * (saturate(sun.direction.y) * 0.55 + 0.10 * saturate(sun.direction.y * 8)));
                half3 under = half3(0.22, 0.62, 0.60) * lit, c = under * air; half a = air; c = lerp(c, _Tint.rgb * lerp(half3(0.70, 0.86, 0.92), 1, lace.y) * lit, f); a = lerp(a, 1, f);
                return half4(tgAirOver(c, a, i.ws), a);
            }
            ENDHLSL
        }
    }
}
