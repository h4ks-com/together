// Together: clear window glass in the town's houses. Adds what it mirrors and lets the rest through.
Shader "Together/TownPane"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "TownGlass.hlsl"
            struct A { float4 p : POSITION; float4 n : NORMAL; half4 c : COLOR; float2 uv : TEXCOORD0; half4 k : TEXCOORD1; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; centroid half3 n : TEXCOORD1; float2 uv : TEXCOORD2; nointerpolation half4 k : TEXCOORD3; };      // (k: what it is, which pane, and of a lamp's light its color)
            V vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n.xyz); o.uv = i.uv; half skin = i.k.x * 255.0; o.k = half4(0, i.k.y * 255.0, 0, 0);
                if (skin > 26.5 && skin < 27.5)
                {
                    // the soft light round a lamp, turned to whoever looks and drawn as far before the lamp as it is wide, so that no wall cuts it. Close by the lamps' own light in the air
                    // is drawn by World/Wonder.Pass.cs: this one takes over as that fades, and is gone before the house's plainer shape comes
                    float3 to = _WorldSpaceCameraPos - o.ws; float far = max(length(to), 1e-3), reach = i.k.y * 2.55; to /= far; float on = smoothstep(0.02, 0.10, _TgTownLit) * smoothstep(24.0, 42.0, far) * (1 - smoothstep(80.0, 124.0, far));
                    float ahead = min(reach, far * 0.5); float3 side = normalize(cross(to, float3(0, 1, 0)) + float3(1e-4, 0, 0)), up = cross(side, to); o.ws += to * ahead + (side * i.uv.x + up * i.uv.y) * reach * (on > 0.001 ? (far - ahead) / far : 0);
                    o.k = half4(1, srgb(i.c.rgb) * on); o.n = to;
                }
                else if (skin > 27.5)
                {
                    // the light of a lit window on its sill (1), on the sides of its opening (2) and behind its panes (3): with the window's own hours; gone before the house's plainer shape comes
                    o.n = half3(i.c.rg * 5.1, 1);      // (how wide and high the whole piece is, in meters: Mason.Spill)
                    float id = i.k.z * 255.0, far = length(_WorldSpaceCameraPos - o.ws); o.k = half4(2, i.k.y * 255.0, id, smoothstep(0, 0.03, _TgTownLit * 1.03 - 1 + frac(id * 0.6180339)) * (i.k.y * 255.0 > 8.5 ? 1 - smoothstep(34.0, 52.0, far) : 1 - smoothstep(80.0, 124.0, far)));
                }
                o.cs = TransformWorldToHClip(o.ws); return o;
            }
            half inn(float d, float aa) { return saturate(0.5 - d / aa); }
            // A lit window of a home whose rooms stand bare: deep gold, brightest low down in the middle, and against it what stands there. size: the pane in meters
            half4 honey(float2 u, float2 size, float id, int what, float px)
            {
                float2 p = float2((u.x - 0.5) * size.x, u.y * size.y); float aa = max(px, 0.008), side = frac(id * 0.381) > 0.5 ? 1 : -1; float2 o = float2(p.x - side * size.x * 0.20, p.y); half2 q = half2((u.x - 0.5) * 2.0, (u.y - 0.30) * 1.6); half core = exp(-dot(q, q) * 1.4), dark = 0, bulb = 0; float2 at = o;
                // (all of them worked out and one chosen: behind branches the compiler took minutes over it)
                float shade = max(abs(o.x) - lerp(0.115, 0.070, saturate((o.y - 0.20) / 0.17)), abs(o.y - 0.285) - 0.085); half table = max(inn(max(abs(o.x) - 0.012, o.y - 0.21), aa), inn(max(abs(o.x) - 0.05, o.y - 0.02), aa));
                float2 l = o - float2(0, 0.12); float long_ = max(length(l), 1e-4), cs = l.y / long_, c3 = cs * (4.0 * cs * cs - 3.0); half plant = max(inn(max(abs(o.x) - lerp(0.048, 0.068, saturate(o.y / 0.12)), o.y - 0.12), aa), inn(long_ - 0.30 * (0.25 + 0.75 * abs(c3)) * smoothstep(-0.32, 0.76, cs), aa));
                float y6 = size.y * 0.58, row = floor(p.x / 0.042), book = max(p.y - y6 - 0.11 - 0.10 * th2(float2(row, id)), y6 - p.y); half shelf = max(inn(abs(p.y - y6) - 0.012, aa), inn(book, aa) * step(0.28, th2(float2(row + 9.0, id))) * (0.65 + 0.35 * th2(float2(row, 3.0))));
                float y7 = size.y - min(0.36, size.y * 0.4); half hangs = max(inn(max(abs(o.x) - 0.006, y7 - p.y), aa), inn(max(abs(o.x) - lerp(0.15, 0.03, saturate((p.y - y7) / 0.12)), max(y7 - p.y, p.y - y7 - 0.12)), aa));
                dark = what == 4 ? table : what == 5 ? plant : what == 6 ? shelf : what == 7 ? hangs : 0; bulb = what == 4 ? inn(shade, aa) : 0; at = what == 7 ? float2(o.x, p.y - y7 + 0.05) : o - float2(0, 0.28);
                half lamp = what == 4 || what == 7 ? exp(-dot(at, at) * 14.0) : 0, seen = 1 - smoothstep(0.02, 0.06, px); dark *= seen; half fold = 1 - 0.28 * smoothstep(0.30, 0.48, abs(u.x - 0.5));
                half3 c = lerp(half3(0.40, 0.155, 0.034), half3(1.05, 0.58, 0.175), core) * fold + half3(0.75, 0.42, 0.13) * lamp + half3(0.55, 0.38, 0.17) * (bulb * seen); return half4(c * (1 - 0.74 * dark), 0.66 + 0.26 * dark);
            }
            half4 frag(V i) : SV_Target
            {
                if (_TgProbe > 3.5) return _TgProbe > 4.5 ? half4(0, 0, 0, 0) : half4(0, 2.0, 0, 0); if (_TgProbe > 0.5 && _TgProbe < 1.5) return half4(0, 0, 0, 0);      // (the flash count's questions)
                float px = max(length(ddx(i.ws)), length(ddy(i.ws)));
                half3 n0 = normalize(i.n); float3 v = normalize(_WorldSpaceCameraPos - i.ws); int pane = (int)(i.k.y + 0.5); bool lead = pane > 127; pane &= 127; half3 across = half3(-n0.z, 0, n0.x);
                half3 n = townOldGlass(i.ws, n0, px); half own = pane > 0 ? frac(pane * 0.6180339) : 0.5, near = pane > 0 ? 1 - smoothstep(0.012, 0.05, px) : 0; float2 mid = i.uv - 0.5;
                // each pane is a little thicker toward its middle, and one in a few was cut from where the glassblower's rod had been: rings, faint
                n += (across * mid.x * -1 + half3(0, 1, 0) * mid.y) * 0.05 * near; half crown = step(0.86, own) * near; float ring = length(mid - 0.12 * (own - 0.93) * 8); n += (across * mid.x + half3(0, 1, 0) * mid.y) * sin(ring * 34.0) * 0.10 * crown * smoothstep(0.42, 0.10, ring); n = normalize(n);
                half dirt = 0; { float2 e = min(i.uv, 1 - i.uv); half2 s = 1 - smoothstep(0, 0.16, e); dirt = saturate(max(s.x, s.y) * 0.5 + s.x * s.y + (1 - smoothstep(0, 0.3, i.uv.y)) * 0.25) * near; }      // (dust that the cloth leaves in the corners)
                half came = 0; half3 leadN = n0;
                UNITY_BRANCH if (lead)
                {
                    // small panes held in lead: lozenges, 11 cm by 16
                    float2 f = float2(dot(i.ws.xz, across.xz), i.ws.y); float2 q = float2(f.x / 0.115 + f.y / 0.165, f.x / 0.115 - f.y / 0.165); float2 c = abs(frac(q) - 0.5), w = fwidth(q); const float wide = 0.050; float2 l = saturate((c - (0.5 - wide)) / max(w, 1e-4) + 0.5); l = lerp(l, wide * 2, smoothstep(0.25, 0.7, w)); came = max(l.x, l.y);
                    half fine = 1 - smoothstep(0.10, 0.35, max(w.x, w.y)); float2 id = floor(q); n = normalize(n + (across * (th2(id + 3.0) - 0.5) + half3(0, 1, 0) * (th2(id + 11.0) - 0.5)) * 0.16 * fine); own = lerp(0.5, th2(id + 7.0), fine);
                }
                half3 sky = townSkySeen(townGlassWay(n, v), 0.03); half f = saturate(townFresnel(n, v) + 0.05); half3 m = townMirror(i.ws, n, v, sky);
                half sheen = townSheen(i.ws, n0, px) * (0.55 + 0.45 * saturate(i.uv.y)); Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws), i.ws, half4(1, 1, 1, 1));
                half3 day = SampleSH(half3(0, 1, 0)) + _TgAmbient.rgb; half3 c = m * f * (0.90 + 0.20 * own) + sun.color * sun.shadowAttenuation * pow(saturate(dot(reflect(-v, n), sun.direction)), 14) * 0.10;
                c += lerp(_TgTownFar.rgb, sky, 0.5) * sheen * 0.10 + day * half3(0.62, 0.58, 0.50) * dirt * 0.16; half a = saturate(f + 0.03 + sheen * 0.05 + dirt * 0.22 + 0.05 * own);
                c = lerp(c, townLight(i.ws, n0, i.cs) * half3(0.060, 0.062, 0.070) + sky * 0.02, came); a = lerp(a, 1, came);
                c = tgAirOver(c, a, i.ws); half r = saturate(1 - length(i.uv)); r = r * r * (3 - 2 * r);
                float2 size = i.n.xy;
                // (told apart only here, at the end, and chosen, not branched to: what is asked of the dots beside cannot stand behind a way out, and the compiler takes minutes over branches)
                half2 e9 = saturate((0.5 - abs(i.uv - 0.5)) * size * 2.38); half round9 = e9.x * e9.y; round9 *= round9 * round9 * 0.12;
                half2 u = saturate(i.uv); half mids = 1 - abs(u.x * 2 - 1), out1 = 1 - u.y, s = i.k.y < 1.5 ? (0.10 + 0.34 * out1 * out1) * (0.55 + 0.45 * smoothstep(0, 0.5, mids)) : i.k.y < 2.5 ? (0.05 + 0.24 * out1 * out1) : 0.05 + 0.10 * smoothstep(0.1, 0.9, u.y) * smoothstep(0, 0.7, mids);
                half4 h = honey(u, size, round(i.k.z), (int)(i.k.y + 0.5), px); half4 shine = i.k.y > 8.5 ? half4(_TgTownGlow.rgb * half3(1, 0.76, 0.48) * round9, 0) : i.k.y > 3.5 ? h : half4(_TgTownGlow.rgb * half3(1, 0.86, 0.68) * s, 0); shine = half4(shine.rgb * homeHue(round(i.k.z)), shine.a) * i.k.w;
                half4 o = i.k.x > 1.5 ? shine : i.k.x > 0.5 ? half4(i.k.yzw * _TgTownGlow.rgb * (r * r * 0.30 + r * 0.05), 0) : half4(c, a); return half4(tgSafe(o.rgb), o.a);
            }
            ENDHLSL
        }
    }
}
