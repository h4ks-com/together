// Together: flowers from where the whole plants end (Blossom.shader) out to a kilometer (World/Sprays.cs). They stand: each a head on its stem with its green under it,
// at its own spot and its own height, so that it has a side and a top, moves against the ground as one flies over, and goes with the wind. No picture and no cloth: from
// the list the card gets so many square meters of petals to a spot (counted from the real plants there), and shares them out into single heads, never smaller than about
// two dots of the picture: the further off, the fewer and larger they are, and the meadow between them stays green. One that goes, or gives way to the whole plant,
// does so in its place, at its full height.
Shader "Together/BlossomSpray"
{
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
            #include "WonderGlow.hlsl"
            #define UNITY_INDIRECT_DRAW_ARGS IndirectDrawIndexedArgs
            #include "UnityIndirect.cginc"
            // at: its middle; own: which kind, its luck, how far the whole plants there reach (over 255: meters / 100), 255 for the wide ones that stand far off; tint; how the ground rises; need: square meters of petals; wide: how far out from its middle they stand
            struct Spray { float3 at; uint own, tint, slope; float need, wide; };
            StructuredBuffer<Spray> _Sprays;
            float4 _SpKind[72];      // three to a kind: how tall, how high its heads, their height for their width, its green's width for theirs; the petals' color; the green's
            float4 _SpRange, _SpHeld;      // where the small ones give way to the wide ones (from, over how many meters), where they end (from, to); x: as far as this the whole plants are there already
            float4 bl4(uint u) { return float4(u & 255, u >> 8 & 255, u >> 16 & 255, u >> 24) / 255.0; }
            float3 rnd3(float2 p) { float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yxz + 33.33); return frac((q.xxy + q.yzz) * q.zyx); }

            struct A { float3 p : POSITION; };      // -1 to 1 across and up; z: which head (from 32 on: its stem and green)
            struct V { float4 cs : SV_POSITION; centroid float3 ws : TEXCOORD0; centroid half3 n : TEXCOORD1; centroid half4 c : COLOR; centroid float2 uv : TEXCOORD2; nointerpolation half3 k : TEXCOORD3; };      // c.a: how much light comes through; k: how much of it is there, is it a stem, are its petals round (0) or a spike (1)

            V vert(A i, uint id : SV_InstanceID)
            {
                InitIndirectDrawArgs(0); V o = (V)0; o.cs = float4(2, 2, 2, 1); Spray s = _Sprays[GetIndirectInstanceID_Base(id)]; if (s.need <= 0) return o;
                bool stem = i.p.z > 31.5; float j = i.p.z - (stem ? 32 : 0); float4 own = bl4(s.own); uint kind = (uint)(own.x * 255 + 0.5); float luck = own.y, near = own.z * 100; bool big = own.w > 0.5; float N = big ? 12 : 16; float4 K = _SpKind[kind * 3];
                float d0 = distance(s.at, _TgFloraEye), dot_ = d0 * 2 / (abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y), area = 3.1416 * K.z, seen = s.need * lerp(0.60, 1, saturate(abs(_TgFloraEye.y - s.at.y) / max(d0, 1))), r = max(sqrt(seen / (N * area)), 0.86 * dot_ / sqrt(min(K.z, 2))), n = min(N, seen / (area * r * r));
                // (as many as it takes; the last of them on its way out)
                float there = saturate((n + luck - 1 - j) * 3 + 0.5); if (there < 0.03) return o;
                // (four to a plant: close together, each on its own stem, and green between one plant and the next)
                float3 h = rnd3(s.at.xz * 7.13 + j * 3.71), h2 = rnd3(s.at.zx * 5.37 + j * 9.13 + 40), g_ = rnd3(s.at.xz * 3.17 + floor(j / 4) * 5.3 + 11); float2 off, by; sincos(g_.x * 6.2831853, off.x, off.y); sincos((h.x * 0.6 + j) * 1.5707963, by.x, by.y); off = off * s.wide * sqrt(g_.y) + by * r * (1.3 + 1.6 * h.y);
                float2 slope = (float2(s.slope & 65535, s.slope >> 16) / 65535.0 - 0.5) * 8; float3 foot = s.at + float3(off.x, dot(off, slope), off.y); float d = distance(foot, _TgFloraEye);
                // each at its own distance: the whole plant takes over here; the wide ones there; the end of all
                float to = min(near * lerp(0.72, 0.94, h.z), _SpHeld.x), over = saturate((d - _SpRange.x - _SpRange.y * h2.x) / 14 + 0.5); there *= to < 0.5 ? 1 : saturate((d - to) / (0.06 * to) + 0.5); there *= (big ? over : 1 - over) * (1 - smoothstep(_SpRange.z, _SpRange.w, d + 60 * (h2.y - 0.5))); if (there < 0.03) return o;

                r *= lerp(0.84, 1.16, h2.z); float tall = lerp(0.76, 1.14, h2.y), up = max(K.y * tall, r * max(K.z, 1) * 0.95); float3 c = foot + float3(0, up, 0);
                float gust = tgGust(foot.xz); float3 bend = tgWind(foot, 0.24 * min(K.x, 1.35) * lerp(1, 2.4, smoothstep(60, 320, d)), 0, h.z); c += bend; c.y -= dot(bend.xz, bend.xz) * 0.5 / max(up, 0.15);
                float3 v = _WorldSpaceCameraPos - c; float away = max(length(v), 0.01); v /= away; float3 right = normalize(cross(float3(0.0003, 1, 0.0002), v)), top = cross(v, right); float down = saturate(abs(v.y)), edge = 0.6 * dot_, high = r * lerp(max(K.z, 0.62), 1, down * down); half4 tint = bl4(s.tint); float3 ws;
                if (!stem)
                {
                    float2 half_ = float2(r, high); o.uv = i.p.xy * (half_ + edge) / half_; ws = c + right * (i.p.x * (r + edge)) + top * (i.p.y * (high + edge)) + v * (r * 0.4);
                    o.c = half4(srgb(saturate(_SpKind[kind * 3 + 1].rgb * tint.rgb * lerp(half3(1.05, 0.96, 0.92), half3(0.96, 1.0, 1.06), h.z))) * (tint.a * 2) * lerp(0.90, 1.10, h2.x), 0.55); o.n = normalize(half3(0, 1, 0) + 0.30 * (half3)(right * i.p.x + top * i.p.y));
                }
                else
                {
                    // (its green: broad at its foot, a stem at its head; darker and more the meadow's own below)
                    float t = i.p.y * 0.5 + 0.5, w = max(r * K.w * lerp(1, 0.30, t), 0.45 * dot_); o.uv = float2(i.p.x * (w + edge) / w, t); ws = lerp(foot, c, t) + right * (i.p.x * (w + edge)); half3 green = srgb(_SpKind[kind * 3 + 2].rgb); GrHere g = grHere(foot.xz); green = lerp(green, g.tip, 0.55 * saturate(g.known)); o.c = half4(green * lerp(0.50, 0.95, t) * (tint.a * 2), 0.25); o.n = half3(0, 1, 0);
                }
                // (drawn a little nearer than it is, along the way one looks: far off the ground is coarser than the land it stands for)
                o.c.rgb *= 1 + 0.16 * (gust - 0.4); ws = lerp(ws, _WorldSpaceCameraPos, 0.005 * smoothstep(60, 240, d)); o.ws = ws; o.k = half3(there, stem, K.z > 1.5); o.cs = TransformWorldToHClip(ws); return o;
            }

            half4 frag(V i, out uint parts : SV_Coverage) : SV_Target
            {
                bool stem = i.k.y > 0.5; float fine = 1 - smoothstep(0.12, 0.45, max(fwidth(i.uv.x), fwidth(i.uv.y))), r = stem ? abs(i.uv.x) : length(i.uv); if (!stem && fine > 0 && i.k.z < 0.5) r *= 1 + 0.13 * fine * cos(5 * atan2(i.uv.y, i.uv.x + 1e-4) + i.ws.x);
                float a = 1.5 - r; parts = tgInside(a, float2(ddx(a), ddy(a))) & (i.k.x > 0.985 ? 15 : tgParts(i.cs.xy, 0, i.k.x)); if (parts == 0) discard;
                half3 c = i.c.rgb; if (!stem) c *= lerp(0.72, 1.12, saturate(i.uv.y * 0.5 + 0.5)); half3 up = normalize(i.n), light = townLight(i.ws, up, i.cs), lit = c * light;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws), i.ws, half4(1, 1, 1, 1)); half3 rays = sun.color * townClouded * sun.shadowAttenuation, v = normalize(i.ws - _WorldSpaceCameraPos); half toward = saturate(dot(v, sun.direction) * 0.75 + 0.25); toward *= toward * toward; half most = max(c.r, max(c.g, c.b));
                lit += c * lerp(half3(1, 1, 1), c / max(most, 0.02), 0.55) * half3(1.12, 1.04, 0.92) * rays * (i.c.a * 0.44 * toward); if (!stem) lit += tgNightBloom(c, i.ws, 1);
                return half4(tgSafe(townAir(lit, i.ws)), 1);
            }
            ENDHLSL
        }
    }
}
