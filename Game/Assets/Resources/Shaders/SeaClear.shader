// Together: what one sees through in Undertow: jellies, veils, the Bell. Drawn after the sheet that makes the water (Underwater.shader), so each
// brings the water between itself and whoever looks with it.
Shader "Together/SeaClear"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+460" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            Cull Off ZWrite Off
            HLSLPROGRAM
            #include "SeaThing.hlsl"
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            float _TgWaterY;
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; centroid half3 n : TEXCOORD1; centroid half4 c : COLOR; centroid half3 glow : TEXCOORD2; centroid half4 light : TEXCOORD3; nointerpolation half kind : TEXCOORD4; };
            V vert(A i, uint id : SV_InstanceID)
            {
                InitIndirectDrawArgs(0); P q = seaPlace(i, GetIndirectInstanceID(id)); V o; o.ws = q.ws; o.cs = TransformWorldToHClip(q.ws); o.n = q.n; o.c = half4(srgb(i.c.rgb), i.c.a); o.kind = round(i.k.x * 255); o.light = q.light; o.glow = seaShine(i.g, i.e, i.k.w, q.size, distance(q.ws, _WorldSpaceCameraPos)) * ((int)(_Move + 0.5) == 2 ? 0.85 + 0.25 * sin(_SeaClock * 1.7 + q.light.a * 40) : 1); return o;
            }
            half4 frag(V i) : SV_Target
            {
                tgOpen(i.ws); float3 to = _WorldSpaceCameraPos - i.ws; float d = length(to); float3 eye = to / max(d, 1e-3); half3 n = normalize(i.n); half f = 1 - abs(dot(n, eye)); half3 light = lerp(_SeaLow.rgb, _SeaUp.rgb, 0.6 + 0.4 * abs(n.y)) + i.light.rgb * 0.7;
                bool bell = (int)(_Move + 0.5) == 6; half a = i.kind > 6.5 ? saturate(i.c.a * ((bell ? 0.52 : 0.30) + 1.9 * pow(f, 1.6))) : i.c.a * (0.55 + 0.45 * f); half3 col = i.c.rgb * (light + 0.03) * a + i.glow * (0.55 + 0.45 * f) + seaColor(reflect(-eye, dot(n, eye) < 0 ? -n : n), i.ws.y) * pow(f, 4) * 0.22;
                // (thin as a soap skin at its rim: a slow play of rose, gold and green, and the light of what is behind it gathers there)
                half3 skin = 0.5 + 0.5 * cos(6.2831853 * (f * 1.15 + n.y * 0.35 + half3(0.0, 0.33, 0.62))); col += skin * light * (smoothstep(0.35, 0.95, f) * a * 0.34);
                float way = d; if (_WorldSpaceCameraPos.y > _TgWaterY && i.ws.y < _TgWaterY) way = d * (_TgWaterY - i.ws.y) / max(0.01, _WorldSpaceCameraPos.y - i.ws.y);      // (from over the water only what lies under it counts)
                half w = seaThick(way); return half4(tgSafe(col * (1 - w) + seaColor(-eye, _WorldSpaceCameraPos.y) * w * a), a) * smoothstep(0.12, 0.5, d);
            }
            ENDHLSL
        }
    }
}
