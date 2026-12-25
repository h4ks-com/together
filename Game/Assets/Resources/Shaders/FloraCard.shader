// Together: the trees, bushes and rocks of the big land from far off: every one of them always there, as a card that
// shows the picture of its kind from the nearest side (Town/Impostor.cs made them; all kinds in one stack of pictures).
// One mesh holds the cards of a whole square of country: a corner's place is the foot of its tree, its colour says which
// kind (r), which way turned (g), how big (b) and which corner (a).
Shader "Together/FloraCard"
{
    Properties { [HideInInspector] _Albedos ("", 2DArray) = "" {} [HideInInspector] _Normals ("", 2DArray) = "" {} [HideInInspector] _Px ("", Float) = 192 [HideInInspector] _MaxLod ("", Float) = 4 }
    HLSLINCLUDE
    #include "TownLight.hlsl"
    #include "Flora.hlsl"
    TEXTURE2D_ARRAY(_Albedos); SAMPLER(sampler_Albedos); TEXTURE2D_ARRAY(_Normals); SAMPLER(sampler_Normals);
    // Of every kind there is, for everybody who draws them (one table: Forest.Pictures). It must not be a material's own: a
    // table can't be in the material's block below, and what is outside of that block the graphics card takes from whichever
    // material it drew before (then all trees, or all bushes, are looked up in the other's table and are gone).
    float4 _TgFloraCards[64];      // the middle of the thing in its own frame, and half its card's size
    float4 _TgFloraKinds[64];      // its place in its stack (under 0: it has no picture), from where on it is a card, the smallest and the biggest it grows
    CBUFFER_START(UnityPerMaterial)
        float _Px, _MaxLod;      // dots a side of one picture; the smallest size of it to use
    CBUFFER_END
    struct A { float3 p : POSITION; float4 c : COLOR; };
    struct V
    {
        float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; nointerpolation float4 fr : TEXCOORD2;
        nointerpolation float2 turn : TEXCOORD3; nointerpolation float3 it : TEXCOORD4;      // its layer, the size of picture, how much of it is there
    };
    V vert(A i)
    {
        V o = (V)0; int k = (int)(i.c.r * 255.0 + 0.5); float4 card = _TgFloraCards[k], kind = _TgFloraKinds[k]; float big = lerp(kind.z, kind.w, i.c.b), a = i.c.g * (255.0 / 256.0) * 2 * PI, sn = sin(a), cs2 = cos(a);
        float3 m = card.xyz * big, c = i.p + float3(m.x * cs2 + m.z * sn, m.y, -m.x * sn + m.z * cs2); float r = card.w * big;
        float3 toEye = _WorldSpaceCameraPos - c; float dist = max(length(toEye), 0.01); float3 v = toEye / dist;
        float tall = 2 * r / dist * _ScreenParams.y * 0.5 * abs(UNITY_MATRIX_P._m11);      // how many pixels high the card is
        // here only from where the real shape stops; far off, when it would be a speck, fewer and fewer of them
        float near = saturate((distance(i.p, _TgFloraEye) - (kind.y - 7)) / 5.0), chance = frac(dot(i.p.xz, float2(0.7548777, 0.5698403)));
        if (kind.x < -0.5 || near <= 0.0 || chance > saturate((tall - 1.6) * 0.45)) { o.cs = float4(2, 2, 2, 1); return o; }
        float3 vo = float3(v.x * cs2 - v.z * sn, v.y, v.x * sn + v.z * cs2);
        float az = atan2(vo.x, vo.z); if (az < 0) az += 2 * PI; float fa = az / (2 * PI) * 8, fe = clamp(degrees(asin(clamp(vo.y, -1, 1))) / 20.0, 0, 4);
        float3 fwd = -v, side = cross(float3(0, 1, 0), fwd); side = dot(side, side) > 1e-6 ? normalize(side) : float3(cs2, 0, -sn); float3 up = cross(fwd, side);
        int q = (int)(i.c.a * 3.0 + 0.5); float2 uv = float2(q == 1 || q == 2 ? 1 : 0, q >= 2 ? 1 : 0), s = uv * 2 - 1;
        o.ws = c + (side * s.x + up * s.y) * r; o.cs = TransformWorldToHClip(o.ws); o.uv = uv; o.fr = float4(floor(fa), floor(fe), frac(fa), frac(fe)); o.turn = float2(sn, cs2);
        o.it = float3(kind.x, clamp(log2(_Px / max(tall, 1)), 0, _MaxLod), near); return o;
    }
    half4 Sample(V i, out half4 facing)
    {
        float d = tgDither(i.cs.xy); if (d >= i.it.z && i.it.z < 0.999) discard;
        float d1 = frac(d * 5.17 + 0.61), d2 = frac(d * 7.31 + 0.37); float col = fmod(i.fr.x + (d1 < i.fr.z ? 1 : 0), 8), row = min(i.fr.y + (d2 < i.fr.w ? 1 : 0), 4);
        // (kept off the edges of its picture by half a dot of the size used: the next picture must not show)
        float2 e = exp2(i.it.y) * 0.5 / _Px, a = (float2(col, row) + clamp(i.uv, e, 1 - e)) / float2(8, 5);
        facing = SAMPLE_TEXTURE2D_ARRAY_LOD(_Normals, sampler_Normals, a, i.it.x, i.it.y); half4 c = SAMPLE_TEXTURE2D_ARRAY_LOD(_Albedos, sampler_Albedos, a, i.it.x, i.it.y);
        half cover = max(facing.a, 1e-3); c /= cover; facing.xyz /= cover; facing.a = saturate(facing.a * (1 + i.it.y * 0.6)); return c;
    }
    float3 Facing(V i, half4 f) { half3 n = normalize(f.xyz * 2 - 1); return float3(n.x * i.turn.y + n.z * i.turn.x, n.y, -n.x * i.turn.x + n.z * i.turn.y); }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+10" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target
            {
                half4 f; half4 a = Sample(i, f); clip(f.a - 0.45); half3 n = Facing(i, f); half3 c = a.rgb * townLight(i.ws, n, i.cs);
                if (a.a * 255.0 > 250.0) c += a.rgb * max(_TgTownGlow.rgb, 0.8) * 1.6;
                return half4(townAir(c, i.ws), 1);
            }
            ENDHLSL
        }
    }
}
