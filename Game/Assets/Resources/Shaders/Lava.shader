// Together: the hot lake in the fire mountain. A dark skin in slow plates, bright where it is torn; the plates drift out
// from the middle and are taken back at the shore. Drawn in world metres, so it has no edges of its own.
Shader "Together/Lava"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "TownLight.hlsl"
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float shore : TEXCOORD1; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.shore = i.uv.x; return o; }
            float2 h22(float2 p) { return float2(th2(p), th2(p + 41.7)); }
            // how far to the nearest tear between two plates, and the plate's own number
            float2 plates(float2 p)
            {
                float2 c = floor(p), f = p - c, best = 0; float d = 9, id = 0;
                [unroll] for (int j = -1; j <= 1; j++) [unroll] for (int i = -1; i <= 1; i++) { float2 g = float2(i, j), o = h22(c + g); o = 0.5 + 0.38 * sin(_Time.y * 0.11 + 6.2831 * o); float2 r = g + o - f; float q = dot(r, r); if (q < d) { d = q; best = r; id = th2(c + g + 3.1); } }
                float e = 9; [unroll] for (int m = -1; m <= 1; m++) [unroll] for (int k = -1; k <= 1; k++) { float2 g = float2(k, m), o = h22(c + g); o = 0.5 + 0.38 * sin(_Time.y * 0.11 + 6.2831 * o); float2 r = g + o - f; float2 w = r - best; if (dot(w, w) > 1e-4) e = min(e, dot(0.5 * (r + best), normalize(w))); }
                return float2(e, id);
            }
            half4 frag(V i) : SV_Target
            {
                float2 p = i.ws.xz; p += (float2(tn2(p * 0.21 + _Time.y * 0.03), tn2(p * 0.21 + 9.3 - _Time.y * 0.03)) - 0.5) * 3.2; float2 a = plates(p * 0.16), b = plates(p * 0.47 + 5.2); float d = distance(_WorldSpaceCameraPos, i.ws);
                float beat = 0.85 + 0.15 * sin(_Time.y * 0.7 + a.y * 9); float tear = 1 - smoothstep(0.02, 0.13 + 0.05 * a.y, a.x), small = (1 - smoothstep(0.01, 0.09, b.x)) * 0.55 * smoothstep(0.35, 0.8, a.y + tn2(p * 0.1) * 0.6), rim = 1 - smoothstep(0.0, 1.0, i.shore);
                float heat = saturate(max(max(tear, small), rim * (0.6 + 0.4 * tn2(p * 0.9 + _Time.y * 0.2)))) * beat; heat = max(heat, 0.16 + 0.10 * a.y);
                half3 c = lerp(srgb(half3(0.42, 0.10, 0.07)), srgb(half3(1.0, 0.36, 0.08)), smoothstep(0.12, 0.45, heat)); c = lerp(c, srgb(half3(1.0, 0.80, 0.34)), smoothstep(0.55, 0.95, heat)); c *= 1.0 + 1.1 * heat;
                return half4(townAir(c, i.ws), 1);
            }
            ENDHLSL
        }
    }
}
