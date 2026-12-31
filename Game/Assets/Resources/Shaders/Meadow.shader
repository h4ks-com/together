// Together: the grass, flowers, ferns and small things underfoot on the big land (World/Meadow.cs): one mesh to a square
// of 16 m. Each takes the color of the very ground it stands on at its foot, and its own toward its tip, so a meadow and
// its ground are one thing. uv: how far up its plant a corner is (0 to 1), and how high the plant stands (metres).
// colour.a: 0 plain; about a third: one of those that are only there close by; one: it glows.
Shader "Together/Meadow"
{
    Properties
    {
        [HideInInspector] _KindA ("", 2D) = "black" {} [HideInInspector] _KindB ("", 2D) = "black" {} [HideInInspector] _KindC ("", 2D) = "black" {} [HideInInspector] _Cover ("", 2D) = "black" {}
        [HideInInspector] _Lines ("", 2D) = "black" {} [HideInInspector] _Own ("", 2D) = "white" {} [HideInInspector] _Big ("", Vector) = (0, 0, 1, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+5" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "TownLight.hlsl"
            #include "Flora.hlsl"
            #include "WonderGlow.hlsl"
            #include "Tread.hlsl"
            float4 _Big; float4 _Reach;      // x, y: where all of it goes down into the ground; z, w: where those only there close by do
            #define WL_IN_VERTEX
            #include "WildLand.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; centroid float3 ws : TEXCOORD0; centroid half3 n : TEXCOORD1; centroid half3 c : TEXCOORD2; centroid half2 up : TEXCOORD3; };      // (centroid: see Flora.shader)
            V vert(A i)
            {
                V o; float3 ws = TransformObjectToWorld(i.p.xyz); float d = distance(ws.xz, _TgFloraEye.xz); bool few = i.c.a > 0.2 && i.c.a < 0.6, glow = i.c.a > 0.8;
                float there = 1 - smoothstep(_Reach.x, _Reach.y, d); if (few) there *= 1 - smoothstep(_Reach.z, _Reach.w, d);
                float high = i.uv.x * i.uv.y; ws.y -= high * (1 - there); high *= there;
                // (it leans over with the grass round whoever walks there)
                float2 tread = tgTread(float3(ws.x, ws.y - high, ws.z)); ws.xz += tread * (0.75 * high); ws.y -= dot(tread, tread) * 0.55 * high;
                ws += tgWind(ws, i.uv.x * i.uv.x * 0.26 * min(i.uv.y, 1.3), i.uv.x * 0.010, frac(ws.x * 0.31 + ws.z * 0.23)) * there; half gust = tgGust(ws.xz);
                float2 p = -ws.xz; half4 cover = SAMPLE_TEXTURE2D_LOD(_Cover, sampler_Cover, ((ws.xz - _Big.xy) / 8.0 + 0.5) / 2049.0, 0);
                half3 ground = srgb(wildLand(ws, half3(0, 1, 0), cover, tn2(p * 0.021), tn2(p * 0.19), tn2(p * 2.3)));
                half3 own = srgb(i.c.rgb); o.c = glow ? own * 2.2 : lerp(ground * 0.90, own, smoothstep(0.05, 0.75, i.uv.x)) * (1 + 0.10 * (gust - 0.4) * i.uv.x); o.up = half2(i.uv.x, glow ? 1 : 0);
                o.ws = ws; o.cs = TransformWorldToHClip(ws); o.n = normalize(TransformObjectToWorldNormal(i.n) + half3(0, 1.1, 0)); return o;
            }
            half4 frag(V i) : SV_Target
            {
                half3 light = townLight(i.ws, tgUnit(i.n, float3(0, 1, 0)), i.cs); half3 c = i.c * light;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws), i.ws, half4(1, 1, 1, 1)); sun.color *= townClouded; half3 v = normalize(i.ws - _WorldSpaceCameraPos);
                half t = pow(saturate(dot(v, sun.direction) * 0.75 + 0.25), 3); c += i.c * half3(1.05, 1.1, 0.6) * sun.color * (t * 0.38 * i.up.x * sun.shadowAttenuation);
                c += tgNightBloom(i.c, i.ws, i.up.x);      // (some nights the old woods' flowers glow)
                if (i.up.y > 0.5) c = max(c, i.c * 0.75);
                return half4(tgSafe(townAir(c, i.ws)), 1);
            }
            ENDHLSL
        }
    }
}
