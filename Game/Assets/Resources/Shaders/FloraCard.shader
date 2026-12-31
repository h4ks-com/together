// Together: the trees, bushes and rocks of the big land from far off: every one of them always there, as a card that
// shows the picture of its kind from the nearest side (Town/Impostor.cs made them; all kinds in one stack of pictures).
// One mesh holds the cards of a whole square of country: a corner's place is the foot of its tree, its colour says which
// kind (r), which way turned (g), how big (b), which corner and how thick the wood stands round it (a).
// The trees' own pictures (World/TreeShapes.cs, _Grid.w 1) go softly from one side of the tree to the next as one walks round it.
Shader "Together/FloraCard"
{
    Properties { [HideInInspector] _Albedos ("", 2DArray) = "" {} [HideInInspector] _Normals ("", 2DArray) = "" {} [HideInInspector] _Px ("", Float) = 192 [HideInInspector] _MaxLod ("", Float) = 4 [HideInInspector] _Grid ("", Vector) = (8, 5, 20, 0) }
    HLSLINCLUDE
    #include "TownLight.hlsl"
    #include "Flora.hlsl"
    TEXTURE2D_ARRAY(_Albedos); SAMPLER(sampler_Albedos); TEXTURE2D_ARRAY(_Normals); SAMPLER(sampler_Normals);
    // Of every kind there is, for everybody who draws them (one table: Forest.Pictures). It must not be a material's own: a
    // table can't be in the material's block below, and what is outside of that block the graphics card takes from whichever
    // material it drew before (then all trees, or all bushes, are looked up in the other's table and are gone).
    float4 _TgFloraCards[64];      // the middle of the thing in its own frame, and half its card's size
    float4 _TgFloraKinds[64];      // its place in its stack (under 0: it has no picture), from where on it is a card, the smallest and the biggest it grows
    float _TgFloraSway[64];        // how far its top goes in a gust, for one of its full size (Forest.cs)
    CBUFFER_START(UnityPerMaterial)
        float _Px, _MaxLod;      // dots a side of one picture; the smallest size of it to use
        float4 _Grid;            // pictures round a thing, and one above the other, how many degrees between those; 1: a tree's (color times cover, and the cover, in one; facing, half as fine, and the sun its leaves let through, in the other)
    CBUFFER_END
    struct A { float3 p : POSITION; float4 c : COLOR; };
    struct V
    {
        float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; nointerpolation float4 fr : TEXCOORD2;
        nointerpolation float2 turn : TEXCOORD3; nointerpolation half4 leaf : TEXCOORD5; nointerpolation float4 it : TEXCOORD4;      // leaf: its own green, and whether it is a thing with leaves at all; its layer, the size of picture, how much of it is there, how thick the wood is about it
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
        float az = atan2(vo.x, vo.z); if (az < 0) az += 2 * PI; float fa = az / (2 * PI) * _Grid.x, fe = clamp(degrees(asin(clamp(vo.y, -1, 1))) / _Grid.z, 0, _Grid.y - 1);
        float3 fwd = -v, side = cross(float3(0, 1, 0), fwd); side = dot(side, side) > 1e-6 ? normalize(side) : float3(cs2, 0, -sn); float3 up = cross(fwd, side);
        int w = (int)(i.c.a * 255.0 + 0.5), q = w & 3; float2 uv = float2(q == 1 || q == 2 ? 1 : 0, q >= 2 ? 1 : 0), s = uv * 2 - 1;
        o.ws = c + (side * s.x + up * s.y) * r; float sway = _TgFloraSway[k]; o.leaf = sway > 0 ? half4(tgLeafTint(i.p.xz), 1) : half4(1, 1, 1, 0);
        if (sway > 0 && tall > 24) { float gust; o.ws += tgTree(o.ws, float3(i.p.x, o.ws.y, i.p.z), saturate((o.ws.y - i.p.y) / max(m.y + r * 0.7, 0.1)), 0, sway * saturate((tall - 24) / 40), gust); }      // (it leans as the whole shape does; from so far that it would be less than a dot, no more)
        o.cs = TransformWorldToHClip(o.ws); o.uv = uv; o.fr = float4(floor(fa), floor(fe), frac(fa), frac(fe)); o.turn = float2(sn, cs2);
        o.it = float4(kind.x, clamp(log2(_Px / max(tall, 1)), 0, _MaxLod), near, (w >> 2) / 63.0); return o;
    }
    struct Seen { half3 c; float3 n; half cover, thin; bool glows; };
    // One of its pictures, added in so far as w says.
    void Add(V i, float2 cell, half w, inout half4 c, inout half4 f)
    {
        // (kept off the edges of its picture by half a dot of the size used: the next picture must not show)
        float fine = _Grid.w > 0.5 ? max(i.it.y - 1, 0) : i.it.y; float2 e = exp2(i.it.y) * 0.5 / _Px, g = _Grid.w > 0.5 ? exp2(fine) / _Px : e, at = clamp(i.uv, e, 1 - e), am = clamp(i.uv, g, 1 - g);
        c += SAMPLE_TEXTURE2D_ARRAY_LOD(_Albedos, sampler_Albedos, (cell + at) / _Grid.xy, i.it.x, i.it.y) * w; f += SAMPLE_TEXTURE2D_ARRAY_LOD(_Normals, sampler_Normals, (cell + am) / _Grid.xy, i.it.x, fine) * w;
    }
    Seen Sample(V i)
    {
        Seen o; half4 c = 0, f = 0; float2 a = i.fr.xy, b = float2(fmod(a.x + 1, _Grid.x), min(a.y + 1, _Grid.y - 1));
        // (mostly one side of it alone; between two of them the one goes over into the other by and by)
        half2 k = smoothstep(0.22, 0.78, i.fr.zw);
        UNITY_BRANCH if (k.x < 1 && k.y < 1) Add(i, a, (1 - k.x) * (1 - k.y), c, f);
        UNITY_BRANCH if (k.x > 0 && k.y < 1) Add(i, float2(b.x, a.y), k.x * (1 - k.y), c, f);
        UNITY_BRANCH if (k.x < 1 && k.y > 0) Add(i, float2(a.x, b.y), (1 - k.x) * k.y, c, f);
        UNITY_BRANCH if (k.x > 0 && k.y > 0) Add(i, b, k.x * k.y, c, f);
        UNITY_BRANCH if (_Grid.w > 0.5) { half s = max(c.a, 1e-3); o.c = c.rgb / s; o.cover = saturate(c.a * (1 + i.it.y * 0.5)); half3 d = f.xyz - 0.5 * s; o.n = d; o.thin = saturate(f.a / s); o.glows = o.thin > 0.93; }
        else { half s = max(f.a, 1e-3); o.c = c.rgb / s; o.cover = saturate(f.a * (1 + i.it.y * 0.6)); o.n = f.xyz / s * 2 - 1; o.thin = i.leaf.a; o.glows = c.a / s * 255.0 > 250.0; }
        o.n = tgUnit(o.n, float3(0, 1, 0)); o.n = float3(o.n.x * i.turn.y + o.n.z * i.turn.x, o.n.y, -o.n.x * i.turn.x + o.n.z * i.turn.y); return o;
    }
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
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i, out uint parts : SV_Coverage) : SV_Target
            {
                Seen o = Sample(i); parts = tgInside(o.cover + 0.05, float2(ddx(o.cover), ddy(o.cover))); if (i.it.z < 0.999) parts &= tgParts(i.cs.xy, 0, i.it.z); if (parts == 0) discard;
                float3 way = i.ws - _WorldSpaceCameraPos; float away = length(way); half3 v = way / away; half most = max(o.c.r, max(o.c.g, o.c.b));
                bool tree = _Grid.w > 0.5; half leaf = tree ? saturate(o.thin * 6) : i.leaf.a, pink = leaf * saturate((o.c.r - o.c.g) / max(o.c.r, 0.001) * 5);
                half full = tree ? saturate((most - min(o.c.r, min(o.c.g, o.c.b))) / max(most, 0.001) * 2.5) * leaf * (1 - 0.85 * pink) : 1; half3 c = o.c * lerp(half3(1, 1, 1), i.leaf.rgb, full);
                if (tree)
                {
                    // a wood from far off is one body: the feet of its trees lie in the shade of the others, and its crowns catch the sky together
                    half deep = i.it.w * smoothstep(80, 260, away); c *= lerp(half3(1, 1, 1), half3(0.42, 0.54, 0.68), deep * (1 - smoothstep(0.30, 0.78, i.uv.y)));
                    o.n = tgUnit(o.n + float3(0, 0.55, 0) * smoothstep(150, 1300, away), float3(0, 1, 0));
                }
                half3 light = townLight(i.ws, o.n, i.cs); if (tree) light = lerp(light, dot(light, half3(0.3333, 0.3333, 0.3333)) * half3(1.03, 0.96, 1.08), 0.53 * pink); Light sun = GetMainLight();
                // (a card throws no shade on itself: what lies low in the crown, away from the sun, or is wood under the leaves has it from here)
                if (tree) { half open = i.uv.y * 0.85 + 0.42 * dot(o.n, sun.direction) - 0.30 * (1 - leaf); light *= lerp(half3(0.40, 0.46, 0.58), half3(1, 1, 1), smoothstep(0.05, 0.85, open)); }
                half3 lit = c * light;
                if (tree) lit += c * lerp(half3(1.17, 1.08, 0.40), half3(1.05, 0.80, 0.92), pink) * sun.color * (townClouded * 0.8 * tgFarGlow(v, o.n, sun.direction, o.thin));
                else if (i.leaf.a > 0.5) lit += c * half3(1.10, 1.08, 0.52) * sun.color * (townClouded * tgThrough(v, o.n, sun.direction));
                if (o.glows) lit += o.c * max(_TgTownGlow.rgb, 0.8) * 1.6;
                return half4(tgSafe(townAir(lit, i.ws)), 1);
            }
            ENDHLSL
        }
    }
}
