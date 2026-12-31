// Together: water to sit beside. Pale turquoise over the sand, emerald, then ultramarine; the bottom seen through it, bent by the waves, with a
// soft net of light on it; waves of many lengths whose crests let light through; the sky of the moment lying on it, and the shores, trees and ships that
// stand round it; toward the sun or the moon a broad soft road. On a shore the sea comes in with a hem of foam, thins to lace and draws back over
// wet sand. A river's ripples and threads of light run with it and trail behind its stones. Looked at from below it is the bright rippling ceiling it is.
// Nothing here glitters: every wave, thread and patch is gone before it is as fine as a dot of the picture (TogetherWater.hlsl), and all of it is slow.
Shader "Together/Water"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.55, 0.88, 0.90, 1)
        _Deep ("Deep", Color) = (0.10, 0.42, 0.58, 1)
        _Fade ("Metres to deep", Float) = 3.5
        _Max ("How solid when deep", Range(0, 1)) = 0.85
        _Ripple ("Ripples", Range(0, 1)) = 0.35
        _Wave ("Swell height", Float) = 0
        _Foam ("Foam at the edge (metres deep)", Float) = 0
        _Net ("Net of light", Range(0, 2)) = 0.7
        _Glow ("Lit from within", Color) = (0, 0, 0, 0)
        _Flow ("A river (its corners say which way it runs, and where it breaks white)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "TogetherWater.hlsl"
            #include "SkyCommon.hlsl"
            #include "WonderGlow.hlsl"      // (the sea that glows of itself at night where it is stirred)
            #include "Wind.hlsl"     // (the gusts that go over it)
            #include "Air.hlsl"      // (the air over the water; and with it the look on this computer: _TgLook2.z, the very sky of the moment lies on the water)
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Glow;
                float _Fade, _Max, _Ripple, _Wave, _Foam, _Net, _Flow;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };      // (color.r: how much of the swell reaches this point; the sea says, and it dies away towards the shore)
            struct V { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; half4 color : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            // (_TgSunCalm, from SkyCommon.hlsl: going fast; the road of light is quieter then)
            TEXTURE2D(_TgSeaTint); SAMPLER(sampler_TgSeaTint);      // (every coast its own water: World/FarWeather.cs)
            float _TgWaterScene;      // (1: this camera has a picture of all that is solid, made before the water; World/Water.cs. Without it the water is laid over what is there, as glass is)
            // the ships near by (Ships/Ship.Rig.cs): there is no sea inside a hull. Half her breadth at 48 places along her, at three heights
            float _TgHullN; float4x4 _TgHullM[3]; float4 _TgHullS[3]; float4 _TgHullW[144];
            void TgOutOfHulls(float3 ws)
            {
                for (int i = 0; i < (int)_TgHullN; i++)
                {
                    float3 p = mul(_TgHullM[i], float4(ws, 1)).xyz; float4 s = _TgHullS[i]; float u = (p.z - s.x) * s.y;
                    if (u < 0 || u >= 47 || p.y < s.z || p.y > s.w) continue;
                    int k = i * 48 + (int)u; float3 w = lerp(_TgHullW[k].xyz, _TgHullW[k + 1].xyz, frac(u)); float half_ = lerp(w.y, p.y < 0 ? w.x : w.z, saturate(abs(p.y) / 1.6));
                    clip(abs(p.x) - half_);
                }
            }
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(i.positionOS.xyz);
                if (_Wave > 0) o.ws.y += TgSwell(o.ws.xz, _TgWaterTime, _Wave) * i.color.r;
                o.positionCS = TransformWorldToHClip(o.ws); o.color = i.color;
                return o;
            }

            // ---- the picture before the water, and how far away what it shows is
            float depthAt(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r; }
            half3 sceneAt(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_LinearClamp, uv, 0).rgb; }
            float2 onPicture(float4 clip) { float2 q = clip.xy / clip.w; 
                #if UNITY_UV_STARTS_AT_TOP
                    q.y = -q.y;
                #endif
                return q * 0.5 + 0.5; }
            // how deep the bottom lies where the picture shows the point d meters straight under this one, and whether it is that (nought: something that stands further to the front hides it)
            float2 deepBelow(float3 ws, float d, float down) { float2 q = clamp(onPicture(TransformWorldToHClip(ws - float3(0, d, 0))), 0.001, 0.999); float3 b = ComputeWorldSpacePosition(q, depthAt(q), UNITY_MATRIX_I_VP); return float2(clamp(ws.y - b.y, 0, 60), 1 - smoothstep(1.6, 2.6, distance(b.xz, ws.xz) / (down + 0.12))); }
            // What stands round the water, mirrored in it: along the way the light comes until something of the picture is met. The steps are the same from one
            // picture to the next (nothing is thrown at random), so it lies as still as the water; what is as thin as a step shows only in part, and the picture's rim is soft.
            half4 shores(float3 ws, float3 r, half3 tone, half calm)
            {
                float3 ahead = -UNITY_MATRIX_V[2].xyz; float go = dot(r, ahead); half much = smoothstep(0.06, 0.25, go); if (much <= 0) return 0;
                float4 c0 = TransformWorldToHClip(ws), c1 = TransformWorldToHClip(ws + r * 6000); float2 a = onPicture(c0), way = onPicture(c1) - a; float2 room = ((way > 0 ? 1 : 0) - a) / (abs(way) < 1e-5 ? 1e-5 : way);
                float most = saturate(min(room.x, room.y)), i0 = 1 / c0.w, i1 = 1 / c1.w, was = c0.w, from = 0, hit = -1; const int N = 26;
                [loop] for (int k = 1; k <= N; k++)
                {
                    float s = most * pow(k / (float)N, 1.35), z = 1 / lerp(i0, i1, s), dz = depthAt(a + way * s), zs = LinearEyeDepth(dz, _ZBufferParams), gap = z - zs;
                    // (whatever goes behind a hill has met it: only what stands close by, a post, a mast, a railing, is thin enough for the light to come out behind it again)
                    if (gap > 0 && dz != UNITY_RAW_FAR_CLIP_VALUE && (zs > 30 || gap < (z - was) * 1.3 + 0.25 + z * 0.012)) { hit = s; break; } was = z; from = s;
                }
                if (hit < 0) return 0;
                [loop] for (int j = 0; j < 5; j++) { float s = (from + hit) * 0.5; if (1 / lerp(i0, i1, s) > LinearEyeDepth(depthAt(a + way * s), _ZBufferParams)) hit = s; else from = s; }
                float2 at = a + way * hit, dot2 = float2(0.009, 0.009 * _ScaledScreenParams.x / _ScaledScreenParams.y); float zh = 1 / lerp(i0, i1, hit), near = zh * 0.08 + 1.5; half firm = 0;
                firm += step(LinearEyeDepth(depthAt(at + float2(dot2.x, 0)), _ZBufferParams), zh + near); firm += step(LinearEyeDepth(depthAt(at - float2(dot2.x, 0)), _ZBufferParams), zh + near); firm += step(LinearEyeDepth(depthAt(at + way * (dot2.y / max(length(way), 1e-4))), _ZBufferParams), zh + near);
                float2 rim = abs(at * 2 - 1); firm = lerp(firm, 3, smoothstep(25, 70, zh)); much *= (0.10 + 0.30 * firm) * (1 - smoothstep(0.80, 1.0, max(rim.x, rim.y)));
                // (drawn out up and down, as water does it: the middle of seven spots along the way, so nothing thin in it stands out sharp)
                float2 along = way / max(length(way), 1e-4) * 0.011; half3 c = 0; [loop] for (int m = -3; m <= 3; m++) c += min(sceneAt(clamp(at + along * m, 0.002, 0.998)), 3); return half4(lerp(c / 7, tone, 0.88 * calm), much * (1 - 0.94 * calm));
            }
            half3 skyIn(half3 r, half rough)
            {
                UNITY_BRANCH if (_TgLook2.z > 0.5) return tgSkyMirrored(r, rough); return GlossyEnvironmentReflection(r, rough, 1.0h);
            }

            // from under water: a round bright window overhead with the sky and the shore in it, bent; all round it the water mirrors its own depth
            half4 fromBelow(float3 ws, half3 v, float2 slope, float high, half3 lit, float2 uv, float ring, float dist, float dots)
            {
                float3 n = normalize(float3(-slope.x, 1, -slope.y)), in_ = -(float3)v; half c0 = saturate(dot(in_, n)), window = smoothstep(0.58, 0.76, c0), brim = smoothstep(0.52, 0.66, c0) * (1 - smoothstep(0.68, 0.86, c0));
                half net = TgCaustic(ws.xz * 0.8, _TgWaterTime * 0.8, 0.4, dots); half3 deep = lerp(_Deep.rgb, _Shallow.rgb * half3(0.35, 0.70, 0.80), 0.35 + 0.25 * saturate(high + 0.4)) * lit * (0.80 + 0.45 * net) + _Glow.rgb * 0.5, c, up;
                UNITY_BRANCH if (_TgWaterScene > 0.5)
                {
                    float2 q = clamp(uv + onPicture(TransformWorldToHClip(ws + float3(slope.x, 0, slope.y) * 1.1)) - onPicture(TransformWorldToHClip(ws)), 0.003, 0.997); up = min(sceneAt(q), 2.2);
                }
                else up = lerp(_Shallow.rgb, half3(1, 1, 1), 0.5) * lit;
                half a = _TgWaterScene > 0.5 ? 1 : lerp(0.95, 0.40, window); c = lerp(deep, up * half3(0.80, 0.97, 1.0) + lit * 0.05, window) + brim * (0.10 + 0.22 * net) * lit * half3(0.75, 1, 1) + ring * 0.3 * lit;
                return half4(tgSafe(c) * a, a);
            }

            // one coming in of the sea, u: 0 to 1 of its life. at: how deep the water is where its front stands (in shares of _Foam); new_: how fresh its foam is
            void comesIn(float u, out float at, out float new_)
            {
                float come = saturate(u / 0.48), go = saturate((u - 0.48) / 0.52); at = 9.5 * (1 - come) * (1 - come) + 1.05 * go * go * (3 - 2 * go); new_ = smoothstep(0.04, 0.30, u) * (1 - 0.92 * smoothstep(0.50, 1.0, u)) * smoothstep(1.0, 0.90, u);
            }

            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_BRANCH if (_TgHullN > 0 && _Flow > -0.5) TgOutOfHulls(i.ws);
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw = depthAt(uv);
                float3 bed = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP), toEye = GetWorldSpaceViewDir(i.ws);
                float dist = length(toEye), t = _TgWaterTime; half3 v = toEye / max(dist, 1e-4); bool open = _Wave > 0, runs = _Flow > 0, none = raw == UNITY_RAW_FAR_CLIP_VALUE;
                float down = none ? 60 : max(0, i.ws.y - bed.y), thin = fwidth(down); float2 gx = ddx(i.ws.xz), gy = ddy(i.ws.xz); float dots = max(max(abs(gx.x) + abs(gy.x), abs(gx.y) + abs(gy.y)), 1e-4);
                // (how deep it is straight under this spot, not where the look meets the bottom: a sloping shore is met much further out. The bottom is looked for
                // under the spot itself, twice, going by how fast it falls away between the two)
                float under_ = down; UNITY_BRANCH if (!none && down < 12 && v.y > 0) { float2 d1 = deepBelow(i.ws, down * 0.5, down); float sure = d1.y; under_ = down / (1 - clamp((d1.x - down) / max(down * 0.5, 1e-3), -4, 0.4)); d1 = deepBelow(i.ws, under_, down); sure *= d1.y; under_ = lerp(down * 0.8, clamp(down / (1 - clamp((d1.x - down) / max(under_, 1e-3), -4, 0.4)), 0.1 * down, 1.6 * down), sure); }

                // (and how deep it is round about, a step or two away: one stone under the water makes no shallows, and no surf)
                float round_ = under_; UNITY_BRANCH if (!none && down < 12 && v.y > 0)
                {
                    float2 e = float2(1.1 + dist * 0.015, 0); float most_ = 0; [loop] for (int s = 0; s < 6; s++) { float2 o; sincos(s * 1.0471976 + 0.4, o.y, o.x); o *= e.x; float2 q = clamp(onPicture(TransformWorldToHClip(i.ws + float3(o.x, 0, o.y))), 0.001, 0.999); float d = i.ws.y - ComputeWorldSpacePosition(q, depthAt(q), UNITY_MATRIX_I_VP).y; most_ += clamp(d, 0, 12) / 6; }
                    round_ = max(under_, most_ * lerp(0.55, 0.90, saturate(v.y * 2.5)));
                }
                half stone = smoothstep(0.10, 0.45, round_ - under_);

                // ---- the waves
                half gust = 0.35; UNITY_BRANCH if (open && dist < 2500) gust = lerp(tgGust(i.ws.xz), 0.35, smoothstep(600, 2500, dist));
                // (a river's are carried along by it: two lots by turns, each slides with the stream and is gone before it jumps back)
                float2 run = 0; float even = 0; float2 q0 = i.ws.xz, q1 = i.ws.xz; float longest = 5.5, pace = 0.8, steep = _Ripple * 0.085 * (0.5 + 1.2 * tgwNoise(i.ws.xz * 0.045 + t * 0.03)); int many = 11;          // (a pond or a pool is a mirror that breathes)
                if (open) { longest = 26; pace = 0.85; many = 16; steep = _Ripple * (0.13 + 0.24 * gust) * (0.35 + 0.65 * smoothstep(0.0, 2.5, under_)); }      // (calm between the gusts, ruffled where one goes; flatter by the shore)
                if (runs) { run = (i.color.gb * 2 - 1) * 3.0; run *= (1 - exp(-length(run) / 1.1)) * 1.1 / max(length(run), 1e-3);      // (what is drawn on it goes a good deal slower than it would: at a rapid's real pace every spot of it would beat between white and dark)
                    float a0 = frac(t * 0.40), a1 = frac(t * 0.40 + 0.5); even = abs(1 - 2 * a0); q0 -= run * (a0 / 0.40); q1 -= run * (a1 / 0.40) - 7.7; longest = 2.6; pace = 0.5; many = 6; steep = _Ripple * (0.14 + 0.14 * saturate(length(run) * 0.5)); }
                tgwLow = open ? smoothstep(1.3, 0.5, _WorldSpaceCameraPos.y - i.ws.y) * step(0, v.y) : 0;      // (a swimmer's eyes)
                TgWave w; w.all = 0; w.broad = 0; w.high = 0; w.lost = 0; int lots = runs ? 2 : 1;
                [loop] for (int l = 0; l < lots; l++) { TgWave o = TgWaves(l == 0 ? q0 : q1, t * pace, longest, many, steep, gx, gy); float m = l == 0 ? 1 - even : even; w.all += o.all * m; w.broad += o.broad * m; w.high += o.high * m; w.lost += o.lost * m; }
                float capped = w.high;
                if (open)
                {
                    // the long swell under all of it: two trains of broad backs, some sixty and a hundred meters apart, that light and shade the whole sea (seen only: what floats rides the sum in C#)
                    float2 p = i.ws.xz; float bend = 5 * tgwNoise(p * 0.0045 + 3), a1 = dot(p, float2(0.083, 0.062)) - t * 0.55 + bend, a2 = dot(p, float2(0.060, -0.021)) - t * 0.44 - bend * 0.7, off_ = smoothstep(2.0, 7.0, under_) * (1 - smoothstep(500, 2200, dist)); float2 s = (float2(0.80, 0.60) * cos(a1) * 0.030 + float2(0.944, -0.330) * cos(a2) * 0.024) * off_;
                    w.all += s; w.broad += s; w.high += (0.17 * sin(a1) + 0.14 * sin(a2)) * off_;
                }
                { float calmer = open ? 0.55 * smoothstep(60, 420, dist) : 0; w.lost += dot(w.all, w.all) * 0.4 * calmer; w.all *= 1 - calmer; w.broad *= 1 - calmer; }      // (from high up and far away it lies quieter)
                float3 ring = TgRings(i.ws.xz); w.all += ring.xy * 0.6; w.broad += ring.xy * 0.4; float rough = sqrt(w.lost);
                float3 n = normalize(float3(-w.all.x, 1, -w.all.y)); float3 flatN = normalize(float3(-w.broad.x * 0.5, 1, -w.broad.y * 0.5));
                Light sun = GetMainLight(); sun.color *= tgCloud(i.ws); half low = 1 - smoothstep(0.10, 0.45, sun.direction.y);
                half3 ambient = SampleSH(half3(0, 1, 0)), lit = ambient + sun.color * saturate(sun.direction.y) * 0.55;
                float netDots = max(tgwDot(bed.xz), 0), faceDots = dots;
                UNITY_BRANCH if (v.y <= 0) return fromBelow(i.ws, v, w.all, w.high, lit, uv, ring.z, dist, faceDots);

                // ---- the bottom, bent by the waves: seen where the bent look meets it, unless something that stands before the water is there
                float2 at = uv; bool scene = _TgWaterScene > 0.5;
                UNITY_BRANCH if (scene && !none)
                {
                    float3 bent = refract(-(float3)v, n, 0.752), straight = refract(-(float3)v, float3(0, 1, 0), 0.752); float reach = min(under_, 3.5) * 1.25 * smoothstep(0.02, 0.34, v.y) * (1 - 0.8 * smoothstep(8, 45, dist));      // (seen slantwise or from far off a stone or a post under the water would be torn to pieces that come and go: there it stays whole)
                    float2 q = uv + (onPicture(TransformWorldToHClip(i.ws + bent * reach)) - onPicture(TransformWorldToHClip(i.ws + straight * reach))) * smoothstep(0, 0.25, down); q = clamp(q, 0.002, 0.998);
                    float raw1 = depthAt(q); float3 bed1 = ComputeWorldSpacePosition(q, raw1, UNITY_MATRIX_I_VP); half ok = smoothstep(0.02, 0.16, i.ws.y - bed1.y); at = lerp(uv, q, ok); if (ok > 0.999 && raw1 != UNITY_RAW_FAR_CLIP_VALUE) { bed = bed1; down = max(0, i.ws.y - bed.y); }
                }
                float path = none ? 60 : length(bed - i.ws);

                // ---- its own color, by how deep it is (so from afar too the shallows lie along the coast as a pale band, then an emerald one, and the blue begins beyond)
                half most = max(_Shallow.r, max(_Shallow.g, _Shallow.b)); half3 drinks = 1.12 - _Shallow.rgb / max(most, 0.01); drinks /= dot(drinks, half3(0.3333, 0.3333, 0.3333)); half3 paint, through = exp(-(half)(path * (1.05 + 2.6 * pow(1 - saturate(v.y), 6)) / _Fade) * drinks);      // (slantwise one hardly sees into it)
                UNITY_BRANCH if (open)
                {
                    half3 emerald = lerp(_Shallow.rgb, _Deep.rgb, 0.55) * half3(0.10, 0.84, 0.86), blue = _Deep.rgb * half3(0.75, 0.74, 1.08), pale = _Shallow.rgb * half3(0.62, 0.98, 0.98);
                    paint = lerp(lerp(pale, emerald, smoothstep(0.4, 4.0, round_)), blue, smoothstep(2.4, 17.0, round_)) * lerp(1, 0.74 + 0.5 * tgwNoise(i.ws.xz * 0.033 + 4) * tgwNoise(i.ws.xz * 0.011) * 2, smoothstep(0.8, 3, round_));      // (darker where weed grows)
                    half4 own = _TgStormAt.z > 0 ? SAMPLE_TEXTURE2D_LOD(_TgSeaTint, sampler_TgSeaTint, i.ws.xz * _TgStormAt.z + _TgStormAt.xy, 0) * 2 : half4(1, 1, 1, 1); paint *= own.rgb * lerp(1.06, 0.90, gust);
                }
                else { half far = 1 - exp(-path / _Fade); paint = lerp(_Shallow.rgb * 0.85, _Deep.rgb, saturate(far * 1.15)); through = max(through, 1 - _Max); }
                // where a wave stands up toward the light it lets it through: the crests are paler and greener than the troughs, most of all against the sun
                half against = saturate(dot(normalize(v.xz + 1e-4), -normalize(sun.direction.xz + 1e-4)) * 0.5 + 0.5), crest = smoothstep(-0.10, 0.75, w.high), leans = saturate(dot(w.broad, v.xz) * -2.2 + 0.35);
                half3 body = paint * lit * (0.80 + 0.34 * crest) + _Glow.rgb * (0.35 + 0.65 * (1 - through.g));
                if (open) body += (_Shallow.rgb * half3(0.18, 0.80, 0.62)) * (sun.color * saturate(sun.direction.y * 3) + ambient * 0.5) * (crest * crest * leans * (0.14 + 0.40 * against * against) * smoothstep(0.3, 1.6, under_) * (1 - smoothstep(120, 700, dist)));

                // ---- the net of light on the bottom
                half net = 0; UNITY_BRANCH if (_Net > 0 && path < 16) net = TgCaustic(bed.xz + sun.direction.xz / max(0.3, sun.direction.y) * down, t, saturate(down * 0.28), netDots) * exp(-path * 0.20) * smoothstep(0.02, 0.45, down) * _Net * (1 - 0.8 * _TgWaterPace.z);
                half3 netLight = sun.color * saturate(sun.direction.y * 1.5) + ambient * 0.18 + _Glow.rgb;
                half3 c = body * (1 - through); half a = 1 - dot(through, half3(0.3333, 0.3333, 0.3333));
                UNITY_BRANCH if (scene && !none)
                {
                    // (in the thinnest water what lies under it shows through as itself, sharp; from a hand's depth on it is the bent picture)
                    half k = smoothstep(0.02, 0.30, down); half3 seen = sceneAt(at) * through; seen *= 1 + net * 1.6 * netLight / max(lit, 0.05); c += seen * k; a = lerp(a, 1, k); c += net * netLight * 0.35 * (1 - k);
                }
                else c += net * netLight * through * 0.45;

                // ---- the sky lying on it, and what stands round it
                half nv = saturate(dot(n, v)), fres = 0.02 + 0.98 * pow(1 - nv, 5 * exp(-2.4 * rough)) / (1 + 9 * rough * rough); fres = min(fres, open ? lerp(0.62, 0.86, low) : 0.88);      // (by day the sea keeps its own blue under the sky's; of an evening it is all sky)
                half3 r = reflect(-v, (half3)n); r.y = abs(r.y) + rough * 0.45; r = normalize(r); half3 sky = max(skyIn(r, saturate(0.04 + rough * 0.9 + (open ? 0.18 + 0.17 * _TgWaterPace.z : 0))), ambient * 0.45);
                UNITY_BRANCH if (scene && dist < 900 && fres > 0.03) {
                    // (how fast what is mirrored sweeps over one spot of the water: by how fast one goes, and how near it is; and with the eyes just over the water, swimming, every ripple tips it.
                    // There the land lies in it as one soft shade, without its trees and edges; whoever stands sees all of it)
                    float high_ = _WorldSpaceCameraPos.y - i.ws.y; half calm = open ? max(smoothstep(0.02, 0.22, _TgWaterPace.w / max(dist, 2)), 0.9 * smoothstep(1.3, 0.5, high_)) : 0.7 * smoothstep(0.1, 0.6, _TgWaterPace.w / max(dist, 2));
                    float3 rs = reflect(-(float3)v, normalize(lerp(float3(0, 1, 0), lerp(flatN, n, 0.25 * (1 - calm)), (open ? 0.45 : 0.75) * (1 - 0.75 * smoothstep(5, 45, dist)) * (1 - 0.9 * calm)))); rs.y = max(abs(rs.y), 0.004); half4 s = shores(i.ws, normalize(rs), lerp(ambient * 0.5, sky, 0.35), calm); sky = lerp(sky, s.rgb, s.a * (1 - smoothstep(500, 900, dist))); }
                sky *= lerp(half3(0.90, 0.97, 1.0), 1, low);
                // (a pond or a lake by its bank: a hand deep it is hardly there, one looks through it onto the stones; then it takes the sky)
                half bank = open || runs ? 1 : smoothstep(0.02, 0.55, under_); fres *= lerp(0.22, 1, bank);
                c = lerp(c, sky, fres); a = lerp(a, 1, fres); if (!open && !runs) { half damp = 0.42 * (1 - smoothstep(0.03, 0.22, under_)) * (1 - fres); c *= 1 - damp; a = lerp(a, 1, damp); }      // (its wet dark rim)

                // ---- the road toward the sun or the moon: how far each patch of water is from lying as it would have to, to show it; wide and soft, no point of it small
                float3 h = v + sun.direction; float2 want = -h.xz / max(h.y, 0.05), off = want + w.broad * lerp(1.15, 0.70, low); float o2 = dot(off, off), ride = _TgWaterPace.z, s1 = lerp(0.030, 0.020, low) + w.lost * 0.6 + 0.045 * ride, s2 = 0.085 + w.lost + 0.09 * ride;
                half road = (lerp(0.42, 0.62, low) * smoothstep(0.08, 0.92, exp(-o2 / s1)) + 0.20 * exp(-o2 / s2)) * lerp(0.62, 1, low) * saturate(sun.direction.y * 12) * (1 - 0.6 * max(_TgSunCalm, 0.55 * ride)) * (1 - tgRoomAt(i.ws)); if (!open) road *= 0.6;
                c += road * sun.color; a = saturate(a + road * 0.5);
                half3 fire = tgFireRoad(i.ws, n, v); c += fire; a = saturate(a + max(fire.r, max(fire.g, fire.b)) * 0.6);      // (the fireworks on it)
                c += ring.z * 0.35 * lit; a = saturate(a + ring.z * 0.2);

                // ---- foam: first how much of it there is here, and then the lace of it
                float2 lace = float2(open ? 0.95 : 0.40, 0.20); float much = 0; half firmly = 0.94;
                UNITY_BRANCH if (_Foam > 0 && !runs)
                {
                    // The shore. Two comings-in by turns, some nine seconds apart and never all along the shore at once: a hem of foam runs up, slows, and thins to lace as the
                    // water draws back from the wet sand. Where all this would be narrower than a few dots of the picture (a steep bank, far away) it is not drawn at all.
                    half fits = smoothstep(2, 7, _Foam / max(thin, 1e-4)) * (1 - smoothstep(140, 420, dist)) * smoothstep(12, 7, round_ / _Foam);
                    UNITY_BRANCH if (fits > 0.003)
                    {
                        float x = lerp(under_, round_, 0.75) / _Foam; x += (tgwNoise(i.ws.xz * 0.13 + 2) * 0.70 + tgwNoise(i.ws.xz * 0.42 + 5) * 0.55 + tgwNoise(i.ws.xz * 1.7) * 0.20 - 0.72) * (0.95 + 0.20 * x); float own = t / 18 + 0.35 * sin(dot(i.ws.xz, float2(0.031, 0.023))) + 0.21 * sin(dot(i.ws.xz, float2(-0.047, 0.066))), at0, at1, new0, new1;
                        comesIn(frac(own), at0, new0); comesIn(frac(own + 0.5), at1, new1); float s0 = x - at0, s1_ = x - at1, blur = 0.05 + thin / _Foam * 1.5;
                        float much0 = new0 * smoothstep(-blur, blur, s0) * (1.10 * exp(-max(0, s0) / (0.22 + 0.05 * at0)) + 0.62 * exp(-max(0, s0) / 1.5)), much1 = new1 * smoothstep(-blur, blur, s1_) * (1.10 * exp(-max(0, s1_) / (0.22 + 0.05 * at1)) + 0.62 * exp(-max(0, s1_) / 1.5));
                        much = saturate(max(much0, much1) + 0.35 * min(much0, much1)); much = max(much, stone * smoothstep(0.09, 0.0, under_) * smoothstep(2, 6, 0.09 / max(thin, 1e-4)) * (0.42 + 0.14 * sin(own * 12.566))); firmly *= fits * (open ? 1 : 0.35);
                        // (the sand it has left: dark, with the sky in it)
                        half covered = smoothstep(-0.10 - blur, 0.16 + blur, max(s0, s1_)), bare = (1 - covered) * fits * (open ? 1 : 0), wet = bare * smoothstep(0, 0.10, under_ / _Foam), sheen = pow(1 - saturate(v.y), 4);
                        c = lerp(c, sky * ((0.10 + 0.55 * sheen) * wet), bare); a = lerp(a, (0.30 + 0.45 * sheen) * wet, bare);
                    }
                }
                UNITY_BRANCH if (open && dist < 520 && under_ > 2.65)
                {
                    // and further out here and there an old veil of it, drawn out by the wind, going with the water
                    half patch = smoothstep(0.60, 0.92, tgwNoise(i.ws.xz * 0.055 - t * 0.012) * 0.62 + tgwNoise(i.ws.xz * 0.16 + 9 - t * 0.02) * 0.38 + gust * 0.12) * (1 - smoothstep(90, 260, dist)) * smoothstep(2.65, 4.5, under_);
                    much = patch * (0.50 + 0.10 * crest); firmly = 0.55; lace = float2(1.1, 0.14); q0 += w.broad * 0.8;
                    // where the wind goes over it the crests break: white on their backs, a few here and there, in the gusts more
                    half caps = smoothstep(0.02, 0.42, capped + 0.5 * (w.high - capped)) * smoothstep(0.26, 0.60, gust + 0.45 * (tgwNoise(i.ws.xz * 0.045 + t * 0.03) - 0.5)) * smoothstep(0.50, 0.80, tgwNoise(float2(dot(i.ws.xz, float2(0.86, 0.50)) * 0.62 - t * 0.35, dot(i.ws.xz, float2(-0.50, 0.86)) * 0.20))) * smoothstep(3.0, 6.0, under_) * (1 - smoothstep(260, 520, dist)) * (1 - 0.6 * _TgWaterPace.z);
                    caps *= 0.72; much = max(much, caps); firmly = lerp(firmly, 0.84, saturate(caps * 2));
                }
                UNITY_BRANCH if (runs)
                {
                    // a river: threads of light drawn out along its way, white where it breaks, and a tail of foam behind every stone that stands in it
                    float speed = length(run); float2 dir = run / max(speed, 0.05); float line_ = 0; [loop] for (int j = -3; j <= 3; j++) line_ += lerp(tgwNoise((q0 + dir * (j * 0.30)) * 3.4), tgwNoise((q1 + dir * (j * 0.30)) * 3.4), even);
                    half thread = smoothstep(0.44, 0.72, line_ / 7) * (1 - smoothstep(0.03, 0.12, dots)), tail = 0;
                    UNITY_BRANCH if (dist < 70) { [loop] for (int e = 1; e <= 5; e++) { float3 up = i.ws; up.xz -= dir * (0.16 * e * (1 + 0.12 * e)); float2 q = clamp(onPicture(TransformWorldToHClip(up)), 0.002, 0.998); float3 there = ComputeWorldSpacePosition(q, depthAt(q), UNITY_MATRIX_I_VP); tail = max(tail, smoothstep(-0.06, 0.06, there.y - i.ws.y) * (1 - smoothstep(0.35, 0.9, distance(there.xz, up.xz))) * (1 - (e - 1) / 5.0)); } tail *= 1 - smoothstep(40, 70, dist); }
                    half hem = (1 - smoothstep(0.02, 0.16, under_)) * smoothstep(2, 6, 0.16 / max(thin, 1e-4)); much = saturate(i.color.a * (0.62 + 0.40 * thread + 0.35 * lerp(tgwNoise(q0 * 0.9), tgwNoise(q1 * 0.9), even)) + tail * 0.75 * saturate(speed) + hem * (0.10 + 0.55 * thread) * saturate(speed) + thread * 0.10 * saturate(speed - 0.4));
                    c = lerp(c, c * 1.12 + sky * 0.10, thread * saturate(speed) * 0.8); firmly = 0.72; lace = float2(1.5, 0.14);
                    q0 += run * (frac(t * 0.40) / 0.40 * 0.6); q1 += run * (frac(t * 0.40 + 0.5) / 0.40 * 0.6);      // (the white of a rapid stands where the stones are and only creeps along)
                }
                float2 lies = 0; UNITY_BRANCH if (much > 0.004) { [loop] for (int l1 = 0; l1 < lots; l1++) lies += TgLace(l1 == 0 ? q0 : q1, t * lace.y, much, lace.x, dots) * (l1 == 0 ? 1 - even : even); }
                lies = lerp(lies, float2(much * 0.60, 0.5), 0.88 * _TgWaterPace.z); if (runs) lies = lerp(lies, float2(much * 0.85, 0.5), 0.40);      // (whoever walks beside a rapid has its lace run by under their eyes: milky between, never dark against white)
                // (white where it is heaped, bluish where it is a thin skin, and a soft edge of shade under it on what lies below)
                half f = lies.x * firmly; c *= 1 - 0.16 * smoothstep(0, 0.35, f) * (1 - f); c = lerp(c, lerp(half3(0.66, 0.84, 0.92), half3(0.97, 0.99, 1.0), smoothstep(0.05, 0.55, lies.y)) * (lit * (0.88 + 0.12 * crest) + sun.color * (0.30 * low * saturate(sun.direction.y * 8))), f); a = lerp(a, 1, f);
                // ---- by night the living light in it: where it comes in on the shore, and faintly along the crests, broad and slow (how much foam there is is asked, not its lace)
                UNITY_BRANCH if (open) { half3 alive = tgSeaFire(i.ws, saturate(much * firmly + 0.30 * crest * crest * smoothstep(0.2, 1.5, under_) * (0.4 + gust))); c += alive; a = saturate(a + max(alive.g, alive.b) * 0.7); }
                // (the look from under water into the air above it has none of this: that side returned long ago)
                c = tgAirOver(tgSafe(c), a, i.ws);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
