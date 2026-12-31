// What things are made of, for Painted.shader: grain and varnish, thread and nap, glaze, beaten metal, hide, paper, brushwork.
// The matters are drawn beforehand (Art/overhaul/matter/make_maps.py, sixteen squares in one stack, put together by Scripts/World/MatterMaps.cs);
// here they are laid over a thing along its own measure and colored with its own color. Which matter a material is made of: _Matter
// (Scripts/Build/Matters.cs knows it by the material's name).
//
//   tg_at(inOS, piece, paint)   before anything else: where on the thing we are (tg_inside in the vertex program), the piece it belongs to
//                               (TEXCOORD3: Editor/TogetherPieces.cs), what is painted on its points (COLOR). Without it: all worked out from the place.
//   tg_albedo(ws, n, uv0)       its color; works out the relief and the shine on the way
//   tg_relief(n)                the way the face looks with its relief (after tg_albedo)
//   tg_shine()                  x how glossy, 0 to 1; y how much of a metal, 0 or 1 (after tg_albedo)
#ifndef TG_MATTER
#define TG_MATTER

TEXTURE2D_ARRAY(_TgMatter); SAMPLER(sampler_TgMatter);
float _TgMatterOn;      // 1 once the stack is there; before that everything is as plain as it was

static float3 tgm_in = float3(0, 0, 0);          // the place on the thing, in metres of its own
static float4 tgm_piece = float4(0, 0, 0, 0);    // xyz the place in the piece's own measure (x along its grain); w 1 and up to 2: which piece; 0: none known
static half3 tgm_paint = half3(1, 1, 1);         // what is painted on its points
static bool tgm_told = false;
static half3 tgm_slope = half3(0, 0, 0);         // which way, and how steeply, the surface rises (in the world)
static half tgm_gloss = 0, tgm_metal = 0;

float3 tg_inside(float3 positionOS)
{
    float4x4 m = UNITY_MATRIX_M;
    return positionOS * float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
}
void tg_at(float3 inside, float4 piece, half3 paint) { tgm_in = inside; tgm_piece = piece; tgm_paint = paint; tgm_told = true; }

// ------------------------------------------------------------------ the matters

#define TGM_WOOD 1
#define TGM_PAINTEDWOOD 2
#define TGM_VELVET 5
#define TGM_LEATHER 7
#define TGM_PLASTER 11
#define TGM_PAPER 12
#define TGM_GLAZE 13
#define TGM_STONE 14
#define TGM_ENAMEL 21
#define TGM_COUNT 25
// which square, metres to one repeat along and across, how much of its relief
static const float4 TGM_A[TGM_COUNT] = {
    float4(8, 1.20, 1.20, 0.0),       //  0 not said
    float4(0, 1.60, 0.40, 1.0),       //  1 varnished wood
    float4(8, 0.90, 0.90, 1.0),       //  2 painted wood
    float4(1, 0.20, 0.20, 1.0),       //  3 woven cloth
    float4(2, 0.24, 0.24, 0.9),       //  4 knitted wool
    float4(3, 0.60, 0.60, 1.0),       //  5 velvet
    float4(4, 0.36, 0.36, 1.0),       //  6 a rug's pile
    float4(5, 0.24, 0.24, 1.0),       //  7 leather
    float4(6, 0.50, 0.25, 1.0),       //  8 brushed metal
    float4(7, 0.26, 0.26, 1.0),       //  9 beaten metal
    float4(6, 0.80, 0.40, 0.3),       // 10 polished metal
    float4(8, 1.20, 1.20, 1.0),       // 11 painted plaster (measured in the world, so that walls run on)
    float4(9, 0.24, 0.24, 1.0),       // 12 paper
    float4(10, 0.36, 0.36, 1.0),      // 13 glazed ware
    float4(11, 0.50, 0.50, 1.0),      // 14 stone, brick, bare clay
    float4(12, 0.20, 0.20, 1.0),      // 15 basketwork
    float4(13, 0.26, 0.26, 0.8),      // 16 plush and fur
    float4(14, 0.20, 0.20, 0.8),      // 17 curly wool
    float4(6, 0.30, 0.16, 0.6),       // 18 satin and silk
    float4(10, 0.50, 0.50, 0.35),     // 19 plastic
    float4(11, 0.34, 0.34, 0.25),     // 20 rubber
    float4(10, 0.50, 0.50, 0.5),      // 21 enamel and lacquer
    float4(10, 0.22, 0.22, 0.5),      // 22 soft and grown things
    float4(10, 0.50, 0.50, 0.2),      // 23 glass
    float4(9, 0.32, 0.32, 1.5) };     // 24 felt
