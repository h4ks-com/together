// Together: what runs down the great sights of the coast (World/Vistas.Show.cs): the falls in the wood, and lava that goes into the sea. The falls have a
// body: ropes of water that hang side by side, clear green where they are thin, white where they are thick, clumps sliding down in them, a slower veil before them,
// torn edges and a breath of mist at the foot. Nothing in it glitters; far off all of it melts into one quiet color, so that nothing small moves there.
// uv: across and along the stream, 0 to 1. Point color: its own color; alpha: how much of it there is (water).
Shader "Together/VistaFall"
{
    Properties
    {
        _Size ("Wide, long (m), how fast (m a second), how strong its bands", Vector) = (16, 60, 3, 1)
        _Hot ("Lava", Range(0, 1)) = 0
        _Still ("A pool that lies still", Range(0, 1)) = 0
        [HideInInspector] _Src ("", Float) = 5
        [HideInInspector] _Dst ("", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-16" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "VistaFall"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "TownLight.hlsl"
            #include "Safe.hlsl"
            #include "TogetherWater.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Size; half _Hot, _Still; half _Src, _Dst;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; centroid float3 ws : TEXCOORD0; centroid half3 n : TEXCOORD1; centroid float2 uv : TEXCOORD2; centroid half4 c : COLOR; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; o.c = i.c; return o; }
            // a noise that goes to its own mean where a dot of the picture is wider than its lumps: nothing left there that could shimmer
            float calm(float2 p, float2 w) { return lerp(tn2(p), 0.5, smoothstep(0.35, 0.95, max(w.x, w.y))); }
            float calm(float2 p) { return calm(p, fwidth(p)); }
            // how thick the water hangs at a spot of the fall, 0 to 1 (q: across and down it, meters; w: how wide a dot of the picture is there; t: how far it has come)
            float thick(float2 q, float2 w, float t)
            {
                #define CALM(across, along, gone, by) calm(float2(q.x * (across) + by, (q.y - t * (gone)) * (along) + by * 0.6), w * float2(across, along))
                q.x += (CALM(0.5, 0.10, 0.7, 0) - 0.5) * 0.9;      // (the ropes swing a little)
                float rope = CALM(1.15, 0.020, 0, 3) * 0.72 + CALM(2.7, 0.045, 0.5, 7) * 0.28, clump = CALM(0.9, 0.13, 1, 1.3) * 0.55 + CALM(2.6, 0.26, 1.18, 5.3) * 0.45, strand = CALM(7.5, 0.30, 1.1, 1.9);
                return rope * 0.55 + clump * 0.37 + strand * 0.08;
            }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 n = tgUnit(i.n, float3(0, 1, 0)); if (!front) n = -n; float2 q = i.uv * _Size.xy; float t = _Time.y * _Size.z;
                half3 light = townLight(i.ws, n, i.cs), own = srgb(i.c.rgb), c; half a = 1;
                if (_Hot > 0.5)
                {
                    // plates of dark crust that ride on it, the heat between them; it goes a hand's width a second, and its glow never changes
                    float s = q.y - t, m = calm(float2(q.x * 0.9, s * 0.42)) * 0.6 + calm(float2(q.x * 2.3 + 3.1, s * 1.05 + 1.7)) * 0.4; half lum = dot(i.c.rgb, half3(0.3, 0.5, 0.2)); half crust = smoothstep(0.50, 0.68, m + 0.20 - lum * 0.42);
                    c = lerp(own * 1.55, half3(0.055, 0.035, 0.040) * light + own * 0.10, crust * 0.90);
                }
                else if (_Still > 0.5)
                {
                    // hardly a breath on it: the sky lies in it, and what is under it shows where one looks straight down
                    half3 v = normalize(_WorldSpaceCameraPos - i.ws); TgWave w = TgWaves(i.ws.xz, _TgWaterTime * 0.7, 4.0, 8, 0.030, ddx(i.ws.xz), ddy(i.ws.xz));
                    n = normalize(half3(-w.all.x, 1, -w.all.y)); own *= 0.92 + 0.16 * w.high; half3 r = reflect(-v, n); r.y = abs(r.y); half3 sky; UNITY_BRANCH if (_TgLook2.z > 0.5) sky = tgSkyMirrored(r, 0.06h); else sky = GlossyEnvironmentReflection(r, 0.06h, 1.0h);
                    half f = 0.03 + 0.80 * pow(1 - saturate(dot(n, v)), 4); c = lerp(own * min(light, 1.2), min(sky, 1.6), f); a = saturate(i.c.a + f * 0.5);
                }
                else
                {
                    float2 wide = fwidth(q); float two[2]; [loop] for (int k = 0; k < 2; k++) two[k] = thick(q + float2(0.30 * k, 0), wide, t); float m = two[0], m1 = two[1], veil = calm(float2(q.x * 0.42 + 9, (q.y - t * 0.62) * 0.055)); half foot = smoothstep(0.78, 0.93, i.uv.y), new_ = saturate((i.c.r - 0.75) * 4);
                    // (the ropes stand out from each other: the light goes round them)
                    half3 round_ = normalize(n + normalize(cross(n, half3(0, 1, 0)) + 1e-4) * clamp((m1 - m) * 1.9, -0.5, 0.5)); half relief = dot(round_, _MainLightPosition.xyz) - dot(n, _MainLightPosition.xyz);
                    half body = smoothstep(0.32, 0.66, m + new_ * 0.10 + foot * 0.16), white = smoothstep(0.50, 0.86, m + veil * 0.10 + new_ * 0.10 + foot * 0.26);
                    half3 clear = own * half3(0.30, 0.62, 0.66), pale = own * half3(0.66, 0.86, 0.94), snow = half3(0.96, 0.985, 1.0); c = lerp(lerp(clear, pale, body), snow, white * _Size.w) * min(light * (1 + clamp(relief, -0.35, 0.35) * 0.7), 1.3);
                    c = lerp(c, snow * min(light, 1.25), smoothstep(0.52, 0.85, veil) * 0.22);
                    // (thin at its edges, where it comes apart into strands; at the foot it goes up in mist)
                    half side = 1 - abs(i.uv.x * 2 - 1), edge = smoothstep(0.0, 0.44, side - (1 - m) * 0.20); a = saturate(i.c.a * edge * lerp(lerp(0.52, 0.86, body), 0.98, white)); a = lerp(a, a * (0.80 + 0.20 * veil), foot);
                }
                return half4(tgSafe(townAir(c, i.ws)), a);
            }
            ENDHLSL
        }
    }
}
