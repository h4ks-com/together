// Together: painted sky for the view from the balcony and windows. Gradient, soft clouds, a sun or moon glow,
// stars, and a layered city skyline whose windows light up at night. Everything is driven by the mood.
Shader "Together/Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.45, 0.68, 0.93, 1)
        _Horizon ("Horizon", Color) = (1.0, 0.87, 0.78, 1)
        _Ground ("Below horizon", Color) = (0.75, 0.70, 0.72, 1)
        _SunDir ("Sun direction", Vector) = (0.3, 0.5, -0.8, 0)
        [HDR] _SunColor ("Sun colour", Color) = (1.6, 1.3, 1.0, 1)
        _SunSize ("Sun size", Range(0.0001, 0.02)) = 0.0012
        _CloudColor ("Cloud colour", Color) = (1, 0.97, 0.94, 1)
        _CloudShade ("Cloud shade", Color) = (0.86, 0.80, 0.88, 1)
        _CloudAmount ("Cloud amount", Range(0, 1)) = 0.45
        _CityNear ("City near", Color) = (0.55, 0.50, 0.62, 1)
        _CityFar ("City far", Color) = (0.80, 0.74, 0.80, 1)
        [HDR] _WindowColor ("Lit windows", Color) = (2.0, 1.5, 0.8, 1)
        _WindowLit ("Lit window share", Range(0, 1)) = 0.0
        _Stars ("Stars", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            half4 _Zenith, _Horizon, _Ground, _SunColor, _CloudColor, _CloudShade, _CityNear, _CityFar, _WindowColor;
            float4 _SunDir;
            float _TgAloft, _TgIsland;      // up above the weather; the island is there (so no painted town round it)
            half _SunSize, _CloudAmount, _WindowLit, _Stars;

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            float hash1(float n) { return frac(sin(n) * 43758.5453); }
            float hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash2(i), hash2(i + float2(1, 0)), f.x), lerp(hash2(i + float2(0, 1)), hash2(i + float2(1, 1)), f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0, a = 0.5;
                for (int i = 0; i < 5; i++) { v += a * noise2(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return v;
            }

            // one layer of skyline; returns coverage in a and colour in rgb
            half4 cityLayer(float az, float el, float count, float maxH, float seed, half3 tint, half lit)
            {
                float x = az * count;
                float cell = floor(x);
                float u = frac(x);
                float h = (0.25 + 0.75 * hash1(cell * 1.31 + seed)) * maxH;
                h *= step(0.12, hash1(cell * 7.7 + seed + 3.0)) * 0.6 + 0.4;          // a few lower gaps
                float w = 0.55 + 0.45 * hash1(cell * 3.3 + seed + 9.0);                // building width inside its cell
                float crown = step(0.5, hash1(cell * 5.1 + seed)) * step(abs(u - 0.5), w * 0.22) * 0.24;   // some towers step in at the top
                float inside = step(abs(u - 0.5), w * 0.5) * step(el, h * (1.0 + crown)) * step(-0.02, el);
                float haze = 0.4 + 0.6 * saturate(el / maxH);                                             // feet dissolve into the horizon haze
                tint = lerp(_Horizon.rgb, tint, haze);
                lit *= step(0.3, hash1(cell * 2.3 + seed));                                                // not every building has lit windows
                // windows
                float cols = floor(3.0 + 4.0 * hash1(cell + seed));
                float2 g = float2((u - 0.5) / w + 0.5, el / maxH * 26.0);
                float2 wc = floor(float2(g.x * cols, g.y));
                float2 wf = frac(float2(g.x * cols, g.y));
                float pane = step(0.22, wf.x) * step(wf.x, 0.78) * step(0.25, wf.y) * step(wf.y, 0.75);
                float wh = hash2(wc + cell * 13.0 + seed);
                float on = step(1.0 - lit, wh);
                half3 glow = lerp(half3(1.0, 0.78, 0.5), half3(0.72, 0.88, 1.0), step(0.86, hash2(wc * 1.7 + cell))) * (0.55 + 0.6 * hash2(wc * 3.1 + seed));
                float mast = step(0.72, hash1(cell * 9.7 + seed)) * step(abs(u - 0.5 - (hash1(cell + seed) - 0.5) * w * 0.5), 0.02) * step(el, h * (1.0 + crown) + maxH * 0.22) * step(-0.02, el);
                inside = max(inside, mast);
                half3 c = tint * (1.0 - 0.10 * pane) * (0.92 + 0.16 * hash1(cell + seed * 2.0)) + _WindowColor.rgb * glow * (pane * on * inside * (1.0 - mast) * step(0.001, lit));
                return half4(c, inside);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dir);
                float el = d.y;
                float az = atan2(d.x, d.z) / 6.28318 + 0.5;

                half3 col = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(el), 0.55));
                col = lerp(col, _Ground.rgb, smoothstep(0.0, -0.25, el));

                // sun or moon
                float3 s = normalize(_SunDir.xyz);
                float sd = saturate(dot(d, s));
                col += _SunColor.rgb * (smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.5, sd) + pow(sd, 24.0) * 0.18 + pow(sd, 4.0) * 0.06);

                // stars
                float3 sp = floor(d * 190.0);
                float3 sf = frac(d * 190.0) - 0.5;
                float star = step(0.9975, hash2(sp.xy + sp.z * 17.0)) * smoothstep(0.38, 0.08, length(sf)) * saturate(el * 3.0);
                col += star * _Stars * (0.35 + 0.5 * hash1(sp.x + sp.y)) * half3(1.0, 0.96, 0.88);

                // clouds on a flat layer overhead
                if (el > 0.02)
                {
                    float2 uv = d.xz / (el + 0.22) * 1.3;
                    float n = fbm(uv + float2(_Time.y * 0.004, 0));
                    float cover = smoothstep(0.78 - _CloudAmount * 0.55, 0.92 - _CloudAmount * 0.55, n);
                    float shadeN = fbm(uv + float2(0.11, 0.17));
                    half3 cc = lerp(_CloudShade.rgb, _CloudColor.rgb, smoothstep(0.35, 0.7, shadeN + sd * 0.25));
                    col = lerp(col, cc, cover * smoothstep(0.02, 0.22, el) * 0.92 * (1.0 - 0.75 * _TgAloft));
                }

                // skyline, far to near
                if (_TgIsland > 0.5) return half4(col, 1);
                half4 c1 = cityLayer(az, el, 260.0, 0.05, 1.0, lerp(_CityFar.rgb, _Horizon.rgb, 0.45), _WindowLit * 0.55);
                col = lerp(col, c1.rgb, c1.a);
                half4 c2 = cityLayer(az + 0.013, el, 170.0, 0.075, 40.0, _CityFar.rgb, _WindowLit * 0.8);
                col = lerp(col, c2.rgb, c2.a);
                half4 c3 = cityLayer(az + 0.031, el + 0.012, 100.0, 0.105, 90.0, _CityNear.rgb, _WindowLit);
                col = lerp(col, c3.rgb, c3.a);

                // the city carries on below the horizon: nearer, larger rooftops as you look down from the balcony
                half3 nearTint = _CityNear.rgb;
                half4 c4 = cityLayer(az + 0.07, el + 0.10, 62.0, 0.15, 130.0, lerp(nearTint, _Ground.rgb, 0.25), _WindowLit);
                col = lerp(col, c4.rgb, c4.a);
                half4 c5 = cityLayer(az + 0.19, el + 0.23, 38.0, 0.22, 170.0, nearTint * 0.93, _WindowLit);
                col = lerp(col, c5.rgb, c5.a);
                half4 c6 = cityLayer(az + 0.43, el + 0.42, 22.0, 0.32, 210.0, nearTint * 0.85, _WindowLit * 0.9);
                col = lerp(col, c6.rgb, c6.a);
                half4 c7 = cityLayer(az + 0.61, el + 0.72, 12.0, 0.5, 250.0, nearTint * 0.76, _WindowLit * 0.8);
                col = lerp(col, c7.rgb, c7.a);

                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