// how much of its light and dark, how much of its second tone, how glossy, how much of a metal
static const half4 TGM_B[TGM_COUNT] = {
    half4(0, 0, 0.12, 0), half4(0.62, 0.36, 0.68, 0), half4(0.22, 0.04, 0.42, 0), half4(0.52, 0.55, 0.05, 0), half4(0.46, 0.50, 0.03, 0),
    half4(0.40, 0.16, 0.08, 0), half4(0.52, 0.45, 0, 0), half4(0.60, 0.50, 0.50, 0), half4(0.38, 0.30, 0.66, 1), half4(0.55, 0.35, 0.72, 1),
    half4(0.12, 0.10, 0.92, 1), half4(0.24, 0.07, 0.16, 0), half4(0.42, 0.30, 0.10, 0), half4(0.42, 0.15, 0.88, 0), half4(0.62, 0.50, 0.14, 0),
    half4(0.58, 0.50, 0.24, 0), half4(0.58, 0.40, 0.04, 0), half4(0.52, 0.45, 0, 0), half4(0.22, 0, 0.55, 0), half4(0.14, 0, 0.56, 0),
    half4(0.14, 0.10, 0.18, 0), half4(0.24, 0.08, 0.86, 0), half4(0.28, 0, 0.36, 0), half4(0.06, 0, 0.94, 0), half4(0.70, 0.45, 0, 0) };
// how warm its second tone is, how much paler seen aslant (nap), how it wears on edges, how it darkens in creases
static const half4 TGM_C[TGM_COUNT] = {
    half4(0, 0, 0, 0), half4(1, 0, 0.30, 0.35), half4(0, 0, 0.25, 0.25), half4(0, 0.12, 0.25, 0.25), half4(0, 0.15, 0.20, 0.30),
    half4(0, 0.60, 0.25, 0.35), half4(0, 0.18, 0.10, 0.25), half4(1, 0, 0.55, 0.45), half4(0, 0, 0.40, 0.40), half4(0.8, 0, 0.55, 0.65),
    half4(0, 0, 0.20, 0.45), half4(0, 0, 0, 0), half4(0.5, 0, 0.15, 0.15), half4(0.5, 0, 0, 0.70), half4(0.6, 0, 0.30, 0.40),
    half4(1, 0, 0.25, 0.45), half4(0.4, 0.30, 0.15, 0.40), half4(0, 0.20, 0.10, 0.35), half4(0, 0.35, 0.15, 0.25), half4(0, 0, 0.15, 0.20),
    half4(0, 0, 0.20, 0.20), half4(0, 0, 0, 0.45), half4(0.4, 0, 0.10, 0.30), half4(0, 0, 0.10, 0.10), half4(0, 0.20, 0.15, 0.25) };

// Where a thing meets the floor it stands on: a soft dark foot, deepest right at the floor, so that nothing seems to hover. Read from the shade painted on its
// points (TogetherPaintedLight: how low they lie, 0.3 at the foot of an upright face, more on what looks down). Indoors only; still, and as wide as the thing is tall.
half3 tg_foot(half3 paint, half room)
{
    half r = max(paint.r, 0.02), low = saturate((r - paint.b) / r);
    return lerp(half3(1, 1, 1), half3(0.56, 0.45, 0.44), room * smoothstep(0.250, 0.300, low) * (1.0 - 0.2 * smoothstep(0.305, 0.36, low)));
}

// a color lighter (t above nought) or darker (below), as a painter mixes it: the dark richer and warmer, the light paler
half3 tgm_tone(half3 c, half t)
{
    t = clamp(t, -1.2, 1.0);
    return pow(clamp(c, 0.012, 1.0), 1.0 - t * 0.85) * (1.0 + t * half3(0.30, 0.24, 0.15)) + max(c - 1.0, 0);
}

half4 tgm_read(float2 uv, float4 d, half square_)
{
    half4 r = SAMPLE_TEXTURE2D_ARRAY_GRAD(_TgMatter, sampler_TgMatter, uv, square_, d.xy, d.zw);
    return half4(r.x * 2.0 - 1.0, r.y, r.zw * 2.0 - 1.0);
}
// a slope on the flat picture of a face (tg_planar), as a slope in the measure it was taken in
half3 tgm_lift(half3 n, half2 g)
{
    half3 a = abs(n);
    if (a.y > a.x && a.y > a.z) return half3(g.x, 0, g.y);
    return a.x > a.z ? half3(0, g.y, g.x) : half3(g.x, g.y, 0);
}

