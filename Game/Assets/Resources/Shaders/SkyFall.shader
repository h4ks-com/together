// Together: what is in the air of the big land (World/Weather.cs): snowflakes, rain, blown sand, embers; petals, leaves and dandelion seeds on the
// wind, each a painted thing of its own from close by; pollen that only shows against the light; fireflies, and the slow lights of the old woods.
// What shines of itself comes over three seconds and goes over four, each in its own time: none of it blinks.
// One cloud of specks around whoever looks: each keeps its own place in the world as they walk and comes round again on the
// other side of a box, so nothing is made or thrown away.
Shader "Together/SkyFall"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 0.9) _Box ("Box", Vector) = (36, 22, 36, 0) _Shift ("Shift", Vector) = (0, 0, 0, 0) _Way ("Way it falls (m/s)", Vector) = (0, -1, 0, 0)
        _Look ("Size, stretch, sway, how round", Vector) = (0.03, 0, 0.4, 1) _Much ("Share there, nearest, glow, blink", Vector) = (1, 0.4, 0, 0) _Low ("Keeps to: from, to (m over the ground), the ground", Vector) = (-1000, 1000, 0, 0)
        _Shape ("0 a speck, 1 petal, 2 leaf, 3 seed, 4 pollen, 5 firefly, 6 light of the old woods", Float) = 0 _Some ("How many of them there ever are", Float) = 1 _TreeN ("Falls from trees", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WonderGlow.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint; float4 _Box, _Shift, _Way, _Look, _Much, _Low; float _Shape, _Some, _TreeN;
            CBUFFER_END
            half3 tgSafeOut(half3 c) { return min(max(c, 0.0), 8.0); }
            float4 _TgBlossoms[4];      // the cherries near by: where each stands, and how much of its petals there is (it comes and goes over seconds)
            struct A { float4 p : POSITION; float4 r : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; half4 own : TEXCOORD1; };      // (own: xyz its own chances; w how much the sun shines through it)

            // a light that breathes: up over three seconds or more, a while, down over four or more, and dark. Each in its own time
            float breath(float t, float own, float at) { float x = frac(t / (11.0 + 7.0 * own) + at); return smoothstep(0, 0.29, x) * (1 - smoothstep(0.36, 0.80, x)); }
            // the way the light comes through something thin when one looks toward the sun
            half through(float3 look, float3 sun) { half k = saturate(dot(look, sun) * 0.5 + 0.5); k *= k; return k * k * k; }

            V vert(A i)
            {
                V o; float3 eye = _WorldSpaceCameraPos, box = _Box.xyz; float t = _Time.y; int shape = (int)(_Shape + 0.5); o.own = half4(i.r.xyz, 0); Light sun = GetMainLight();
                float3 at = i.p.xyz * box + _Shift.xyz; at += _Look.z * float3(sin(t * (0.7 + i.r.x) + i.r.y * 6.28), 0.35 * sin(t * (0.9 + i.r.z) + i.r.x * 6.28), cos(t * (0.6 + i.r.y) + i.r.z * 6.28));
                float3 off = frac((at - eye) / box + 0.5) - 0.5; float3 ws = eye + off * box; half a; float down = 0;
                UNITY_BRANCH if (_TreeN > 0.5)
                {
                    // from the crown of a cherry to the grass, where it lies a while
                    float4 tree = _TgBlossoms[(int)min(i.r.w * 4, 3)]; float f = frac(t / (15.0 + 9.0 * i.p.x) + i.p.y), go = saturate(f * 1.28), s, c; sincos(i.p.z * 6.2832, s, c); float2 from = tree.xz + float2(s, c) * (sqrt(i.r.x) * 2.5);
                    ws.xz = from + _Way.xz * (go * (2.5 + 3.0 * i.r.y)) + 0.45 * (1 - go * go) * float2(sin(t * (0.5 + 0.4 * i.r.x) + i.r.y * 6.28), cos(t * (0.45 + 0.4 * i.r.z) + i.r.x * 6.28)) * smoothstep(0, 0.2, go);
                    float g = tgNearGround(ws.xz, tree.y) + 0.025; ws.y = lerp(tree.y + 2.6 + 2.0 * i.r.z, g, go * (0.75 + 0.25 * go)); down = smoothstep(0.93, 1, go); float d0 = distance(ws, eye);
                    a = tree.w * smoothstep(0, 0.09, f) * (1 - smoothstep(0.90, 1, f)) * smoothstep(_Much.y, _Much.y + 1.2, d0) * (1 - smoothstep(26, 40, d0));
                }
                else
                {
                    UNITY_BRANCH if (shape >= 5)
                    {
                        // over the grass, however the land lies, and gathered in drifts
                        float g = tgNearGround(ws.xz, _Low.z); ws.y = g + lerp(_Low.x, _Low.y, i.r.y * i.r.y) + 0.22 * sin(t * (0.31 + 0.2 * i.r.x) + i.r.z * 6.28); off.y = 0;
                    }
                    float d1 = distance(ws, eye); a = saturate((0.5 - max(abs(off.x), max(abs(off.y), abs(off.z)))) * 7) * smoothstep(_Much.y, _Much.y + 1.2, d1);
                    if (shape == 0) { a *= step(i.r.w, _Much.x); float over = ws.y - _Low.z; a *= smoothstep(_Low.x, _Low.x + 0.6, over) * (1 - smoothstep(_Low.y * 0.6, _Low.y, over)); }
                    else if (shape < 5) { float over = ws.y - tgNearGround(ws.xz, _Low.z); a *= saturate((_Much.x * _Some - i.r.w) * 8) * smoothstep(_Low.x, _Low.x + 0.6, over) * (1 - smoothstep(_Low.y * 0.6, _Low.y, over)); }
                    else a *= step(i.r.w, _Some) * _Much.x * smoothstep(0.34, 0.62, tgW2(ws.xz / 14.0 + 3)) * breath(t * (shape == 6 ? 0.7 : 1), i.r.x, i.r.z);
                }
                float d = distance(ws, eye), size = _Look.x * (0.6 + 0.8 * i.r.z), least = d * 0.0009; if (size < least) { a *= size / least; size = least; }      // (what would be finer than a dot of the picture is paler, not brighter)
                float3 look = (ws - eye) / max(d, 1e-3), up, side;
                if (_Look.y > 0) { up = normalize(_Way.xyz - look * dot(_Way.xyz, look) + 1e-4); side = normalize(cross(look, up)); }
                else { side = normalize(cross(look, float3(0, 1, 0.01))); up = cross(side, look); }
                if (_Much.w > 0 && shape == 0) a *= breath(t, i.r.x, i.r.y);
                half shade = 1; half3 lit = SampleSH(half3(0, 1, 0)) + sun.color * (0.25 + 0.45 * saturate(sun.direction.y)); half thru = through(look, sun.direction);
                if (shape >= 1 && shape <= 3)
                {
                    // it turns over slowly as it goes, never quite edge on, and lies flat at last; each has its own paint
                    float turn = i.r.x * 6.28 + 0.9 * sin(t * (0.35 + 0.3 * i.r.y) + i.r.z * 6.28), over_ = cos(t * (0.5 + 0.5 * i.r.y) + i.r.x * 9) * (1 - down); if (shape == 3) { turn = 0.35 * sin(t * 0.4 + i.r.x * 6.28); over_ = 1; }
                    float s, c; sincos(turn, s, c); float3 a0 = side * c + up * s, a1 = up * c - side * s; a0 = normalize(lerp(a0, float3(c, 0, s), down)); a1 = normalize(lerp(a1, float3(-s, 0, c), down)); side = a0 * (0.45 + 0.55 * over_ * over_); up = a1; shade = 0.90 + 0.16 * i.r.z;
                    lit = SampleSH(half3(0, 1, 0)) + sun.color * (0.30 + 0.40 * saturate(sun.direction.y)); o.own.w = thru;
                }
                else if (shape == 4) { a *= 0.10 + 0.90 * thru; lit = SampleSH(half3(0, 1, 0)) * 0.6 + sun.color * (0.35 + 0.9 * thru); }
                else lit = lerp(lit, half3(1, 1, 1), saturate(_Much.z));
                ws += (side * (i.uv.x - 0.5) + up * (i.uv.y - 0.5) * (1 + _Look.y)) * size * 2 * step(0.004, a);
                half3 tint = _Tint.rgb; if (shape == 6) tint = tgWoodHue(ws.xz) * 1.1; else if (shape == 5) tint = lerp(tint, half3(1, 0.86, 0.40), i.r.y * 0.55);
                o.c = half4(tint * shade * lit * (1 + _Much.z * 1.6), _Tint.a * a); o.uv = i.uv; o.cs = TransformWorldToHClip(ws); return o;
            }

            // how much of a dot lies inside a shape. e: how far inside its edge; w: how much that changes from one dot to the next
            half inside(float e, float w) { return saturate(e / max(w, 1e-4) + 0.5); }
            half4 frag(V i) : SV_Target
            {
                int shape = (int)(_Shape + 0.5); float2 p = i.uv * 2 - 1; float r = length(p), fine = length(fwidth(p)); half a; half3 c = i.c.rgb;
                if (shape == 0) { a = lerp(saturate(1 - abs(p.x)) * saturate(sin(i.uv.y * 3.14159)), smoothstep(1, 0.55, r), _Look.w); }
                else if (shape == 1)
                {
                    // a cherry's petal: narrow where it sat, broad and notched at the tip, blushing toward its foot, with faint veins
                    float y = (p.y + 1) * 0.5, w = 0.74 * pow(saturate(y), 0.52) * sqrt(saturate(1 - pow(saturate((y - 0.42) / 0.58), 2.6))), notch = 0.95 - 0.11 * smoothstep(0.20, 0, abs(p.x));
                    float e = min(w - abs(p.x), (notch - y) * 1.6); a = inside(e, fine * 0.8); half detail = 1 - smoothstep(0.10, 0.35, fine);
                    half vein = smoothstep(0.75, 1, cos(p.x / max(w, 0.1) * 11)) * (1 - y) * detail; c *= lerp(half3(1.02, 0.66, 0.74), half3(1.02, 0.985, 0.99), smoothstep(0.05, 0.75, y)); c *= 1 - 0.10 * vein; c *= 1 + 0.12 * p.x * (i.own.x * 2 - 1) - 0.14 * smoothstep(0.55, 1, abs(p.x) / max(w, 0.1)) * detail;
                    c += _MainLightColor.rgb * half3(1.0, 0.62, 0.60) * (i.own.w * 0.55);
                }
                else if (shape == 2)
                {
                    // a leaf: pointed, bowed a little to one side, with a rib and side veins; from green through gold to rust, each its own
                    float y = p.y, bow = 0.10 * (1 - y * y) * (i.own.x * 2 - 1), x = p.x - bow, w = 0.46 * pow(saturate(1 - pow(abs(y * 1.12 + 0.06), 2.1)), 0.85) * (1 - 0.22 * y); half detail = 1 - smoothstep(0.10, 0.35, fine);
                    a = max(inside(w - abs(x), fine * 0.8) * step(0.01, w), inside(0.035 - abs(x), fine) * step(y, -0.7)); half rib = smoothstep(0.05, 0.015, abs(x)), side_ = smoothstep(0.80, 1, sin((y - abs(x) * 0.9) * 19)) * step(abs(x), w);
                    half3 own = i.own.y < 0.45 ? lerp(half3(1.10, 0.92, 0.42), half3(0.62, 0.90, 0.40), i.own.y / 0.45) : lerp(half3(1.10, 0.92, 0.42), half3(1.18, 0.55, 0.32), (i.own.y - 0.45) / 0.55); c *= own * 1.25; c *= 1 + (0.22 * rib + 0.10 * side_) * detail - 0.12 * step(0, x) * detail;
                    c += _MainLightColor.rgb * own * half3(0.9, 0.62, 0.25) * (i.own.w * 0.5);
                }
                else if (shape == 3)
                {
                    // a dandelion's seed: a parachute of fine hairs over a stalk. From further than one can see hairs it is a pale breath of the same strength
                    float2 q = p - float2(0, 0.28); float l = length(q), an = atan2(q.x, q.y + 1e-5); float hairs = 0.5 + 0.5 * cos(an * 15 + sin(l * 9) * 0.25), thin = lerp(smoothstep(0.80, 1, hairs), 0.20, smoothstep(0.02, 0.10, fine));
                    float dome = smoothstep(0.70, 0.60, l) * smoothstep(-0.35, 0.05, q.y + l * 0.4); a = dome * (thin * 0.85 + 0.10) + inside(0.022 - abs(p.x), fine) * step(p.y, 0.28) * step(-0.72, p.y) * 0.7 + inside(0.055 - length((p + float2(0, 0.78)) * float2(1, 0.45)), fine) * 0.9; a = saturate(a) * (1 - smoothstep(0.92, 1, r));
                    c = lerp(c, half3(0.45, 0.33, 0.20) * dot(c, 0.4), inside(-0.62 - p.y, fine)); c += _MainLightColor.rgb * half3(1, 0.86, 0.62) * (i.own.w * 0.9);
                }
                else if (shape == 4) { a = saturate(1 - r); a = a * a * (3 - 2 * a); a *= a; }
                else { float g = saturate(1 - r); a = g * g * g * 0.42 + (shape == 5 ? smoothstep(0.20, 0.02, r) * 0.75 * (1 - smoothstep(0.10, 0.32, fine)) : g * g * 0.16); }      // (a wide soft light, and in a firefly the little lamp itself)
                return half4(tgSafeOut(c), i.c.a * a);
            }
            ENDHLSL
        }
    }
}
