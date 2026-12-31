// Together: a town thing seen from far off (Town/Impostor.cs). A card turned to the eye shows the thing as drawn from the
// nearest of 8 sides and 5 heights (the two nearest of each mixed, so walking or flying round it never jumps),
// lit by the town's light of the moment from the way each bit faces, with its lit windows and lamps, and the air between.
Shader "Together/TownImpostor"
{
    Properties { [HideInInspector] _Albedo ("", 2D) = "black" {} [HideInInspector] _Normal ("", 2D) = "black" {} }
    HLSLINCLUDE
    #include "TownLight.hlsl"
    #include "Flora.hlsl"
    TEXTURE2D(_Albedo); SAMPLER(sampler_Albedo); TEXTURE2D(_Normal); SAMPLER(sampler_Normal);
    float4 _Card;           // xyz: the middle of the thing in its own frame; w: the card's half size
    float _Sway;            // how far its top goes in a gust (0: not a thing that bends)
    float _Px, _MaxLod;     // pixels a side of one view in the pictures; the smallest picture to use
    struct A { float4 p : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V
    {
        float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1;
        nointerpolation float4 fr : TEXCOORD2;      // the nearer side and height, and how far on to the next
        nointerpolation float3 rx : TEXCOORD3; nointerpolation float3 ry : TEXCOORD4; nointerpolation float3 rz : TEXCOORD5;
        nointerpolation float lod : TEXCOORD6;
    };
    V vert(A i)
    {
        V o; UNITY_SETUP_INSTANCE_ID(i);
        float4x4 M = GetObjectToWorldMatrix(); float3x3 R = (float3x3)M;
        float3 c = mul(M, float4(_Card.xyz, 1)).xyz; float r = _Card.w;
        float3 toEye = _WorldSpaceCameraPos - c; float dist = max(length(toEye), 0.01); float3 v = toEye / dist;
        float3 vo = mul(transpose(R), v);                                    // the eye's way in the thing's own frame
        float az = atan2(vo.x, vo.z); if (az < 0) az += 2 * PI;
        float fa = az / (2 * PI) * 8, fe = clamp(degrees(asin(clamp(vo.y, -1, 1))) / 20.0, 0, 4);
        float3 fwd = -v; float3 side = cross(float3(0, 1, 0), fwd);
        side = dot(side, side) > 1e-6 ? normalize(side) : normalize(R._m00_m10_m20);  // (straight down: any level way will do)
        float3 up = cross(fwd, side);
        float2 s = i.uv * 2 - 1; o.ws = c + (side * s.x + up * s.y) * r;
        if (_Sway > 0) { float3 foot = M._m03_m13_m23; o.ws += tgWind(float3(foot.x, o.ws.y, foot.z), pow(saturate((o.ws.y - foot.y) / max(1.7 * r, 0.1)), 2) * _Sway, 0, dot(foot.xz, float2(0.31, 0.23))); }
        o.cs = TransformWorldToHClip(o.ws); o.uv = i.uv;
        o.fr = float4(floor(fa), floor(fe), frac(fa), frac(fe));
        o.rx = R._m00_m10_m20; o.ry = R._m01_m11_m21; o.rz = R._m02_m12_m22;
        float tall = 2 * r / dist * _ScreenParams.y * 0.5 * abs(UNITY_MATRIX_P._m11);      // how many pixels high the card is (abs: drawn into a picture first, the projection is upside down)
        o.lod = clamp(log2(_Px / max(tall, 1)), 0, _MaxLod);
        return o;
    }
    // How the thing looks from here: its pictures from the nearest two sides and the nearest two heights, mixed (a sieve that took each dot from one or the other was sand that ran over
    // the thing as the eye moved). c: its color, glow: the light of its windows and lamps, n: which way it faces, in its own frame, cover: how much of the dot it fills.
    struct Look { half3 c, glow, n; half cover; };
    Look Seen(V i)
    {
        Look o = (Look)0; float all = 0;
        [unroll] for (int k = 0; k < 4; k++)
        {
            float w = ((k & 1) ? i.fr.z : 1 - i.fr.z) * ((k & 2) ? i.fr.w : 1 - i.fr.w);
            [branch] if (w > 0.04)
            {
                float2 a = (float2(fmod(i.fr.x + (k & 1), 8), min(i.fr.y + (k >> 1), 4)) + i.uv) / float2(8, 5); half4 f = SAMPLE_TEXTURE2D_LOD(_Normal, sampler_Normal, a, i.lod), c = SAMPLE_TEXTURE2D_LOD(_Albedo, sampler_Albedo, a, i.lod);
                half code = c.a / max(f.a, 1e-3) * 255.0; if (code > 0.5 && code < 250.0) o.glow += w * f.a * smoothstep(0, 0.03, min(0.82, _TgTownLit * 2.5) * 1.03 - 1 + (code - 1) / 199.0) * (0.55 + 0.4 * frac(code * 0.37)) * _TgTownGlow.rgb; if (code > 250.0) o.glow += w * c.rgb * _TgTownGlow.rgb * 1.6;
                o.c += w * c.rgb; o.n += w * f.xyz; o.cover += w * f.a; all += w;
            }
        }
        // the pictures were drawn on nothing, so their smaller copies (and the edges between pixels) are mixed with
        // nothing: take the thing's own colour and facing back out of the mix
        half cover = max(o.cover, 1e-3); o.c /= cover; o.glow /= cover; o.n = o.n / cover * 2 - 1;
        // and keep a thin outline as wide as it was: the smaller the copy, the more each bit of cover counts
        o.cover = saturate(o.cover / all * (1 + i.lod * 0.6)); return o;
    }
    half3 Turned(V i, half3 n) { n = tgUnit(n, float3(0, 1, 0)); return normalize(i.rx * n.x + i.ry * n.y + i.rz * n.z); }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half4 frag(V i, out uint parts : SV_Coverage) : SV_Target
            {
                Look o = Seen(i); parts = tgParts(i.cs.xy, 0, saturate((o.cover - 0.22) * 2.1) * 1.001); if (parts == 0) discard;
                return half4(tgSafe(townAir(o.c * townLight(i.ws, Turned(i, o.n), i.cs) + o.glow, i.ws)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half frag(V i) : SV_Target { clip(Seen(i).cover - 0.45); return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half4 frag(V i) : SV_Target
            {
                Look o = Seen(i); clip(o.cover - 0.45); return half4(Turned(i, o.n), 0);
            }
            ENDHLSL
        }
    }
}