// a block, a tile, a board: f how far across it (0 to 1), size its metres, gap the joint's width, bend how far in from its edge it rounds off;
// xy the slope there, z 1 on it and 0 in the joint. (px: a pixel, in metres: wider than the joint, the joint melts away)
half3 tgm_edge(float2 f, float2 size, float gap, float bend, float2 px)
{
    float2 d = min(f, 1.0 - f) * size - gap * 0.5, on = saturate(d / max(px, 1e-5) + 0.5);
    float2 far = saturate(1.5 - px / max(gap, 1e-5) * 0.6);
    float2 r = saturate(1.0 - d / bend) * step(0, d);
    float2 g = (f < 0.5 ? 1.0 : -1.0) * r * r * 0.55 * saturate(1.5 - px / bend);
    return half3(g, lerp(1.0, on.x, far.x) * lerp(1.0, on.y, far.y));
}

// boards that aren't laid in plain rows (Coverings.cs says which): how far along one and across it, which way it runs, which it is
void tgm_laid(float2 q, int lay, out float2 along, out float2 dir, out float2 id)
{
    along = q; dir = float2(1, 0); id = 0;
    if (lay == 1)            // herringbone: blocks of 8 by 32 cm
    {
        const float w = 0.08; const int n = 4; int2 c = (int2)floor(q / w); float2 f = q / w - c; int d = (c.x - c.y) - 8 * (int)floor((c.x - c.y) / 8.0);
        if (d < n) { along = float2((d + f.x) * w, f.y * w); id = float2(c.y, floor((c.x - c.y - d) / 8.0 + 0.5)); }
        else { along = float2((7 - d + f.y) * w, f.x * w); dir = float2(0, 1); id = float2(c.x + 0.37, floor((c.x - c.y - d) / 8.0 + 0.5)); }
    }
    else if (lay == 2)       // chevron: 25 cm legs, 10 cm up each
    {
        float u = q.x - 0.5 * round(q.x / 0.5), v = q.y + abs(u) * 0.8, row = floor(v / 0.1), s = u < 0 ? -1.0 : 1.0; dir = float2(0.7809, -0.6247 * s);
        along = float2(dot(q, dir), (v - row * 0.1) * 0.7809); id = float2(row, s + 2.0 * round(q.x / 0.5));
    }
    else if (lay == 3)       // basket: four planks one way, four the other
    {
        float2 c = floor(q / 0.32), f = q - c * 0.32; bool x = frac((c.x + c.y) * 0.5) < 0.25; float t = x ? f.y : f.x, plank = floor(t / 0.08);
        along = float2(x ? f.x : f.y, t - plank * 0.08); dir = x ? float2(1, 0) : float2(0, 1); id = float2(c.x * 4.0 + plank, c.y + 0.5 * x);
    }
    else if (lay == 4) { float b = floor(q.x / 0.14); along = float2(q.y, q.x - b * 0.14); dir = float2(0, 1); id = float2(b, 3); }      // upright boards
    else if (lay == 5) { float b = floor(q.y / 0.16); along = float2(q.x, q.y - b * 0.16); id = float2(b, 5); }                          // lying boards
}

// ------------------------------------------------------------------ a thing's color

