// Together: the flowers and small plants of the land, whole ones (World/Blossoms.cs; made by Art/overhaul/flowers). The graphics card draws them from a list.
// A corner knows where on its petal or leaf it is, and what that is made of; veins, folds of silk, the fine darker line round a petal are painted here, and
// each goes away before it is finer than a dot of the picture. The light comes through what is thin. Close by a petal has its own light and shade; the
// further off, the more a whole field is lit as one thing.
Shader "Together/Blossom"
{
    Properties { [HideInInspector] _BlBand ("", Vector) = (2.7, 3.7, 8.8, 11.2) [HideInInspector] _BlFar ("", Vector) = (22, 27, 0, 0) [HideInInspector] _BlNow ("", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+5" }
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
            #include "WonderGlow.hlsl"
            #include "Tread.hlsl"
            #define UNITY_INDIRECT_DRAW_ARGS IndirectDrawIndexedArgs
            #include "UnityIndirect.cginc"
            CBUFFER_START(UnityPerMaterial)
                float4 _BlBand, _BlFar; float _BlNow;      // where the full shape goes (from, to) and where the middle one does; where the far one does; now, in seconds
            CBUFFER_END
            // own: which way it is turned, how big (0 to 2), its rank, its luck; tint: the color of its petals, how light it is (0 to 2); slope: how the ground rises there; reach under 0: it floats
            struct Plant { float3 at; uint own, tint, slope; float born, reach; };
            StructuredBuffer<Plant> _Plants; StructuredBuffer<uint> _Pick;
            float4 bl4(uint u) { return float4(u & 255, u >> 8 & 255, u >> 16 & 255, u >> 24) / 255.0; }

            struct A { float3 p : POSITION; float4 n : NORMAL; half4 c : COLOR; float4 k : TEXCOORD0; float4 h : TEXCOORD1; };      // n.w: how much it flutters; c.a: how thin; k: across it, along it, what it is, how much of the plant's own tint it takes; h: the middle of the flower it belongs to, and how tall the plant is
            struct V { float4 cs : SV_POSITION; centroid float3 ws : TEXCOORD0; centroid half4 n : TEXCOORD1; centroid half4 c : COLOR; centroid float2 uv : TEXCOORD2; nointerpolation half4 k : TEXCOORD3; centroid half up : TEXCOORD4; };      // n.w: how much of its own light it has; k: what it is, from and to which of a dot's parts are drawn, its luck

            V vert(A i, uint id : SV_InstanceID)
            {
                InitIndirectDrawArgs(0); V o = (V)0; o.cs = float4(2, 2, 2, 1); uint pick = _Pick[GetIndirectInstanceID_Base(id)]; Plant q = _Plants[pick & 0xffffff]; uint look = pick >> 24 & 3; float later = (pick >> 26) / 32.0;
                float d = distance(q.at, _TgFloraEye); float4 own = bl4(q.own), tint = bl4(q.tint), band = _BlBand * later; float reach = abs(q.reach); bool afloat = q.reach < 0;
                float full = 1 - smoothstep(band.x, band.y, d), mid = 1 - smoothstep(band.z, band.w, d), last = 1 - smoothstep(_BlFar.x * later, _BlFar.y * later, d); half2 parts = look == 0 ? half2(0, full) : look == 1 ? half2(full, mid) : look == 2 ? half2(mid, last) : half2(last, 1); if (parts.y - parts.x < 0.004) return o;
                // every one stands at its full height, always. Far enough out to be a few dots of the picture, fewer stand for many, each a little broader; one that goes, goes in its place, by how much of a dot it covers
                float few = 1 - 0.72 * smoothstep(0.55, 0.92, d / reach), there = saturate((few * 1.10 - own.z) / 0.10) * (1 - smoothstep(0.90, 0.985, d / reach + 0.05 * (own.w - 0.5))) * smoothstep(0, 0.45, _BlNow - q.born); parts *= there; if (parts.y - parts.x < 0.004) return o;
                float size = own.y * 2, away = smoothstep(12, 64, d), tall = max(i.h.w, 0.05); int kind = (int)(i.k.z * 255.0 / 8.0 + 0.5); bool still = i.n.w < -0.5;      // (still: a stone, a shell, driftwood: no wind moves it, and it is as big from afar as it is)
                float3 mid_ = i.h.xyz, p = mid_ + (i.p - mid_) * (1 + (still ? 0 : 0.85) * away); float wide = still ? 1 : lerp(1.30, 1, few); p.xz *= wide; mid_.xz *= wide; p *= size; mid_ *= size;
                float sn, cs; sincos(own.x * 6.2831853, sn, cs); float2 slope = (float2(q.slope & 65535, q.slope >> 16) / 65535.0 - 0.5) * 8; if (afloat) slope = 0;
                p = float3(p.x * cs + p.z * sn, p.y, -p.x * sn + p.z * cs); p.y += dot(p.xz, slope); mid_ = float3(mid_.x * cs + mid_.z * sn, mid_.y, -mid_.x * sn + mid_.z * cs); mid_.y += dot(mid_.xz, slope);
                float3 n = float3(i.n.x * cs + i.n.z * sn, i.n.y, -i.n.x * sn + i.n.z * cs), head = q.at + mid_, ws = q.at + p; float up = still ? 0 : saturate(i.h.y / tall), high = tall * size;
                // (a stem is never thinner than about a dot of the picture)
                float dot_ = d * 2 / (abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y); if (kind == 0) ws += n * clamp(0.50 * dot_ - 0.0016, 0, 0.007);
                float gust = tgGust(head.xz);
                if (!afloat && !still)
                {
                    // it leans over with the grass round whoever walks there; a flower goes with the wind as one thing, its petals only tremble a little
                    float2 tread = tgTread(q.at); float over = dot(tread, tread), bow = up * mid_.y; ws.xz += tread * (0.78 * bow * up); ws.y -= over * 0.60 * bow * up;
                    float3 bend = tgWind(head, up * up * 0.24 * min(high, 1.35), 0, own.w); ws += bend; ws.y -= dot(bend.xz, bend.xz) * 0.8 / max(high, 0.15) * up; ws += tgFlutter(ws, max(i.n.w, 0) * 0.0052 * size * (1 - away), gust);
                }
                half3 c = i.c.rgb * lerp(half3(1, 1, 1), tint.rgb, i.k.w); if (kind >= 1 && kind <= 3) c *= lerp(half3(1.05, 0.96, 0.90), half3(0.96, 0.99, 1.08), own.w); else if (kind == 4 || kind == 5) c *= lerp(half3(1.10, 1.03, 0.80), half3(0.90, 0.99, 1.06), own.w); else if (kind == 9) c *= lerp(half3(1.10, 1.03, 0.88), half3(0.93, 0.99, 1.05), own.w);      // (9: a leaf of a clipped hedge)
                o.c = half4(srgb(saturate(c)) * (tint.a * 2) * (1 + 0.08 * (gust - 0.4) * up), i.c.a); if (kind == 7) o.c.rgb = srgb(i.c.rgb);
                o.n = half4(n, 1 - smoothstep(3, 26, d)); o.uv = i.k.xy; o.k = half4(kind, parts, own.w); o.up = kind >= 1 && kind <= 3 ? max(up, 0.6) : up * 0.8; o.ws = ws; o.cs = TransformWorldToHClip(ws); return o;
            }

            // what is painted on it. u: -1 to 1 across, v: 0 at its foot to 1 at its tip; w: how much of either a dot of the picture covers
            half3 painted(half3 c, int kind, float2 uv, float luck)
            {
                float u = uv.x * 2 - 1, v = uv.y, a = abs(u); float2 w = float2(fwidth(uv.x) * 2, fwidth(uv.y)); float ws = fwidth(v * 7 - a * 1.5); half fine = 1 - smoothstep(0.03, 0.10, w.x), some = 1 - smoothstep(0.10, 0.34, max(w.x, w.y));
                if (kind == 1) { half s = tn2(float2(u * 7 + 20 + luck * 31, v * 2.2)) * 0.6 + tn2(float2(u * 17 + 40 + luck * 17, v * 3 + 7)) * 0.4; c *= 1 + (0.44 * s - 0.20) * some; }      // crumpled silk
                else if (kind == 2) { half g = (1 - smoothstep(0, 0.13, abs(a - 0.36))) * smoothstep(0.02, 0.30, v); c *= 1 - 0.14 * g * fine; c *= 1 + (0.14 * tn2(float2(u * 9 + 11 + luck * 23, v * 2)) - 0.06) * some; }      // two long folds
                else if (kind == 3) c *= 0.90 + 0.18 * v;
                else if (kind == 4)      // a leaf: its middle vein, the ones that go off to its sides, the green swelling between them
                {
                    half m = 1 - smoothstep(0.02, 0.09, a); float s = frac(v * 7 - a * 1.5 + 8); half vein = (1 - smoothstep(0.02, 0.11, min(s, 1 - s))) * (1 - smoothstep(0.7, 1, a)) * (1 - smoothstep(0.10, 0.35, ws));
                    c *= 1 + 0.11 * (s - 0.5) * (1 - smoothstep(0.25, 0.6, ws)); c = lerp(c, c * 1.28 + 0.012, saturate(0.45 * vein + 0.75 * m * (1 - v) * some));
                }
                else if (kind == 5) { c *= 1 + 0.06 * sin(u * 15) * fine; c = lerp(c, c * 1.2, (1 - smoothstep(0.02, 0.12, a)) * 0.6 * some); }
                else if (kind == 6) c *= 1 + (0.40 * tn2(float2(uv.x * 40, v * 9)) - 0.20) * fine;
                else if (kind == 8) c *= 1 + (0.12 * tn2(float2(uv.x * 26, v * 5)) - 0.05) * some;
                // the line round it: the same color, deeper
                if (kind >= 1 && kind <= 5) { half e = max(smoothstep(0.80, 0.98, a), smoothstep(0.93, 1.0, v) * 0.7) * some; c = lerp(c, c * c * 0.75, e * 0.60); }
                return c;
            }

            half4 frag(V i, bool front : SV_IsFrontFace, out uint parts : SV_Coverage) : SV_Target
            {
                parts = 15; if (i.k.z - i.k.y < 0.998) { parts = tgParts(i.cs.xy, i.k.y, i.k.z > 0.998 ? 1.01 : i.k.z); if (parts == 0) discard; }
                int kind = (int)(i.k.x + 0.5); bool hedge = kind == 9; half3 c = painted(i.c.rgb, hedge ? 4 : kind, i.uv, i.k.w), n = tgUnit(i.n.xyz, float3(0, 1, 0)); if (!front && !hedge) n = -n;
                half3 soft = hedge ? normalize(n + half3(0, 0.15, 0)) : normalize(lerp(half3(0, 1, 0), n, 0.18 + 0.50 * i.n.w) + half3(0, 0.12, 0)), light = townLight(i.ws, soft, i.cs), lit = c * light;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws), i.ws, half4(1, 1, 1, 1)); half3 rays = sun.color * townClouded * sun.shadowAttenuation, v = normalize(i.ws - _WorldSpaceCameraPos);
                // the sun through it: from behind it glows in its own color, deeper and warmer; and most of all where one looks toward the sun
                half behind = saturate(-dot(n, sun.direction)) * i.n.w, toward = saturate(dot(v, sun.direction) * 0.75 + 0.25); toward *= toward * toward; half top = max(c.r, max(c.g, c.b)); half3 deep = c * lerp(half3(1, 1, 1), c / max(top, 0.02), 0.55) * half3(1.12, 1.04, 0.92);
                lit += deep * rays * (i.c.a * (hedge ? 0.30 * toward : 0.42 * behind + 0.44 * toward));
                lit += tgNightBloom(c, i.ws, i.up);      // (some nights the old woods' flowers glow)
                if (kind == 7) lit = max(lit, c * 1.65);
                return half4(tgSafe(townAir(lit, i.ws)), 1);
            }
            ENDHLSL
        }
    }
}
