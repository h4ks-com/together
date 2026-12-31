// Together: the grass of the land, blade by blade (World/Grass.cs). GrassGrow.compute has laid out every blade that can be seen (GrassBlade.hlsl:
// where, how tall, how it leans, its colors); here each is given its shape and its light. A blade is a ribbon that bows over in an arc and
// never stretches; one in some dozens is a stalk with a head of seeds. It is deep and cool at the root, where the others stand round it, and
// pale at the tip; a low sun shines through it gold-green; and as a gust rolls over the meadow the light runs along its back like light on silk.
// Further off it is never thinner than a dot of the picture, and it draws together with its neighbors and with the ground (GrassFar.hlsl).
Shader "Together/Grass"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+6" }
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
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_local_vertex _ _GR_PLAIN
            #include "TownLight.hlsl"
            #include "Wind.hlsl"
            #include "GrassFar.hlsl"
            #include "GrassBlade.hlsl"
            #define UNITY_INDIRECT_DRAW_ARGS IndirectDrawIndexedArgs
            #include "UnityIndirect.cginc"
            StructuredBuffer<GrPacked> _GrBlades;      // (what GrassGrow has found)
            StructuredBuffer<float4> _GrTiles;         // (_GR_PLAIN: squares of 32 by 32 places, the first of them and its lot)
            float4 _GrDraw;                            // how many joints a blade has here (6, 3, 1); from where to where it goes over into half as many (m); how much nearer things look than on a plain view

            struct V { float4 cs : SV_POSITION; centroid half4 c : TEXCOORD0; centroid half4 own : TEXCOORD1; centroid float3 ws : TEXCOORD2; };      // c: lit and with the air before it, a: how far over to its edge; own: its color for the lamps near by, and how much they matter

            // how far up a stalk its joints sit (they crowd in its head), and how wide it is there
            float2 seedy(float u) { float2 a = u < 0.334 ? float2(0, 0.70) : u < 0.667 ? float2(0.70, 0.86) : float2(0.86, 1); float f = u < 0.334 ? u * 3 : u < 0.667 ? u * 3 - 1 : u * 3 - 2; float w = u < 0.334 ? 0.55 : u < 0.5 ? lerp(0.55, 2.1, f * 2) : u < 0.667 ? 2.1 : lerp(2.1, 0.2, f); return float2(lerp(a.x, a.y, f), w); }
            // clover: a round leaf (or a head of flowers) on a thin stem
            float2 leafy(float u, float high) { float a = u * 6, h = min(0.40, 0.030 / max(high, 0.02)); return a < 2 ? float2(a * 0.5 * (1 - h), 0.34) : a < 3 ? float2(1 - h * lerp(1, 0.66, a - 2), lerp(0.34, 2.0, a - 2)) : a < 4 ? float2(1 - h * lerp(0.66, 0.36, a - 3), lerp(2.0, 2.7, a - 3)) : a < 5 ? float2(1 - h * lerp(0.36, 0.10, a - 4), lerp(2.7, 2.0, a - 4)) : float2(1 - h * lerp(0.10, 0, a - 5), lerp(2.0, 0.7, a - 5)); }
            static float2 grAhead = float2(1, 0);      // (level, from the eye to the blade: a leaf or a flower lies open to the sky)
            // a spot on the middle of the blade, from its foot (up, 0 to 1), and w: how wide it is there (1: all it has)
            float4 at(GrBlade b, float up)
            {
                float head = 0, w = saturate(1.10 * (1 - up * up * up)) * (0.72 + 0.28 * saturate(up * 4)); if (b.stalk > 0.5) { float2 s = seedy(up); up = s.x; w = s.y; } else if (b.stalk > 0.2) { float2 s = leafy(up, b.high); up = s.x; w = s.y; float h = min(0.40, 0.030 / max(b.high, 0.02)); if (up > 1.001 - h) { head = (up - 1 + h * 0.5) * b.high; up = 1 - h * 0.6; } }
                float over = max(length(b.lean), 0.04), a = over * 0.16, k = over * 0.84; float2 way = b.lean / max(length(b.lean), 1e-4); if (dot(b.lean, b.lean) < 1e-8) way = float2(1, 0);
                float r = b.high / k; float2 p = way * (r * (cos(a) - cos(a + k * up))); p += grAhead * (head * (b.stalk > 0.4 ? 0.6 : 1)); return float4(p.x, r * (sin(a + k * up) - sin(a)) + head * (b.stalk > 0.4 ? 0.85 : 0.35), p.y, w);
            }

            V vert(uint vid : SV_VertexID, uint iid : SV_InstanceID)
            {
                V o = (V)0; o.cs = float4(2, 2, 2, 1); GrBlade b; uint corner;
            #if defined(_GR_PLAIN)
                uint per = _GrDraw.x > 1 ? (uint)_GrDraw.x * 2 + 2 : 3, one = vid / per; corner = vid % per; float4 tile = _GrTiles[iid]; if (!grGrow((int2)round(tile.xy) + int2(one & 31, one >> 5), (int)(tile.z + 0.5), b)) return o;
            #else
                InitIndirectDrawArgs(0); b = grOpen(_GrBlades[GetIndirectInstanceID(iid)]); corner = GetIndirectVertexID(vid);
                // (a tuft from far off: five blades about its middle, the four others coming out from the first by and by)
                if (_GrDraw.y < 0)
                {
                    uint n = corner / 3; corner %= 3; float out_ = smoothstep(48, 100, distance(_WorldSpaceCameraPos, b.foot) * _GrDraw.w), turn = 6.2832 * frac(b.face + n * 0.382), l = b.stalk * 6 * sqrt(n / 4.5); float2 o = float2(cos(turn), sin(turn)); b.stalk = 0;
                    if (n > 0) { b.here *= out_; b.foot.xz += o * l; b.foot.y -= dot(b.n, o) * l / sqrt(max(1 - dot(b.n, b.n), 0.2)); b.high *= 0.70 + 0.42 * frac(b.luck * 7.3 + n * 0.618); b.lean += o * 0.22; b.luck = frac(b.luck + n * 0.382); }
                }
            #endif
                float joints = _GrDraw.x, up = (corner >> 1) / joints, edge = joints < 2 && corner > 1 ? 0 : (corner & 1) * 2.0 - 1;      // (the plainest is one triangle; the others end in the narrowest of edges)
                float3 eye = _WorldSpaceCameraPos - b.foot; float d = max(length(eye), 0.05), far = grFar(d); half3 v = (half3)(eye / d);
                // ---- its width: never less than a dot of the picture and a bit, and somewhat more where few stand for many; turned a little to the eye, so that none is seen on edge
                float dot_ = d * 2 / (abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y), wide = max(b.wide * lerp(0.60, 1, smoothstep(1.0, 8.0, d)), dot_ * (1.25 + 0.95 * saturate(d / 140)) * (0.75 + 0.5 * b.luck) * (b.stalk > 0.5 ? 0.6 : 1)) * saturate(b.high * 14) * b.here; grAhead = -normalize(eye.xz + 1e-4); far = max(far, 0.6 * (1 - b.here));
                float2 look = float2(cos(b.face * 6.2832), sin(b.face * 6.2832)), side = float2(-look.y, look.x), flat_ = normalize(float2(-v.z, v.x) + 1e-5); float2 own = side; if (dot(side, flat_) < 0) flat_ = -flat_; side = normalize(lerp(side, flat_, saturate(0.28 + d / 14) * 0.92) + 1e-6);
                // ---- its shape; toward where the plainer blades begin its joints move onto the plainer one's
                float4 p = at(b, up); float m = _GrDraw.z > 0 ? smoothstep(_GrDraw.y, _GrDraw.z, d * _GrDraw.w) : 0;
                if (m > 0 && joints > 1) { float half_ = joints > 4 ? 3 : 1, u = up * half_, lo = floor(min(u, half_ - 0.01)); p = lerp(p, lerp(at(b, lo / half_), at(b, (lo + 1) / half_), u - lo), m); }
                float over = length(b.lean), angle = over * (0.16 + 0.84 * up); float2 way = b.lean / max(over, 1e-3); float3 along = float3(way.x * sin(angle), cos(angle), way.y * sin(angle));
                // (and however it is turned, one sees nearly a dot of it all along: nothing in the grass is finer than the picture)
                float3 off = float3(side.x, 0, side.y) * (edge * wide * 0.5 * p.w), across = cross(along, (float3)v); across /= max(length(across), 1e-3); float seen = dot(off, across); off += across * ((seen < 0 ? -1 : 1) * max(0, dot_ * lerp(0.58, 0.42, up) * b.here * abs(edge) - abs(seen)));
                float3 ws = b.foot + p.xyz + off; ws.y -= min(0.03, 0.2 * b.high);
                // ---- its colors: from the cool deep up into its own green and the pale of its tip, by how far it stands out over the others
                half high = saturate(p.y / b.canopy), deep = smoothstep(-0.05, 0.92, high), wave = grWave(b.foot.xz, b.gust, d); half3 to = _MainLightPosition.xyz; b.low = grHour(b.low, to); b.tip = grHour(b.tip, to); b.mean = grHour(b.mean, to); if (b.stalk > 0.4 && b.stalk < 0.5) b.tip = lerp(b.mean * 0.8, b.tip, smoothstep(0.34, 0.5, up)); half3 pale = b.tip * half3(1.62, 1.34, 0.96) + half3(0.016, 0.024, 0);
                half3 c = lerp(b.low, b.tip * half3(0.72, 0.88, 0.98), smoothstep(0.0, 0.62, high * 0.65 + up * 0.35)); c = lerp(c, b.tip, smoothstep(0.35, 0.80, up)); c = lerp(c, pale, saturate(up * up * up * 0.75 + wave * 0.55 * up));      // (deep, its own green, lime)
                // ---- its light: the ground's own, dimmer and bluer the deeper; and a little more on what turns to the sun, rounded from edge to edge
                half3 n = half3(b.n.x, 0, b.n.y); n.y = sqrt(saturate(1 - dot(n.xz, n.xz))); n = normalize(lerp(n, half3(0, 1, 0), smoothstep(0.966, 0.985, n.y) * _TgCel.x));
                float3 lit = lerp(ws, b.foot, far) + float3(0, 0.08 + 0.15 * far, 0); Light sun = GetMainLight(TransformWorldToShadowCoord(lit), lit, half4(1, 1, 1, 1)); sun.color *= tgCloud(b.foot); half3 raw = sun.color * sun.shadowAttenuation, fill = grFill(n), straight = grSun(n, sun.direction, sun.color, sun.shadowAttenuation), fire = tgFire(b.foot, n);
                half3 face = normalize(cross((half3)along, half3(own.x, 0, own.y)) + 1e-4); face *= face.y < 0 ? -1 : 1; face = normalize(face + half3(own.x, 0, own.y) * (edge * 0.65) + half3(0, 0.35, 0));
                half turned = dot(face, sun.direction), round_ = lerp(0.74 + 0.46 * saturate(turned * 0.55 + 0.5), 1, far);
                half3 near = c * townCeiling(fill * lerp(half3(0.40, 0.54, 0.66), half3(1, 1, 1), deep) + straight * (lerp(0.16, 1, deep) * round_) + fire * deep);
                half2 through2 = half2(dot(face, sun.direction), dot(face, v)); half back = saturate(-through2.x * through2.y * 3.2);      // (the sun on its one side and the eye on the other: it glows)
                near += b.tip * GrThrough * half3(1.12, 1.08, 0.62) * raw * ((grThrough(v, sun.direction) * (0.10 + 0.90 * up) + back * 0.42 * up) * deep) + grSilk(c, n, v, sun.direction, raw, wave) * (deep * up * (0.7 + 0.5 * round_));
                half3 all = grMeadow(b.mean, townCeiling(fill + straight + fire), n, v, sun.direction, raw, wave) * lerp(1, lerp(0.62, 1.24, up), grBody(b.canopy * 0.8, d)) * grTufts(b.foot.xz, b.canopy, d);      // (a tuft far off: its foot in shade, its top in the light)
                c = lerp(near, all, far);
                c += b.tip * (b.glow * up * up * (1.6 - far));      // (the embers in the grass round the Kiln)
                half4 air = tgAirAt(ws); o.c = half4(lerp(c, air.rgb, air.a), edge); o.own = half4(lerp(b.low, b.tip, up), saturate(1.6 - d / 40) * lerp(0.35, 1, deep)); o.ws = b.foot; o.cs = TransformWorldToHClip(ws); return o;
            }
            half4 frag(V i) : SV_Target
            {
                // (close by: the fold along its middle, one half a little deeper than the other)
                half w = fwidth(i.c.a), close_ = saturate((0.62 - w) * 3), fold = smoothstep(-0.30, 0.30, i.c.a), vein = 1 - smoothstep(0.0, 0.22 + w, abs(i.c.a)); half3 c = i.c.rgb * (1 + close_ * (0.24 * (fold - 0.5) + 0.12 * vein));
            #if defined(_ADDITIONAL_LIGHTS)
                UNITY_BRANCH if (i.own.a > 0)
                {
                    uint count = GetAdditionalLightsCount(); half3 lamps = 0; InputData inputData = (InputData)0; inputData.positionWS = i.ws; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs); inputData.positionCS = i.cs;
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, i.ws + float3(0, 0.12, 0), half4(1, 1, 1, 1)); lamps += townDiffuse(l, half3(0, 1, 0));
                    LIGHT_LOOP_END
                    c += i.own.rgb * min(lamps, 1.3) * i.own.a;
                }
            #endif
                return half4(tgSafe(c), 1);
            }
            ENDHLSL
        }
    }
}
