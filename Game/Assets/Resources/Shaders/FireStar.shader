// Together: the stars of the fireworks. Every star is worked out here from how it was thrown and the time since: where it is, its tail
// behind it, how bright. So a thousand of them ask nothing of the processor. Nothing blinks: each star comes up softly and fades slowly,
// and one too small for a dot of the picture is drawn a dot wide and fainter instead of sparkling.
Shader "Together/FireStar"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off Cull Off ZTest LEqual
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Safe.hlsl"
            float _T, _Open, _Hang, _Bright; float4 _Drift, _Flap, _PathIs; float4 _Path[32]; float _Keep, _SpinFor, _Drawn, _Wide; float2 _Flow; float4 _Spin, _Sway;      // (spin: axis and radians a second; sway: metres, radians a second, then the gentle swelling: share, radians a second)
            float _TgFireGain;
            struct A { float3 from : POSITION; half4 a : COLOR; float4 way : TEXCOORD0; float4 glide : TEXCOORD1; float4 times : TEXCOORD2; float4 corner : TEXCOORD3; half4 b : TEXCOORD4; };
            struct V { float4 cs : SV_POSITION; half4 c : COLOR; float4 uv : TEXCOORD0; };

            float3 Road(float q)      // a smooth way through the points
            {
                int n = (int)_PathIs.x; float x = clamp(q, 0.0, 0.9999) * (n - 1); int i = (int)x; float f = x - i;
                float3 p0 = _Path[max(i - 1, 0)].xyz, p1 = _Path[i].xyz, p2 = _Path[min(i + 1, n - 1)].xyz, p3 = _Path[min(i + 2, n - 1)].xyz;
                return 0.5 * (2 * p1 + (p2 - p0) * f + (2 * p0 - 5 * p1 + 4 * p2 - p3) * f * f + (3 * p1 - p0 - 3 * p2 + p3) * f * f * f);
            }
            float Gone(A i, float t) { return smoothstep(0, 1, saturate((t - i.glide.w) / max(i.corner.w, 0.001))); }      // how much of its glide lies behind it
            float3 Where(A i, float t)
            {
                float k = max(i.way.w, 0.01), e = (1 - exp(-k * t)) / k; float3 p = i.from;
                if (_PathIs.x > 1.5)
                {
                    // a creature: x is how far behind its head the star rides, y and z beside the way
                    float q = (t * _PathIs.y - p.x) / max(_PathIs.z, 0.1); float3 on = Road(q), ahead = Road(q + 0.004) - Road(q - 0.004); ahead = tgUnit(ahead, float3(1, 0, 0));
                    float3 side = tgUnit(cross(float3(0, 1, 0), ahead), float3(0, 0, 1)), up = cross(ahead, side);
                    float beat = _Flap.x * abs(p.z) * sin(t * _Flap.y - p.x * _Flap.z); float swell = 1 + _Sway.z * sin(t * _Sway.w), wag = _Sway.x * (p.x + i.times.x * _PathIs.y) * sin(t * _Sway.y);
                    return on + up * (p.y * swell + beat) + side * (p.z * swell + wag) + i.way.xyz * e;
                }
                p += i.way.xyz * e; if (i.corner.w > 0.001) { float u = Gone(i, t); p += i.glide.xyz * u + float3(-i.glide.y, i.glide.x, 0) * (_Flow.x * 4 * u * (1 - u)); }
                float all = t + i.times.x; p *= 1 + _Sway.z * sin(all * _Sway.w);
                if (_Spin.w != 0) { float turn = _Spin.w * (_SpinFor > 0 ? _SpinFor * smoothstep(0, 1, saturate(all / _SpinFor)) : all), s, c; sincos(turn, s, c); p = p * c + cross(_Spin.xyz, p) * s + _Spin.xyz * (dot(_Spin.xyz, p) * (1 - c)); }
                float tf = max(0, t - _Hang), ef = (1 - exp(-k * tf)) / k; p.y -= 9.81 * i.corner.z * (tf - ef) / k;
                if (_Sway.x != 0) { float ph = dot(i.from, float3(0.13, 0.21, 0.17)) + dot(i.way.xyz, float3(1.7, 2.3, 1.9)), far = _Sway.x * smoothstep(0, 3, t); p.x += far * sin(all * _Sway.y + ph); p.z += far * 0.8 * cos(all * _Sway.y * 0.73 + ph * 1.3); }
                return p + _Drift.xyz * t;
            }
            V vert(A i)
            {
                V o; float t = _T - i.times.x, life = i.times.y; float tail = i.times.w, f = max(i.corner.y, 0); bool head = i.corner.y < -0.5;
                float at = head ? t : t - f * tail; float shown = smoothstep(0, _Open, t) * (1 - smoothstep(life * _Keep, life, t));
                if (t <= 0 || t >= life || at < 0 && !head) shown = at < 0 && t > 0 && t < life ? shown : 0;
                at = max(at, 0); float3 ws = TransformObjectToWorld(Where(i, at)); float4 cs = TransformWorldToHClip(ws);
                float dot1 = 2.0 / (UNITY_MATRIX_P._m11 * _ScreenParams.y) * max(cs.w, 0.01);       // how wide a dot of the picture is there
                float want = i.times.z * (head ? 2.5 : 0.85 * (1 - 0.8 * f)); float wide = max(want, dot1 * (head ? 3.6 : 1.1)) * max(_Wide, 1); float thin = saturate(want / wide); half dim = head ? thin * thin : thin;
                if (head && _Drawn != 0)
                {
                    // drawn out along its way, so many seconds to each side: a row of such stars goes by as one even line. The longer, the fainter
                    float h = _Drawn < 0 ? tail : _Drawn; float3 a = TransformObjectToWorld(Where(i, max(0, t - h))), b = TransformObjectToWorld(Where(i, t + h)); ws = (a + b) * 0.5; float3 look = ws - _WorldSpaceCameraPos, v = b - a; v -= look * (dot(v, look) / max(dot(look, look), 0.01));
                    float l = length(v), m = saturate(l / wide), hold = l * 0.5 + wide * (1 - 0.4 * m); float3 along = tgUnit(v, UNITY_MATRIX_V[0].xyz), side = tgUnit(cross(look, along), UNITY_MATRIX_V[1].xyz); float2 c = float2(i.corner.x, i.corner.y + 3);
                    ws += along * (c.x * hold) + side * (c.y * wide); o.uv = float4(c.x * hold / wide, c.y, 2 + m, hold / wide); dim *= pow(saturate(lerp(1, 0.55, m) * wide / hold), 0.75);
                }
                else if (head) { float3 r = UNITY_MATRIX_V[0].xyz, u = UNITY_MATRIX_V[1].xyz; float2 c = float2(i.corner.x, i.corner.y + 3); ws += (r * c.x + u * c.y) * wide; o.uv = float4(c, 1, 1); }
                else
                {
                    float3 b4 = TransformObjectToWorld(Where(i, max(0, at - 0.03))), af = TransformObjectToWorld(Where(i, at + 0.03)); float3 look = ws - _WorldSpaceCameraPos;
                    float3 s = tgUnit(cross(look, af - b4), UNITY_MATRIX_V[0].xyz); ws += s * i.corner.x * wide; o.uv = float4(i.corner.x, f, 0, 1); dim *= (1 - f) * (1 - f) * 0.7;
                }
                o.cs = TransformWorldToHClip(ws); half g = smoothstep(0.35, 0.85, t / max(life, 0.01) + f * 0.25); if (_Flow.y > 0) { float u = Gone(i, t); g = u; shown *= 1 - _Flow.y * 4 * u * (1 - u); }
                o.c = half4(lerp(i.a.rgb, i.b.rgb, g) * (shown * dim * _Bright * _TgFireGain), 1); if (shown <= 0.0005) o.cs = float4(2, 2, 2, 1); return o;
            }
            half4 frag(V i) : SV_Target
            {
                half a; if (i.uv.z > 0.5) { half r = saturate(dot(i.uv.xy, i.uv.xy)); half s = 1 - r; a = s * s * s * 0.34 + smoothstep(0.20, 0.0, r) * 1.5;      // a wide soft glow round a small full heart
                    if (i.uv.z > 1.5) { half q = saturate(i.uv.y * i.uv.y), e = 1 - q, k = saturate(1 - i.uv.x * i.uv.x / (i.uv.w * i.uv.w)); a = lerp(a, (e * e * e * 0.34 + smoothstep(0.20, 0.0, q) * 1.5) * k * k, i.uv.z - 2); }
                    } else { half s = 1 - abs(i.uv.x); a = s * s * (3 - 2 * s); }
                return half4(tgSafe(i.c.rgb * a), 0);
            }
            ENDHLSL
        }
    }
}
