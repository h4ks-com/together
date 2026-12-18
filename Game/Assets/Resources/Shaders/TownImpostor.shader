// Together: a town thing seen from far off (Town/Impostor.cs). A card turned to the eye shows the thing as drawn from the
// nearest of 8 sides and 5 heights (a dither mixes the two nearest of each, so walking or flying round it never jumps),
// lit by the town's light of the moment from the way each bit faces, with its lit windows and lamps, and the air between.
Shader "Together/TownImpostor"
{
    Properties { [HideInInspector] _Albedo ("", 2D) = "black" {} [HideInInspector] _Normal ("", 2D) = "black" {} }
    HLSLINCLUDE
    #include "TownLight.hlsl"
    TEXTURE2D(_Albedo); SAMPLER(sampler_Albedo); TEXTURE2D(_Normal); SAMPLER(sampler_Normal);
    float4 _Card;           // xyz: the middle of the thing in its own frame; w: the card's half size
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
        o.cs = TransformWorldToHClip(o.ws); o.uv = i.uv;
        o.fr = float4(floor(fa), floor(fe), frac(fa), frac(fe));
        o.rx = R._m00_m10_m20; o.ry = R._m01_m11_m21; o.rz = R._m02_m12_m22;
        float tall = 2 * r / dist * _ScreenParams.y * 0.5 * abs(UNITY_MATRIX_P._m11);      // how many pixels high the card is (abs: drawn into a picture first, the projection is upside down)
        o.lod = clamp(log2(_Px / max(tall, 1)), 0, _MaxLod);
        return o;
    }
    // which view this pixel shows: the dither picks between the two nearest sides and the two nearest heights
    half4 Sample(V i, out half4 facing)
    {
        float d = frac(52.9829189 * frac(dot(i.cs.xy, float2(0.06711056, 0.00583715)))), d2 = frac(d * 7.31 + 0.37);
        float col = fmod(i.fr.x + (d < i.fr.z ? 1 : 0), 8), row = min(i.fr.y + (d2 < i.fr.w ? 1 : 0), 4);
        float2 a = (float2(col, row) + i.uv) / float2(8, 5);
        facing = SAMPLE_TEXTURE2D_LOD(_Normal, sampler_Normal, a, i.lod);
        half4 c = SAMPLE_TEXTURE2D_LOD(_Albedo, sampler_Albedo, a, i.lod);
        // the pictures were drawn on nothing, so their smaller copies (and the edges between pixels) are mixed with
        // nothing: take the thing's own colour and facing back out of the mix
        half cover = max(facing.a, 1e-3); c /= cover; facing.xyz /= cover;
        // and keep a thin outline as wide as it was: the smaller the copy, the more each bit of cover counts
        facing.a = saturate(facing.a * (1 + i.lod * 0.6));
        return c;
    }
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
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half4 frag(V i) : SV_Target
            {
                half4 f; half4 a = Sample(i, f); clip(f.a - 0.45);
                half3 n = normalize(f.xyz * 2 - 1); n = normalize(i.rx * n.x + i.ry * n.y + i.rz * n.z);
                half code = a.a * 255.0; half3 c = a.rgb * townLight(i.ws, n, i.cs);
                if (code > 0.5 && code < 250.0) c += step(1 - _TgTownLit, (code - 1) / 199.0) * (0.55 + 0.4 * frac(code * 0.37)) * _TgTownGlow.rgb;
                if (code > 250.0) c += a.rgb * _TgTownGlow.rgb * 1.6;
                return half4(townAir(c, i.ws), 1);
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
            half frag(V i) : SV_Target { half4 f; Sample(i, f); clip(f.a - 0.45); return i.cs.z; }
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
                half4 f; Sample(i, f); clip(f.a - 0.45);
                half3 n = normalize(f.xyz * 2 - 1); return half4(normalize(i.rx * n.x + i.ry * n.y + i.rz * n.z), 0);
            }
            ENDHLSL
        }
    }
}
