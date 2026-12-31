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
            #include "TownWalls.hlsl"
            half lit(half id) { return smoothstep(0, 0.03, _TgTownLit * 1.03 - 1 + frac(id * 0.6180339)); }      // (each window comes up and goes down softly, over seconds; none at 0, all at 1)
            struct A { float4 p : POSITION; float4 n : NORMAL; float2 uv : TEXCOORD0; half4 k : TEXCOORD1; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; centroid half3 n : TEXCOORD1; float2 uv : TEXCOORD2; centroid half ao : TEXCOORD3; nointerpolation half4 k : TEXCOORD4; centroid half3 m : TEXCOORD5; centroid half3 c : COLOR; };      // (k: skin, par, id, what kind of place (twKind); m: how much, how far across, how high above the foot)
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n.xyz); o.uv = i.uv; o.k = half4(i.k.xyz * 255.0, twKind(i.c.a));
                {
                    // a lit window far off keeps about three dots of the screen, however small it gets: a town by night is seen by its windows. It grows with the distance and with its light, never at once
                    float far = length(_WorldSpaceCameraPos - o.ws); int par = (int)(o.k.y + 0.5); float2 many = float2(max(par & 7, 1), max((par >> 3) & 7, 1)), to = i.uv / many * 2 - 1;
                    float grow = abs(o.k.x - 20) < 0.5 && abs(o.n.y) < 0.3 ? lit(o.k.z) * smoothstep(110.0, 380.0, far) * min(1.0, far * 1.35 / (_ScreenParams.y * abs(UNITY_MATRIX_P._m11))) : 0; o.ws += (float3(o.n.z, 0, -o.n.x) * to.x + float3(0, to.y, 0)) * grow;
                }
                o.cs = TransformWorldToHClip(o.ws); o.m = half3(twMuch(i.c.a), i.k.z, i.p.y); o.ao = i.k.w; o.c = srgb(i.c.rgb); return o; }

            // which layer of the sheets a surface is painted on
            int sheetOf(int skin) { return skin == 22 ? 13 : skin == 18 ? 16 : skin == 19 ? 17 : skin == 25 ? 18 : min(skin, 15); }
            static float3 tgLv;      // (for the flash count: the level at which the room's picture is read, and which part of the room)
            // a room behind a flat opening: where the look goes in, which wall, floor or ceiling it meets, and its place on the room's picture
            half3 room(V i, float3 v, float3 pu, float3 pv, half3 n, float2 gx, float2 gy)
            {
                float3 d = -v; float3 r = float3(dot(d, pu) / max(1e-6, dot(pu, pu)), dot(d, pv) / max(1e-6, dot(pv, pv)), max(1e-3, dot(d, -n)) / 3.6); float3 at = float3(saturate(i.uv), 0);
                // (how far it is to the side it is going toward, never less than nothing: a look that ran along a side by less than a hundred-thousandth was divided the wrong way round,
                // that side lay far behind the eye, and the room's light came out thousands of times too strong in single dots, new ones at every step)
                float2 far = lerp(at.xy, 1 - at.xy, step(0, r.xy)) / max(abs(r.xy), 1e-5); float t = min(far.x, min(far.y, 1 / r.z)); float3 h = at + r * t; h.z = saturate(h.z); float s = 1 / (1 + h.z); float2 uv = (h.xy - 0.5) * s + 0.5;
                { float2 a = gx * 512.0, b = gy * 512.0; float hi = max(length(a), length(b)), lo = max(1e-6, min(length(a), length(b))); tgLv.x = log2(max(1.0, hi / min(4.0, ceil(hi / lo)))); tgLv.y = tgLv.x; tgLv.z = h.z > 0.999 ? 100.75 : 100.5; }
                half pic = i.k.y; bool hours = pic > 63.5; if (hours) pic -= 64;      // (64 more than its picture: a village's shop, whose light goes by its own hours)
                half3 c = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Rooms, sampler_Rooms, uv, pic, gx, gy).rgb; bool shop = pic > 7.5; half on = shop && !hours ? smoothstep(0.02, 0.2, _TgTownLit) : lit(i.k.z);
                half3 day = (SampleSH(half3(0, 1, 0)) + _TgAmbient.rgb) * lerp(0.62, 0.30, h.z); // the lamp in the room: a warm pool round it that dies away toward the corners and the floor; a shop has a row of them, and never goes quite dark
                half2 o = half2((h.x - 0.5) * (shop ? 0.55 : 1.0), h.y - 0.80); half pool = 0.55 + 1.05 * exp(-(dot(o, o) * 3.2 + (h.z - 0.45) * (h.z - 0.45) * 2.0)); half3 warm = lerp(half3(1.0, 0.86, 0.70), half3(1.06, 1.02, 0.92), saturate(pool - 0.6));
                return c * day * (shop ? 1.35 : 1) + c * _TgTownGlow.rgb * (shop ? half3(1, 1, 1) : homeHue(i.k.z)) * warm * on * pool * (shop ? 1.15 : 1.30) * (0.85 + 0.30 * frac(i.k.z * 0.37)) + (shop ? c * c * half3(0.30, 0.23, 0.15) * (1 - on) : 0);
            }
            half4 frag(V i) : SV_Target
            {
                half3 n0 = normalize(i.n), n = n0; float3 v = normalize(_WorldSpaceCameraPos - i.ws); int skin = (int)(i.k.x + 0.5); half3 base = i.c, glow = 0; half gloss = 0, ao = i.ao, thin = 0;
                float3 d1 = ddx(i.ws), d2 = ddy(i.ws); float2 u1 = ddx(i.uv), u2 = ddy(i.uv); float det = u1.x * u2.y - u2.x * u1.y; float inv = abs(det) > 1e-14 ? 1 / det : 0; float3 pu = (d1 * u2.y - d2 * u1.y) * inv, pv = (d2 * u1.x - d1 * u2.x) * inv;      // which way the pattern runs, in the world
                if (skin == 23) { half3 rc = room(i, v, pu, pv, n0, u1 * 0.6, u2 * 0.6); if (_TgProbe > 4.5) return half4(tgLv.x / 8.0, tgLv.y / 8.0, tgLv.z, 1); if (_TgProbe > 3.5) return half4(23.5 / 32.0, 0, 100.25, 1); if (_TgProbe > 2.5) return half4(0, 0, 0, 1); return half4(tgSafe(townAir(rc, i.ws)), 1); }
                Wall w; w.skin = skin; w.sheet = sheetOf(skin); w.kind = (int)(i.k.w + 0.5); w.much = i.m.x; w.across = i.m.y; w.high = i.m.z; w.ws = i.ws; w.v = v; w.tu = pu / max(1e-5, length(pu)); w.tv = pv / max(1e-5, length(pv)); w.n0 = n0; w.uv = i.uv; w.u1 = u1; w.u2 = u2; w.px = max(length(d1), length(d2));
                // a wall of small stones was never laid all at one go: here with larger ones, there with small, mortar where the two meet; and through flints run courses of brick that tie it
                half seam = 0, lace = 0;
                {
                    // (all of it worked out for every wall and then chosen: a pattern that changed behind a branch made the compiler take minutes)
                    half small = (skin == 15 || skin == 4) && (w.kind == TW_OLD || w.kind == TW_NEW) ? 1 : 0; float2 f0 = float2(dot(i.ws.xz, float2(-n0.z, n0.x)), i.ws.y); float g = tn2(f0 * 0.45 + 11.0) * 0.62 + tn2(f0 * 1.7 + 5.0) * 0.26 + tn2(f0 * 6.0) * 0.12, hi = w.high, near = min(abs(hi - 1.5), min(abs(hi - 4.375), abs(hi - 5.8125)));
                    lace = small * step(14.5, (float)skin) * step(near, 0.094); float much = lerp(1, 0.56, small * (1 - lace) * step(0.53, g)); seam = small * (1 - lace) * (1 - smoothstep(0.004, 0.016 + 0.8 * w.px, abs(g - 0.53)));
                    w.uv = lerp(i.uv, float2(i.uv.x, hi), lace) * much; w.u1 = u1 * much; w.u2 = u2 * much; w.sheet = lace > 0.5 ? 0 : w.sheet;
                }
                float2 suv = twLook(w, w.uv * 0.5); half own = 1; half4 a = twA(suv, w.sheet, w.u1 * 0.5, w.u2 * 0.5), b = twB(suv, w.sheet, w.u1 * 0.5, w.u2 * 0.5); if (lace > 0.5) base = half3(0.40, 0.165, 0.095);
                if (skin < 16 || skin == 18 || skin == 19 || skin == 22 || skin == 25)
                {
                    half3 t = a.rgb * 2; t *= t; base = lerp(base * t, half3(0.60, 0.54, 0.45) * t, a.a * (skin == 0 ? i.k.y / 255.0 : lace * 0.65)); base = lerp(base, half3(0.40, 0.36, 0.30), seam * 0.85); half2 q = b.rg * 2 - 1; q *= skin == 22 ? 0.5 : 1; ao *= lerp(0.45, 1, b.b); gloss = b.a; twYears(w, i.c, a.a, a, base, q, ao, gloss); own = twShade(w, suv, b.b, _MainLightPosition.xyz); n = normalize(n0 * sqrt(saturate(1 - dot(q, q)) + 0.02) + w.tu * q.x + w.tv * q.y);
                    float2 f = abs(n0.y) > 0.6 ? i.ws.xz : float2(dot(i.ws.xz, float2(-n0.z, n0.x)), i.ws.y);      // weather: clouds of age, and streaks where rain runs
                    half aged = 1;
                    if (skin < 5 || skin == 15) aged = 0.90 + 0.13 * tn2(f * 0.55) + 0.07 * tn2(f * float2(5.5, 0.45) + 7.0) * (1 - abs(n0.y)); else if (skin < 8 || skin == 14) aged = 0.88 + 0.16 * tn2(i.ws.xz * 0.8) + 0.08 * tn2(i.ws.xz * 3.7);
                    else if (skin == 18 || skin == 19) aged = 0.955 + 0.06 * tn2(f * 0.55) + 0.03 * tn2(f * float2(5.5, 0.45) + 7.0) * (1 - abs(n0.y)); else if (skin == 25) aged = 0.95 + 0.07 * tn2(i.ws.xz * 0.8);      // (newer: washed, painted again)
                    base *= lerp(aged, 1.0, _TgCel.w * 0.8);      // (the anime look: flatter colour fields)
                }
                UNITY_BRANCH if (skin == 29)
                {
                    // the sawn end of a log: bark round it, pale wood under that, darker at the heart, its years in rings that are nowhere quite round, a split or two from drying
                    float R = i.k.y * 0.001, l = length(i.uv), a1 = atan2(i.uv.y, i.uv.x + 1e-6), odd = frac(dot(floor(i.ws * 0.5), float3(0.31, 0.17, 0.23)) + R * 57.0); half q = l / R + 0.035 * sin(a1 * 2 + R * 900.0) + 0.018 * sin(a1 * 5 + R * 2100.0);
                    half fine = 1 - smoothstep(0.0012, 0.0040, w.px), ring = 0.5 + 0.5 * sin(q * R * 1050.0 + 1.2 * sin(q * 9.0 + R * 300.0)); base *= lerp(half3(0.60, 0.44, 0.34), 1, smoothstep(0.18, 0.62, q)) * lerp(1, 0.74 + 0.30 * ring, fine * 0.85) * lerp(1, 1.10, smoothstep(0.62, 0.80, q));
                    // (from a few steps off the years run together into broad bands, fewer and softer, which go in their turn; and no two logs are of one color: new, old, gone gray)
                    half wide = 1 - smoothstep(0.0040, 0.0110, w.px), lot = frac(R * 611.0); base *= (1 + 0.17 * wide * sin(q * R * 330.0 + 2.2 * sin(q * 5.0 + R * 500.0))) * lerp(half3(0.72, 0.70, 0.68), half3(1.06, 1.02, 0.92), lot);
                    half split = abs(sin(a1 * 0.5 + R * 700.0)) * l; base *= lerp(1, 0.42, (1 - smoothstep(0.0012, 0.0012 + max(w.px, 0.0012), split)) * smoothstep(0.02, 0.2, q) * (1 - smoothstep(0.55, 0.85, q)) * max(fine, 0.7 * wide));
                    half bark = smoothstep(0.885, 0.885 + max(0.02, w.px / R), q); base = lerp(base, i.c * half3(0.24, 0.17, 0.13) * (0.85 + 0.3 * odd), bark); ao *= lerp(1, 0.75, bark);
                }
                if (skin == 26) gloss = 0.45; else if (skin == 16 || skin == 17) gloss = i.k.y / 255.0;      // (smooth things out of a factory: plastic, enamel, lacquer; and milky glass)
                if (skin == 12) thin = 0.35;      // leaves let light through
                half3 light = townLight(i.ws, n, i.cs); light *= lerp(lookShadeTint(half3(0.50, 0.44, 0.58)), 1, own); if (thin > 0) light += thin * townLight(i.ws, -n, i.cs) * half3(0.9, 1, 0.5);
            #if defined(_SCREEN_SPACE_OCCLUSION)
                half so = smoothstep(0.25, 0.8, SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs))); light *= lerp(lookShadeTint(half3(0.74, 0.66, 0.84)), 1, so);
            #endif
                light *= lerp(lookShadeTint(half3(0.42, 0.36, 0.50)), 1, saturate(ao));
                {
                    // from dusk on a town lights itself: what its lamps and windows throw about comes back off everything a little, warm, and dark wood and slate still show what they are
                    half eve = smoothstep(0.02, 0.10, _TgTownLit); light += eve * half3(0.105, 0.076, 0.050) * (0.55 + 0.45 * saturate(1 - n.y)); if (skin < 20 || skin == 25 || skin == 29) base *= lerp(1, clamp(0.085 / max(dot(base, half3(0.2126, 0.7152, 0.0722)), 0.01), 1, 3), eve);
                }
                // what a pane or anything smooth mirrors of the live sky: asked for once, it is by far the dearest thing here
                bool smoothly = gloss > 0.02 && (skin < 20 || skin >= 25) && !(_TgProbe > 1.5 && _TgProbe < 2.5); half3 wob = normalize(n0 + half3(0, 0.012, 0) * (th2(floor(i.uv) + i.k.z) - 0.5) * 4), skySeen = 0;
                UNITY_BRANCH if (skin == 20 || smoothly && _TgLook2.y > 0.5) skySeen = townSkySeen(townGlassWay(skin == 20 ? wob : n, v), skin == 20 ? 0.03 : lerp(0.6, 0.15, gloss));
                half3 c;
                if (skin == 20)
                {
                    // a whole window from afar: its bars, perhaps its frame, a curtain, and what it mirrors
                    int par = (int)(i.k.y + 0.5); float2 many = float2(par & 7, (par >> 3) & 7), fw = max(fwidth(i.uv), 1e-4); float2 e = abs(frac(i.uv + 0.5) - 0.5); float2 wd = float2(0.036, 0.030) * float2(1, 1); float2 bar = saturate((wd - e) / fw + 0.5); bar = lerp(bar, wd * 2, saturate(fw * 2.2 - 0.6));
                    float2 u = i.uv / max(many, 1); half wood = max(bar.x, bar.y); if ((par & 64) != 0) { float2 g = min(u, 1 - u); float2 gw = fwidth(u); wood = max(wood, 1 - saturate((g.x - 0.08) / gw.x + 0.5) * saturate((g.y - 0.055) / gw.y + 0.5)); }
                    half h = frac(i.k.z * 0.6180339), h2 = frac(i.k.z * 0.377); half on = lit(i.k.z); half3 day = SampleSH(half3(0, 1, 0)) + _TgAmbient.rgb; half3 cloth = lerp(half3(0.55, 0.50, 0.42), half3(0.36, 0.13, 0.10), step(0.55, h2)); float2 soft = max(fwidth(u), float2(0.03, 0.01)); /* (the edges of its curtains, never sharper than a dot) */ half side = smoothstep(0.27 + soft.x, 0.27 - soft.x, min(u.x, 1 - u.x)) * step(h2, 0.72), net = step(0.62, h) * smoothstep(0.46 + soft.y, 0.46 - soft.y, u.y); half3 inside = lerp(half3(0.10, 0.085, 0.07), half3(0.05, 0.045, 0.045), u.y) * day; inside = lerp(inside, cloth * day * 0.5, side); inside = lerp(inside, half3(0.62, 0.60, 0.55) * day * 0.6, net * 0.8);
                    half3 warm = on * _TgTownGlow.rgb * homeHue(i.k.z) * (0.62 + 0.35 * h2) * lerp(1, 0.62, side) * (0.75 + 0.35 * u.y); { float2 g2 = fwidth(u); float dots = 1 / max(max(g2.x, g2.y), 1e-4); warm *= lerp(half3(2.1, 1.70, 1.15), 1, smoothstep(5, 16, dots)); } inside += warm;      // (a lit window only a few dots wide burns brighter and deeper, and has a little glow round it: that is all one sees of it)
                    inside *= 0.72 + 0.28 * saturate((1 - u.y) * 12); half fr = townFresnel(n0, v); half3 pane = lerp(inside, townMirror(i.ws, wob, v, skySeen), saturate(fr + 0.10)) + skySeen * townSheen(i.ws, n0, w.px) * 0.06; c = lerp(pane, base * light, wood);
                }
                else c = base * light;
                if (skin == 17) { half on = lit(i.k.z); c = c * 0.88 + base * _TgTownGlow.rgb * on * 0.62; }
                if (skin == 26)
                {
                    // what shines of itself after dark, in its own color: a tube, a box of light, a letter (par: how strongly; id: whose hours it keeps, 0 all evening)
                    half strong = i.k.y / 255.0, on = i.k.z < 0.5 ? smoothstep(0.02, 0.2, _TgTownLit) : lit(i.k.z), much = max(_TgTownGlow.r, max(_TgTownGlow.g, _TgTownGlow.b)) * on * strong; c = base * light * (1 - 0.45 * saturate(much)) + base * (0.12 * strong + 1.7 * much);
                }
                if (smoothly)
                {
                    // what is smooth shines a little: the sun, and the sky along its edges
                    Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws), i.ws, half4(1, 1, 1, 1)); sun.color *= townClouded; half3 hv = normalize(sun.direction + v); half sp = pow(saturate(dot(n, hv)), lerp(12, 90, gloss)) * gloss * gloss * 0.9; half k = 1 - saturate(dot(n, v)); k *= k; half3 r = reflect(-v, n);
                    half3 seen = lerp(_TgTownFar.rgb * 0.4, _TgTownSky.rgb, saturate(r.y));      // (the painted sky, or the look's live one)
                    if (_TgLook2.y > 0.5) seen = skySeen * lerp(0.4, 1, saturate(r.y * 3));
                    c += sun.color * sun.shadowAttenuation * sp * (skin == 11 ? lerp(1, base * 3, 0.6) : 1) + seen * gloss * (0.035 + 0.35 * k * k) * ao * (skin == 11 ? 1.8 : 1);
                }
                if (skin == 21) c = base * (0.55 * light + 0.15) + base * _TgTownGlow.rgb * 1.9;
                if (skin == 22) { half on = lit(i.k.z); c = base * light * 0.72 + base * _TgTownGlow.rgb * homeHue(i.k.z) * on * (i.k.y > 0.5 ? 1.05 : 0.70); }
                if (_TgProbe > 4.5) return half4(0, 0, 0, 1); if (_TgProbe > 3.5) return half4((skin + 0.5) / 32.0, gloss, 100.25, 1);
                return half4(tgSafe(townAir(c + glow, i.ws)), 1);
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
            #define TOWN_THIN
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
            struct A { float4 p : POSITION; float4 n : NORMAL; half4 k : TEXCOORD1; };
            struct V { float4 cs : SV_POSITION; centroid half3 n : TEXCOORD0; nointerpolation half smooth_ : TEXCOORD1; };
            float _TgGloss;
            V vert(A i)
            {
                V o; o.cs = TransformObjectToHClip(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n.xyz);
                // enamel, lacquer, plastic (skin 16, as smooth as its second number says): less than nought in the fourth number, for
                // the soft reflections (Reflections.hlsl). Never the windows: a pane far off must not glint
                half skin = i.k.x * 255.0; o.smooth_ = _TgGloss > 0.001 && skin > 15.5 && skin < 16.5 ? i.k.y * 0.4 : 0.0;
                return o;
            }
            half4 frag(V i) : SV_Target { return half4(normalize(i.n), -i.smooth_); }
            ENDHLSL
        }
    }
}
