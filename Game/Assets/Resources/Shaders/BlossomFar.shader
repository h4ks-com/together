// Together: a drift of flowers from far off (World/Vistas.Drifts.cs): a soft cloth of its colors over the ground, painted in dabs as a brush would, that comes in
// where the single flowers go. Between its dabs, and out to its edge, it is the very meadow it lies on (GrassFar.hlsl), in the same light at every hour. The dabs melt into one another before they are finer than a dot of the picture. Color: its petals there; alpha: how much they hide.
Shader "Together/BlossomFar"
{
    Properties { [HideInInspector] _Green ("", Color) = (0.4, 0.55, 0.27, 1) [HideInInspector] _Far ("", Vector) = (40, 70, 880, 1100) }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+4" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "TownLight.hlsl"
            #include "Flora.hlsl"
            #define sampler_GrRootW grass_linear_repeat_sampler      // (an inline one: a texture's own sampler is only known where that very texture is read, and here some of what grHere reads is not used)
            #include "GrassFar.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Green, _Far;      // from where to where it comes in, and goes again
            CBUFFER_END
            struct A { float3 p : POSITION; float3 n : NORMAL; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; centroid float3 ws : TEXCOORD0; centroid half3 n : TEXCOORD1; centroid half4 c : COLOR; centroid half gust : TEXCOORD2; };
            V vert(A i) { V o; float3 ws = TransformObjectToWorld(i.p); o.gust = tgGust(ws.xz); ws.xz += TgWindWay.xz * (o.gust * 0.10 * i.c.a); o.ws = ws; o.cs = TransformWorldToHClip(ws); o.n = TransformObjectToWorldNormal(i.n); o.c = i.c; return o; }
            half4 frag(V i, out uint parts : SV_Coverage) : SV_Target
            {
                float d = distance(i.ws, _TgFloraEye); half there = smoothstep(_Far.x, _Far.y, d) * (1 - smoothstep(_Far.z, _Far.w, d)); parts = 0;
                // dabs of three sizes; how wide a dot of the picture is on the ground says how much of each is left
                float2 p = i.ws.xz; float w = max(length(ddx(p)), length(ddy(p))); half big = 1 - smoothstep(0.8, 2.4, w), mid = 1 - smoothstep(0.30, 0.95, w), small = 1 - smoothstep(0.08, 0.28, w);
                float2 bent = p + 0.35 * float2(tn2(p * 0.9 + 3.1), tn2(p * 0.9 + 17.7)); half a = lerp(0.5, tn2(bent * 0.55), big), b = lerp(0.5, tn2(bent * 1.9 + 7.3), mid), e = lerp(0.5, tn2(bent * 6.5 + 1.7), small), n = a * 0.42 + b * 0.34 + e * 0.24;
                // (thinner and thinner toward the edge, in dabs, not along a line; and paler with distance, as single flowers are lost in the green)
                half much = saturate(i.c.a * 1.25 - 0.10 + (n - 0.5) * 1.9 * saturate(i.c.a * 4)) * lerp(0.92, 0.50, smoothstep(70, 520, d)); parts = tgParts(i.cs.xy, 0, there * smoothstep(0.02, 0.26, much) * 1.01); if (parts == 0) discard;
                half3 petals = srgb(i.c.rgb) * lerp(half3(0.86, 0.84, 0.94), half3(1.10, 1.07, 1.0), saturate((b * 0.6 + e * 0.4 - 0.5) * 1.6 + 0.5));
                float3 v = _WorldSpaceCameraPos - i.ws; float away = max(length(v), 0.01); v /= away; half3 up = half3(0, 1, 0); GrHere h = grHere(p); Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws), i.ws, half4(1, 1, 1, 1)); half3 rays = sun.color * tgCloud(i.ws);
                half3 green = h.known > 0.05 ? grMean(srgb(_Green.rgb), h.tip, half4(h.bloom.rgb, 0), abs(v.y)) * grStrokes(p, away, abs(v.y)) : srgb(_Green.rgb) * lerp(0.80, 1.06, a);
                half3 c = grHour(lerp(green, petals, much), sun.direction), light = townCeiling(grFill(up) + grSun(up, sun.direction, rays, sun.shadowAttenuation) + tgFire(i.ws, up));
                half3 lit = grMeadow(c, light, up, (half3)v, sun.direction, rays * sun.shadowAttenuation, grWave(p, i.gust, away)); return half4(tgSafe(townAir(lit, i.ws)), 1);
            }
            ENDHLSL
        }
    }
}
