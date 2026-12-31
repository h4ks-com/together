// Together: the town's buildings and things, all painted by their own vertices. colour.a: 0 plain; 1..200 a pane of
// glass (its number decides whether it is lit tonight); 255 a lamp. uv: windows drawn on the plain far-off shapes
// (x counts bays, y floors; colour.a is then the wall's look: TownFar.hlsl), or x = -2 for roof tiles (y: metres down the
// slope), or (-1, more than 0): a flat panel of a plain wall piece that stands for a thing with a shape of its own (a
// window and its frame, a shutter, a door, a band): marked, as strongly as uv.y says, in the picture of which way
// things face, and the ink lines (Shaders/InkOutline) are drawn round the mark. TG_DRESS: a far-off building's dress,
// left out wherever its own walls are drawn (uv1: which building).
Shader "Together/Town"
{
    Properties { [HideInInspector] _Dummy ("", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ TG_DRESS
            #include "TownLight.hlsl"
            #include "TownFar.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; float4 d : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; centroid half3 n : TEXCOORD1; float2 uv : TEXCOORD2; centroid half4 c : COLOR; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; o.c = half4(srgb(i.c.rgb), i.c.a);
            #if defined(TG_DRESS)
                if (tgDressHidden(i.d)) o.cs = float4(2, 2, 2, 1);      // (all its corners outside the screen: not drawn)
            #endif
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half3 n = normalize(i.n); half3 base = i.c.rgb; half code = i.c.a * 255.0; half glow = 0, pane = 0;
                float2 flat2 = abs(n.y) > 0.6 ? i.ws.xz : float2(dot(i.ws.xz, float2(-n.z, n.x)), i.ws.y);
                half paint = 0.93 + 0.09 * smoothstep(0.35, 0.65, tn2(flat2 * 0.9)) + 0.05 * smoothstep(0.4, 0.6, tn2(flat2 * 3.1));
                paint = lerp(paint, 1.0, _TgCel.w);      // (the anime look: flat colour fields)
                {
                    // washes, meters wide, laid over one another as a painter would: warm where light, cool where dark; and rain down whatever stands upright. Gone before they are finer than a dot
                    float px = max(length(ddx(i.ws)), length(ddy(i.ws))); half s = tn2(flat2 * 0.31 + 3.7) * 0.65 + tn2(flat2 * 0.83 + 11.0) * 0.35; s = (smoothstep(0.30, 0.40, s) + smoothstep(0.47, 0.55, s) + smoothstep(0.62, 0.72, s)) * 0.333 - 0.5; s *= 1 - smoothstep(0.5, 1.4, px);
                    half rain = smoothstep(0.52, 0.85, tn2(float2(flat2.x * 6.5, flat2.y * 0.33))) * saturate(1 - abs(n.y) * 3) * (1 - smoothstep(0.03, 0.10, px)); half3 wash = (1 + 0.15 * s) * lerp(1, s > 0 ? half3(1.05, 1.0, 0.90) : half3(0.94, 0.98, 1.08), abs(s)) * lerp(1, half3(0.84, 0.85, 0.82), rain * 0.8);
                    if (code < 0.5 || i.uv.x > -0.5) base *= wash;
                }
                bool wall = i.uv.x > -0.5, glass = !wall && code > 0.5 && code < 250.0;
                if (wall)
                {
                    // a far-off wall: its windows, shutters and shop fronts, by its look
                    half3 wc; half lit; farWall(i.uv, code, base, wc, pane, lit); base = wc; glow = pane * lit;
                }
                else if (i.uv.x < -1.5)
                {
                    float q = frac(i.uv.y / 0.36); float far = saturate(fwidth(i.uv.y) * 2.2);      // rows of tiles
                    paint *= lerp(0.80 + 0.22 * smoothstep(0.0, 0.35, q), 0.97, far) * (0.94 + 0.12 * th2(floor(float2(dot(i.ws.xz, normalize(float2(-n.z, n.x) + 1e-4)) / 0.25, i.uv.y / 0.36))) * (1 - far));
                }
                if (glass) { glow = smoothstep(0, 0.03, min(0.82, _TgTownLit * 2.5) * 1.03 - 1 + (code - 1) / 199.0) * (0.55 + 0.4 * frac(code * 0.37)); paint = 0.92 + 0.12 * saturate(frac(flat2.x * 0.35 + flat2.y * 0.5) * 3 - 1.8); }
                half3 light = townLight(i.ws, n, i.cs);
            #if defined(_SCREEN_SPACE_OCCLUSION)
                half ao = smoothstep(0.25, 0.8, SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs))); light *= lerp(lookShadeTint(half3(0.74, 0.66, 0.84)), 1, ao);
            #endif
                {
                    // from dusk on a town lights itself: what its lamps and windows throw about comes back off everything a little, warm, and dark wood and slate still show what they are
                    half eve = smoothstep(0.02, 0.10, _TgTownLit); light += eve * half3(0.105, 0.076, 0.050) * (0.55 + 0.45 * saturate(1 - n.y)); base *= lerp(1, clamp(0.085 / max(dot(base, half3(0.2126, 0.7152, 0.0722)), 0.01), 1, 3), eve);
                }
                half3 c = base * paint * light;
                if (glass || pane > 0) { half3 v = normalize(_WorldSpaceCameraPos - i.ws); half fr = 0.08 + 0.5 * pow(1 - saturate(dot(n, v)), 4); half3 r = reflect(-v, n); half3 mirrored = _TgTownFar.rgb * 0.9 + 0.05; UNITY_BRANCH if (_TgLook2.y > 0.5) mirrored = townRealSky(normalize(half3(r.x, max(r.y, 0.03), r.z)), 0.05); c = lerp(c, mirrored, fr * (glass ? 1 : pane)); }
                c += glow * _TgTownGlow.rgb * lerp(1, half3(2.1, 1.70, 1.15), smoothstep(120.0, 400.0, length(_WorldSpaceCameraPos - i.ws)));
                if (!wall && code > 250.0) c += base * _TgTownGlow.rgb * 1.6;
                return half4(tgSafe(townAir(c, i.ws)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "TownShadow.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ TG_DRESS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "TownFar.hlsl"
            struct A { float4 p : POSITION; float4 d : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert(A i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i); float4 cs = TransformObjectToHClip(i.p.xyz);
            #if defined(TG_DRESS)
                if (tgDressHidden(i.d)) cs = float4(2, 2, 2, 1);
            #endif
                return cs;
            }
            half frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ TG_DRESS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "TownFar.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 d : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; centroid half4 n : TEXCOORD0; };
            float _TgWallMarks;
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); o.cs = TransformObjectToHClip(i.p.xyz); o.n.xyz = TransformObjectToWorldNormal(i.n);
                // a flat panel standing for a window with its frame, a shutter, a door, a band (uv -1, more than 0):
                // marked, in the fourth number of this picture, which nothing else reads; the ink lines go round the mark
                // (see Shaders/InkOutline: facing)
                o.n.w = _TgWallMarks > 0.5 && i.uv.x < -0.5 && i.uv.x > -1.5 ? saturate(i.uv.y) * 0.5 : 0.0;
            #if defined(TG_DRESS)
                if (tgDressHidden(i.d)) o.cs = float4(2, 2, 2, 1);
            #endif
                return o;
            }
            half4 frag(V i) : SV_Target { return half4(normalize(i.n.xyz), i.n.w); }
            ENDHLSL
        }
    }
}
