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
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float2 uv : TEXCOORD2; half4 c : COLOR; };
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
                if (glass) { glow = step(1 - _TgTownLit, (code - 1) / 199.0) * (0.55 + 0.4 * frac(code * 0.37)); paint = 0.92 + 0.12 * saturate(frac(flat2.x * 0.35 + flat2.y * 0.5) * 3 - 1.8); }
                half3 light = townLight(i.ws, n, i.cs);
            #if defined(_SCREEN_SPACE_OCCLUSION)
                half ao = smoothstep(0.25, 0.8, SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs))); light *= lerp(lookShadeTint(half3(0.74, 0.66, 0.84)), 1, ao);
            #endif
                half3 c = base * paint * light;
                if (glass || pane > 0) { half3 v = normalize(_WorldSpaceCameraPos - i.ws); half fr = 0.08 + 0.5 * pow(1 - saturate(dot(n, v)), 4); half3 r = reflect(-v, n); half3 mirrored = _TgTownFar.rgb * 0.9 + 0.05; UNITY_BRANCH if (_TgLook2.y > 0.5) mirrored = townRealSky(normalize(half3(r.x, max(r.y, 0.03), r.z)), 0.05); c = lerp(c, mirrored, fr * (glass ? 1 : pane)); }
                c += glow * _TgTownGlow.rgb;
                if (!wall && code > 250.0) c += base * _TgTownGlow.rgb * 1.6;
                return half4(townAir(c, i.ws), 1);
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
            struct V { float4 cs : SV_POSITION; half4 n : TEXCOORD0; };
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
