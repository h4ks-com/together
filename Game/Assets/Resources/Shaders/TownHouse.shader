// Together: the town's houses (Mason.cs). Every corner says what it is made of: which painted surface (a layer of the two
// sheets Art/town/skins.js paints: A the colour and the mortar, B the relief, hollows and gloss), or window glass seen from
// afar, a lamp, a curtain, or a room looked into.
Shader "Together/TownHouse"
{
    Properties { [NoScaleOffset] _SkinA ("Colour", 2DArray) = "" {} [NoScaleOffset] _SkinB ("Relief", 2DArray) = "" {} [NoScaleOffset] _Rooms ("Rooms", 2DArray) = "" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "TownGlass.hlsl"
            TEXTURE2D_ARRAY(_SkinA); SAMPLER(sampler_SkinA); TEXTURE2D_ARRAY(_SkinB); SAMPLER(sampler_SkinB); TEXTURE2D_ARRAY(_Rooms); SAMPLER(sampler_Rooms);
            struct A { float4 p : POSITION; float4 n : NORMAL; float2 uv : TEXCOORD0; half4 k : TEXCOORD1; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float2 uv : TEXCOORD2; half ao : TEXCOORD3; nointerpolation half3 k : TEXCOORD4; half3 c : COLOR; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n.xyz); o.uv = i.uv; o.k = i.k.xyz * 255.0; o.ao = i.k.w; o.c = srgb(i.c.rgb); return o; }

            half lit(half id) { return step(1 - _TgTownLit, frac(id * 0.6180339)); }
            // a room behind a flat opening: where the look goes in, which wall, floor or ceiling it meets, and its place on the room's picture
            half3 room(V i, float3 v, float3 pu, float3 pv, half3 n, float2 gx, float2 gy)
            {
                float3 d = -v; float3 r = float3(dot(d, pu) / max(1e-6, dot(pu, pu)), dot(d, pv) / max(1e-6, dot(pv, pv)), max(1e-3, dot(d, -n)) / 3.6); float3 at = float3(saturate(i.uv), 0);
                float3 far = (step(0, r) - at) / (abs(r) < 1e-5 ? 1e-5 : r); float t = min(far.x, min(far.y, 1 / r.z)); float3 h = at + r * t; float s = 1 / (1 + h.z); float2 uv = (h.xy - 0.5) * s + 0.5;
                half3 c = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Rooms, sampler_Rooms, uv, i.k.y, gx, gy).rgb; bool shop = i.k.y > 7.5; half on = shop ? smoothstep(0.02, 0.2, _TgTownLit) : lit(i.k.z);
                half3 day = (SampleSH(half3(0, 1, 0)) + _TgAmbient.rgb) * lerp(0.62, 0.30, h.z); return c * day * (shop ? 1.35 : 1) + c * _TgTownGlow.rgb * on * (0.75 + 0.35 * frac(i.k.z * 0.37));
            }
            half4 frag(V i) : SV_Target
            {
                half3 n0 = normalize(i.n), n = n0; float3 v = normalize(_WorldSpaceCameraPos - i.ws); int skin = (int)(i.k.x + 0.5); half3 base = i.c, glow = 0; half gloss = 0, ao = i.ao, thin = 0;
                float3 d1 = ddx(i.ws), d2 = ddy(i.ws); float2 u1 = ddx(i.uv), u2 = ddy(i.uv); float det = u1.x * u2.y - u2.x * u1.y; float inv = abs(det) > 1e-14 ? 1 / det : 0; float3 pu = (d1 * u2.y - d2 * u1.y) * inv, pv = (d2 * u1.x - d1 * u2.x) * inv;      // which way the pattern runs, in the world
                if (skin == 23) return half4(townAir(room(i, v, pu, pv, n0, u1 * 0.6, u2 * 0.6), i.ws), 1);
                half4 a = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SkinA, sampler_SkinA, i.uv * 0.5, skin == 22 ? 13 : min(skin, 13), u1 * 0.5, u2 * 0.5), b = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SkinB, sampler_SkinB, i.uv * 0.5, skin == 22 ? 13 : min(skin, 13), u1 * 0.5, u2 * 0.5);
                if (skin < 14 || skin == 22)
                {
                    half3 t = a.rgb * 2; t *= t; base = lerp(base * t, half3(0.60, 0.54, 0.45) * t, a.a * (skin == 0 ? i.k.y / 255.0 : 0)); half2 q = b.rg * 2 - 1; q *= skin == 22 ? 0.5 : 1; half3 tu = pu / max(1e-5, length(pu)), tv = pv / max(1e-5, length(pv)); n = normalize(n0 * sqrt(saturate(1 - dot(q, q)) + 0.02) + tu * q.x + tv * q.y); ao *= lerp(0.45, 1, b.b); gloss = b.a;
                    float2 f = abs(n0.y) > 0.6 ? i.ws.xz : float2(dot(i.ws.xz, float2(-n0.z, n0.x)), i.ws.y);      // weather: clouds of age, and streaks where rain runs
                    half aged = 1;
                    if (skin < 5) aged = 0.90 + 0.13 * tn2(f * 0.55) + 0.07 * tn2(f * float2(5.5, 0.45) + 7.0) * (1 - abs(n0.y)); else if (skin < 8) aged = 0.88 + 0.16 * tn2(i.ws.xz * 0.8) + 0.08 * tn2(i.ws.xz * 3.7);
                    base *= lerp(aged, 1.0, _TgCel.w * 0.8);      // (the anime look: flatter colour fields)
                }
                if (skin == 12) thin = 0.35;      // leaves let light through
                half3 light = townLight(i.ws, n, i.cs); if (thin > 0) light += thin * townLight(i.ws, -n, i.cs) * half3(0.9, 1, 0.5);
            #if defined(_SCREEN_SPACE_OCCLUSION)
                half so = smoothstep(0.25, 0.8, SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs))); light *= lerp(lookShadeTint(half3(0.74, 0.66, 0.84)), 1, so);
            #endif
                light *= lerp(lookShadeTint(half3(0.42, 0.36, 0.50)), 1, saturate(ao));
                half3 c;
                if (skin == 20)
                {
                    // a whole window from afar: its bars, perhaps its frame, a curtain, and what it mirrors
                    int par = (int)(i.k.y + 0.5); float2 many = float2(par & 7, (par >> 3) & 7), fw = max(fwidth(i.uv), 1e-4); float2 e = abs(frac(i.uv + 0.5) - 0.5); float2 wd = float2(0.036, 0.030) * float2(1, 1); float2 bar = saturate((wd - e) / fw + 0.5); bar = lerp(bar, wd * 2, saturate(fw * 2.2 - 0.6));
                    float2 u = i.uv / max(many, 1); half wood = max(bar.x, bar.y); if ((par & 64) != 0) { float2 g = min(u, 1 - u); float2 gw = fwidth(u); wood = max(wood, 1 - saturate((g.x - 0.08) / gw.x + 0.5) * saturate((g.y - 0.055) / gw.y + 0.5)); }
                    half h = frac(i.k.z * 0.6180339), h2 = frac(i.k.z * 0.377); half on = lit(i.k.z); half3 day = SampleSH(half3(0, 1, 0)) + _TgAmbient.rgb; half3 cloth = lerp(half3(0.55, 0.50, 0.42), half3(0.36, 0.13, 0.10), step(0.55, h2)); half side = smoothstep(0.30, 0.24, min(u.x, 1 - u.x)) * step(h2, 0.72), net = step(0.62, h) * smoothstep(0.47, 0.45, u.y); half3 inside = lerp(half3(0.10, 0.085, 0.07), half3(0.05, 0.045, 0.045), u.y) * day; inside = lerp(inside, cloth * day * 0.5, side); inside = lerp(inside, half3(0.62, 0.60, 0.55) * day * 0.6, net * 0.8);
                    inside += on * _TgTownGlow.rgb * (0.50 + 0.35 * h2) * lerp(1, 0.62, side) * (0.75 + 0.35 * u.y); inside *= 0.72 + 0.28 * saturate((1 - u.y) * 12); half fr = townFresnel(n0, v); half3 wob = normalize(n0 + half3(0, 0.012, 0) * (th2(floor(i.uv) + i.k.z) - 0.5) * 4); half3 pane = lerp(inside, townMirror(i.ws, wob, v), saturate(fr + 0.10)); c = lerp(pane, base * light, wood);
                }
                else c = base * light;
                if (gloss > 0.02 && skin < 14)
                {
                    // what is smooth shines a little: the sun, and the sky along its edges
                    Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws), i.ws, half4(1, 1, 1, 1)); half3 hv = normalize(sun.direction + v); half sp = pow(saturate(dot(n, hv)), lerp(12, 90, gloss)) * gloss * gloss * 0.9; half k = 1 - saturate(dot(n, v)); k *= k; half3 r = reflect(-v, n);
                    half3 seen = lerp(_TgTownFar.rgb * 0.4, _TgTownSky.rgb, saturate(r.y));      // (the painted sky, or the look's live one)
                    UNITY_BRANCH if (_TgLook2.y > 0.5) seen = townRealSky(normalize(half3(r.x, max(r.y, 0.03), r.z)), lerp(0.6, 0.15, gloss)) * lerp(0.4, 1, saturate(r.y * 3));
                    c += sun.color * sun.shadowAttenuation * sp * (skin == 11 ? lerp(1, base * 3, 0.6) : 1) + seen * gloss * (0.035 + 0.35 * k * k) * ao * (skin == 11 ? 1.8 : 1);
                }
                if (skin == 21) c = base * (0.55 * light + 0.15) + base * _TgTownGlow.rgb * 1.9;
                if (skin == 22) { half on = lit(i.k.z); c = base * light * 0.72 + base * _TgTownGlow.rgb * on * (i.k.y > 0.5 ? 0.9 : 0.5); }
                return half4(townAir(c + glow, i.ws), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "TownShadow.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back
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
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; float4 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; half3 n : TEXCOORD0; };
            V vert(A i) { V o; o.cs = TransformObjectToHClip(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n.xyz); return o; }
            half4 frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