half3 tg_albedo(float3 positionWS, float3 normalWS, float2 uv0)
{
    float3 at_ = positionWS;
    // a painted picture, if the thing has one; it can be recoloured (same light and dark, a new colour)
    half3 pic = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv0).rgb;
    half ratio = dot(pic, half3(0.2126, 0.7152, 0.0722)) / max(_TexLum, 0.02);
    half shade = ratio < 1.0 ? pow(max(ratio, 0.0001), 0.8) : 1.0 + (ratio - 1.0) * 0.3;
    half3 base = _BaseColor.rgb * lerp(pic, _RecolourTo.rgb * shade, _Recolour);

    // ---- which matter, and whether it is laid along the house (boards, tiles, papers, plaster) or along the thing itself
    int pattern = (int)(_Pattern + 0.5), matter = clamp((int)(_Matter + 0.5), 0, TGM_COUNT - 1);
    // (boards, tiles, papers and bricks say it themselves: a wall's paint made over into brick is brick)
    if (_Cover > 0.5) { if (matter == 0) matter = abs(normalWS.y) > 0.5 ? TGM_STONE : TGM_PAPER; }
    else if (pattern == 1) matter = TGM_WOOD;
    else if (pattern == 2) { if (matter != TGM_STONE) matter = TGM_GLAZE; }
    else if (pattern == 4) matter = TGM_PAPER;
    else if (pattern == 6 || pattern == 7) matter = TGM_STONE;
    else if (matter == 0) { if (pattern == 5) matter = TGM_WOOD; else if (pattern == 3) matter = 3; }
    bool rows = _Cover > 0.5 || pattern == 1 || pattern == 2 || pattern == 4 || pattern == 6 || pattern == 7, house = rows || matter == TGM_PLASTER || pattern == 3 && _PatternScale < 0.5;
    bool on = _TgMatterOn > 0.5 && matter > 0;

    // ---- the measure: a place p, the face's direction there, and which way its three axes lie in the world
    float3 p, ax = float3(1, 0, 0), ay = float3(0, 1, 0), az = float3(0, 0, 1); half3 np = normalWS; float seed = 0;
    if (house)
    {
        p = positionWS;
        // (a house at an angle to the map: its boards and papers are measured from the house, along its walls)
        if (_Turned > 0.5)
        {
            float2 t = normalize(float2(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m20)); p.xz = positionWS.xz - UNITY_MATRIX_M._m03_m23;
            ax = float3(t.x, 0, t.y); az = float3(-t.y, 0, t.x); p = float3(dot(p.xz, t), p.y, dot(p.xz, float2(-t.y, t.x)));
        }
    }
    else
    {
        float3 inside = tgm_told ? tgm_in : mul(UNITY_MATRIX_I_M, float4(positionWS, 1.0)).xyz * float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
        ax = normalize(UNITY_MATRIX_M._m00_m10_m20); ay = normalize(UNITY_MATRIX_M._m01_m11_m21); az = normalize(UNITY_MATRIX_M._m02_m12_m22); p = inside;
        // the piece's own measure, written on its points: how it lies on the thing is read off two neighboring pixels (a model without it: all alike, so nothing there)
        float3 q = tgm_piece.xyz, t1 = ddx(inside), t2 = ddy(inside), q1 = ddx(q), q2 = ddy(q), tn = cross(t1, t2), qn = cross(q1, q2);
        if (tgm_piece.w > 0.5 && dot(qn, qn) > 1e-34)
        {
            {
                float3 a = cross(q2, qn), b = cross(qn, q1);
                float3 ix = normalize(t1 * a.x + t2 * b.x + tn * qn.x), iy = normalize(t1 * a.y + t2 * b.y + tn * qn.y), iz = normalize(t1 * a.z + t2 * b.z + tn * qn.z);
                float3 wx = ax * ix.x + ay * ix.y + az * ix.z, wy = ax * iy.x + ay * iy.y + az * iy.z, wz = ax * iz.x + ay * iz.y + az * iz.z; ax = wx; ay = wy; az = wz;
            }
            p = q; seed = tgm_piece.w - 1.0;
        }
        else if (matter == TGM_WOOD || matter == TGM_PAINTEDWOOD)
        {
            // no pieces known: on upright faces the grain runs up, on level ones along
            if (abs(dot(normalWS, ay)) < 0.5) { p = p.yxz; float3 t = ax; ax = ay; ay = t; }
        }
    }
    np = half3(dot(normalWS, ax), dot(normalWS, ay), dot(normalWS, az));
    float3 px3 = ddx(p), py3 = ddy(p);

    // ---- hand-laid paint, in three soft steps of value
    float value = lerp(1.0 - _Paint * 1.2, 1.0 + _Paint, tg_brush(p));
    value = lerp(value, 1.0, _TgCel.w);      // (the anime look: flat colour fields)
    float2 uv = tg_planar(p, np), uvx = tg_planar(px3, np), uvy = tg_planar(py3, np);
    float2 px = max(abs(uvx) + abs(uvy), 1e-6);      // a pixel, in metres
    float s = _PatternStrength;

    half4 mA = TGM_A[matter]; half4 mB = TGM_B[matter], mC = TGM_C[matter];
    half2 size = mA.yz * max(_MatterSize, 0.05); half t = 0, dark = 0, much = _MatterDepth * (on ? 1.0 : 0.0), joint = 1.0; half3 rise = 0;
    float4 grad = float4(uvx / size, uvy / size); bool sampled = false;

    if (_Cover > 0.5)      // a wallpaper, panelling or floor from the builder: a repeating tile of two inks and shading
    {
        float2 cuv = uv;
        if (abs(normalWS.y) < 0.5) cuv.y -= _CoverSize.z;      // up a wall is measured from its floor (rails and panels sit at their heights)
        float2 c = cuv / _CoverSize.xy; half4 m = SAMPLE_TEXTURE2D(_CoverMap, sampler_CoverMap, c);
        base = lerp(lerp(base, _Ink.rgb, m.r * _Ink.a), _Ink2.rgb, m.g * _Ink2.a);
        value *= m.b * 2.0;
        if (on)
        {
            // print stands up from its paper, joints lie below their tiles (_CoverSize.w: how far, in metres; below nought: sunk)
            if (abs(_CoverSize.w) > 1e-6)
            {
                float2 e = max(0.0011, px) / _CoverSize.xy; float4 dc = float4(uvx / _CoverSize.xy, uvy / _CoverSize.xy);
                half2 a = half2(SAMPLE_TEXTURE2D_GRAD(_CoverMap, sampler_CoverMap, c + float2(e.x, 0), dc.xy, dc.zw).r, SAMPLE_TEXTURE2D_GRAD(_CoverMap, sampler_CoverMap, c + float2(0, e.y), dc.xy, dc.zw).r);
                half2 b = half2(SAMPLE_TEXTURE2D_GRAD(_CoverMap, sampler_CoverMap, c - float2(e.x, 0), dc.xy, dc.zw).r, SAMPLE_TEXTURE2D_GRAD(_CoverMap, sampler_CoverMap, c - float2(0, e.y), dc.xy, dc.zw).r);
                rise += tgm_lift(np, clamp((a - b) * _CoverSize.w / (2.0 * e * _CoverSize.xy), -0.6, 0.6)); if (_CoverSize.w < 0) joint = 1.0 - m.r;
            }
            int lay = (int)(_CoverLay + 0.5);
            if (lay > 0)
            {
                float2 along, dir, id; tgm_laid(cuv, lay, along, dir, id); float2 side = float2(-dir.y, dir.x);
                float2 dx = float2(dot(uvx, dir), dot(uvx, side)), dy = float2(dot(uvy, dir), dot(uvy, side)); if (lay == 3 || lay == 4 || lay == 1) { if (dir.y > 0.5) { dx = uvx.yx; dy = uvy.yx; side = float2(1, 0); } }
                half4 r = tgm_read(along / size + float2(tg_hash2(id), tg_hash2(id + 7.7)), float4(dx / size, dy / size), mA.x);
                t += r.x; dark += r.y; rise += tgm_lift(np, dir * r.z + side * r.w) * mA.w; sampled = true;
            }
        }
    }

    if (pattern == 1)               // 1: floorboards
    {
        float2 q = float2(uv.x / 1.7, uv.y / _PatternScale), qs = float2(1.7, _PatternScale);
        float row = floor(q.y);
        q.x += tg_hash2(float2(row, 3.0)) * 7.0;                       // stagger the end joints
        float2 f = frac(q), id = float2(row, floor(q.x)); float board = tg_hash2(id), other = tg_hash2(id + 5.3);
        half3 e = tgm_edge(f, qs, 0.0022, 0.0035, px);
        if (on)
        {
            half4 r = tgm_read(float2(q.x * 1.7, f.y * _PatternScale) / size + float2(board, other), grad, mA.x);
            t += r.x + (board - 0.5) * 0.75; dark += r.y; rise += tgm_lift(np, r.zw * mA.w + e.xy * 0.6);
            base *= lerp(half3(1, 1, 1), half3(1.05, 0.98, 0.90), (other - 0.4) * 1.1 * s);                      // each board of a tree of its own
            // two pegs at each board's end, their own end grain up
            float2 at = float2(min(f.x, 1.0 - f.x) * 1.7 - 0.034, (abs(f.y - 0.5) - 0.27) * _PatternScale); float r2 = length(at), w = max(max(px.x, px.y), 0.0006);
            if (_PatternScale > 0.09) { half peg = saturate((0.0052 - r2) / w + 0.5), ring = saturate(1.0 - abs(r2 - 0.0056) / max(w, 0.0009)); half near = saturate(1.6 - w / 0.003); t -= (peg * 0.28 + ring * 0.45) * near; }
            sampled = true;
        }
        else { float grain = tg_noise(float3(uv.x * 2.2, uv.y * 46.0, row)) - 0.5; value *= 1.0 + (board - 0.5) * 0.16 * s + grain * 0.07 * s; }
        joint = e.z; value *= lerp(1.0 - 0.42 * s, 1.0, joint);
    }
    else if (pattern == 2)          // 2: tiles
    {
        float2 q = uv / _PatternScale, f = frac(q), id = floor(q); float tile = tg_hash2(id), other = tg_hash2(id + 3.1);
        half3 e = tgm_edge(f, _PatternScale.xx, min(0.004, _PatternScale * 0.04), min(0.006, _PatternScale * 0.08), px); joint = e.z;
        float checker = (fmod(abs(id.x + id.y), 2.0) - 0.5) * _Checker;
        if (on)
        {
            half4 r = tgm_read(uv / size + float2(tile, other), grad, mA.x); t += (r.x + (tile - 0.5) * 0.55 * s) * joint; dark += r.y * joint;
            half2 lean = half2(tile - 0.5, other - 0.5) * 0.022;                                                 // no two tiles lie quite level
            half2 bow = (half2)(f - 0.5) * -0.045;                                                               // and each bulges a little
            rise += tgm_lift(np, r.zw * mA.w * joint + e.xy + (lean + bow) * joint);
            half rim = smoothstep(0.16, 0.0, min(min(f.x, 1 - f.x), min(f.y, 1 - f.y))); t += (matter == TGM_GLAZE ? -0.16 : 0.05) * rim * joint * s;      // glaze gathers at the edge
            half3 mortar = lerp(dot(base, half3(0.33, 0.33, 0.34)).xxx, half3(0.62, 0.58, 0.53), 0.55); base = lerp(lerp(base * 0.72, mortar, 0.55), base, joint); value *= 1.0 + checker; sampled = true;
        }
        else value *= (1.0 + (tile - 0.5) * 0.10 * s + smoothstep(0.75, 0.2, f.y) * 0.05 * s + checker) * lerp(1.0 - 0.22 * s, 1.0, joint);
    }
    else if (pattern == 4)          // 4: striped wallpaper with a small dot motif
    {
        float q = uv.x / _PatternScale;
        float stripe = smoothstep(0.46, 0.5, abs(frac(q) - 0.5) * 2.0 * 0.5 + 0.25);
        float2 d = float2(frac(q + 0.5) - 0.5, frac(uv.y / _PatternScale * 0.5 + floor(q + 0.5) * 0.5) - 0.5);
        float dot_ = smoothstep(0.09, 0.07, length(d * float2(1.0, 2.0)));
        value *= 1.0 - stripe * 0.05 * s + dot_ * 0.07 * s;
    }
    else if (pattern == 6)          // 6: brickwork, stretcher bond: courses level and at one height on every wall
    {
        // (_PatternScale: one course, brick and joint; a brick is three courses long)
        float2 q = uv / float2(_PatternScale * 3.0, _PatternScale);
        float row = floor(q.y);
        q.x += 0.5 * fmod(abs(row), 2.0);
        float2 f = frac(q), id = float2(floor(q.x), row), pq = px / float2(_PatternScale * 3.0, _PatternScale);
        const float jx = 0.045, jy = 0.15;                             // the joint's share of a brick's length and of a course
        half4 r = 0; if (on) { r = tgm_read(uv / size + tg_hash2(id) * float2(3.7, 5.1), grad, mA.x); f = saturate(f + half2(r.x * 0.006, r.x * 0.02) * saturate(1.0 - pq.y * 12.0)); }      // (edges knocked about a little)
        float bx = saturate((min(f.x, 1.0 - f.x) - jx * 0.5) / max(pq.x, 1e-4) + 0.5);
        float by = saturate((min(f.y, 1.0 - f.y) - jy * 0.5) / max(pq.y, 1e-4) + 0.5);
        float brick = bx * by;                                         // 1 on a brick, 0 in the joint
        float fade = saturate(1.6 - max(pq.x * 0.5, pq.y) * 2.2);      // far off, where a course is less than a pixel, it melts into the wall's color
        float tone = tg_hash2(id);
        float vary = (tone - 0.5) * 0.15 - step(0.9, tone) * 0.09;     // every brick its own shade; one in ten fired darker
        // light from above catches each brick's top edge, and its bottom edge is in its own shade
        float lit = smoothstep(1.0 - jy * 0.5 - 0.16, 1.0 - jy * 0.5, f.y) * 0.05 - smoothstep(jy * 0.5 + 0.16, jy * 0.5, f.y) * 0.07;
        half lum = dot(base, half3(0.2126, 0.7152, 0.0722));
        // painted brick (a pale wall): the joint is the wall's own color in shade; bare brick: pale lime mortar
        half3 mortar = lerp(lerp(base, half3(0.80, 0.77, 0.70), 0.72), base * half3(0.72, 0.70, 0.71), smoothstep(0.42, 0.62, lum));
        half3 laid = lerp(mortar, base * (1.0 + (vary + lit) * s), brick);
        base = lerp(lerp(mortar, base, 0.84), laid, fade);
        if (on)
        {
            half3 e = tgm_edge(f, float2(_PatternScale * 3.0, _PatternScale), _PatternScale * jy, 0.007, px); rise += tgm_lift(np, (r.zw * mA.w + e.xy * 1.2) * fade);
            t += r.x * lerp(0.5, 1.0, brick) * fade; dark += r.y * brick * fade; joint = lerp(1.0, brick, fade); sampled = true;
        }
    }
    else if (pattern == 7)          // 7: roof tiles in courses, by the roof's own measure (uv0: x across in metres, y in courses)
    {
        if (abs(uv0.x) + abs(uv0.y) > 1e-5)        // (a flat slab has no courses: it stays plain)
        {
            float row = floor(uv0.y), fy = frac(uv0.y);
            float qx = uv0.x / _PatternScale + 0.5 * fmod(abs(row), 2.0);
            float fx = frac(qx);
            float2 pu = float2(fwidth(uv0.x / _PatternScale), fwidth(uv0.y));
            float gap = saturate((min(fx, 1.0 - fx) - 0.03) / max(pu.x, 1e-4) + 0.5);       // the gap between two tiles of a course
            float fade = saturate(1.6 - max(pu.x, min(pu.y, 1.0)) * 2.2);
            float tone = tg_hash2(float2(floor(qx), row));
            float vary = (tone - 0.5) * 0.17 + step(0.93, tone) * 0.09 - step(tone, 0.07) * 0.12;   // weathered, a new one, a mossy one
            // each tile's lower edge catches the light; its top lies in the shade of the course above; its lower corners are rounded off
            float shade_ = smoothstep(0.5, 1.0, fy) * -0.15 + smoothstep(0.14, 0.0, fy) * 0.06;
            float corner = smoothstep(0.10, 0.0, fy) * smoothstep(0.10, 0.03, min(fx, 1.0 - fx)) * 0.2;
            value *= lerp(1.0, (1.0 + (vary + shade_) * s) * lerp(0.62, 1.0, gap) * (1.0 - corner), fade);
            if (on) { half4 r = tgm_read(uv / size + tone * float2(3.7, 5.1), grad, mA.x); t += r.x * 0.8 * fade; dark += r.y * fade; rise += tgm_lift(np, r.zw * mA.w * fade); }
        }
        sampled = true;
    }

    // plaster was laid on by hand: broad soft clouds of tone, an arm's reach wide, and the trowel's long low waves for the light to lie along
    if (on && matter == TGM_PLASTER)
    {
        float2 q = uv * 0.55; half a = tg_noise(float3(q, 3.7)) - 0.5, b = tg_noise(float3(q * 2.7 + 5.1, 8.3)) - 0.5; t += a * 0.24 + b * 0.10;
        float2 w = float2(tg_noise(float3(uv.x * 1.6, uv.y * 3.1, 1.3)), tg_noise(float3(uv.y * 1.9 + 9.0, uv.x * 2.3, 6.1))) - 0.5; rise += tgm_lift(np, (half2)w * 0.08);
    }

    if (on && !sampled)      // laid over the thing from three sides, each where the thing looks that way
    {
        half3 w = abs(np); w = w * w; w = w * w * w; w /= max(w.x + w.y + w.z, 1e-4); bool wood = matter == TGM_WOOD; float2 off = seed > 0 ? float2(seed * 7.0, seed * 13.0) : 0;
        UNITY_BRANCH if (w.z > 0.02) { half4 r = tgm_read(p.xy / size + off, float4(px3.xy / size, py3.xy / size), mA.x); t += r.x * w.z; dark += r.y * w.z; rise += half3(r.z, r.w, 0) * w.z * mA.w; }
        UNITY_BRANCH if (w.y > 0.02) { half4 r = tgm_read(p.xz / size + off, float4(px3.xz / size, py3.xz / size), mA.x); t += r.x * w.y; dark += r.y * w.y; rise += half3(r.z, 0, r.w) * w.y * mA.w; }
        UNITY_BRANCH if (w.x > 0.02)
        {
            // (wood seen from its end: the rings; the rest as from the other sides, up staying up)
            half2 z = wood ? half2(0.40, 0.40) * max(_MatterSize, 0.05) : size; float2 q = wood ? p.yz : p.zy; float2 qx = wood ? px3.yz : px3.zy, qy = wood ? py3.yz : py3.zy;
            half4 r = tgm_read(q / z + (wood ? 0.5 + (off - floor(off) - 0.5) * 0.18 : off), float4(qx / z, qy / z), wood ? 15.0 : mA.x);
            t += (r.x - (wood ? 0.12 : 0)) * w.x; dark += r.y * w.x; rise += (wood ? half3(0, r.z, r.w) : half3(0, r.w, r.z)) * w.x * mA.w;
        }
        if (wood && seed > 0) { half own = tg_hash2(float2(seed * 91.7, 2.0)) - 0.5; t += own * 0.28; }                    // each board a little lighter or darker than the next
    }

    // ---- wear and gathering, by what is painted on its points: light on edges, dark down in creases
    half r0 = max(tgm_paint.r, 0.02), edge = 0, shut = 0; if (_VertexPaint < 0.5) { edge = saturate((r0 - tgm_paint.g) / r0); shut = 1.0 - saturate(tgm_paint.r); }
    half k = much * joint; half tone_ = t * mB.x * k - dark * mB.y * k * 0.8;
    if (on)
    {
        tone_ += (edge * mC.z - shut * mC.w * 0.6) * much;
        half3 toEye = normalize(_WorldSpaceCameraPos - at_); half slant = 1.0 - saturate(abs(dot(normalWS, toEye)));
        tone_ += mC.y * slant * slant * slant * much;                                                             // nap: paler where one looks along it
        base = tgm_tone(base, tone_);
        base *= lerp(half3(1, 1, 1), half3(0.95, 0.84, 0.78), saturate(dark * mB.y * mC.x * k * 1.3));
        if (matter == TGM_GLAZE) { half thin = smoothstep(0.30, 0.72, edge + t * 0.12) * 0.38 * much; base = lerp(base, base * half3(0.92, 0.72, 0.55) + half3(0.035, 0.018, 0.008), thin); }      // glaze runs thin on a rim: the clay shows
        else if (matter == TGM_PAINTEDWOOD || matter == TGM_ENAMEL)      // paint rubbed through on an edge, here and there
        {
            half through = smoothstep(0.52, 0.74, edge * 0.9 + t * 0.35) * much * (matter == TGM_ENAMEL ? 0.25 : 0.30); half lum = dot(base, half3(0.2126, 0.7152, 0.0722));
            base = lerp(base, lerp(half3(0.50, 0.36, 0.23), half3(0.80, 0.70, 0.56), saturate(lum * 1.4)), through);
        }
    }

    // ---- for the light: the slope in the world, how glossy (duller where its relief is finer than a pixel, so nothing sparkles), how much of a metal
    rise *= much; tgm_slope = (half3)(ax * rise.x + ay * rise.y + az * rise.z);
    half fine = saturate(log2(max(max(length(grad.xy), length(grad.zw)) * 1024.0, 1.0)) * 0.22);
    half gloss = mB.z * (1.0 - fine * 0.35 * mA.w) * lerp(0.35, 1.0, joint) * (1.0 - saturate(dark) * 0.35) * (1.0 + t * 0.12) * (1.0 - shut * 0.5);
    tgm_gloss = matter > 0 ? saturate(gloss * _MatterGloss) : 0.12; tgm_metal = mB.w;
    return base * value;
}

half3 tg_relief(half3 n)
{
    half3 g = tgm_slope - n * dot(tgm_slope, n); half l = dot(g, g);
    if (l > 0.81) g *= 0.9 * rsqrt(l);
    return normalize(n - g);
}
half2 tg_shine() { return half2(tgm_gloss, tgm_metal); }
#endif
