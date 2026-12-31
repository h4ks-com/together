// The town from far off. A kit building beyond Town.MidAt is its plain shape (TownKit.Body) and its dress (TownKit.Far.cs).
// On the shape's walls the windows, shutters, bands, doors and shop fronts of its style are drawn here, the same sizes as the
// far versions of its kit parts (Art/catalogue_gen/citykit.py), from its look (colour.a = 1 + style*48 + shutter*8 + accent)
// and its uv (x counts bays, y floors; x + 4096 along a ground floor of shops). Every rectangle is box-filtered over the
// pixel, and fades into its share of the bay once a bay is smaller than a pixel, so far walls neither shimmer nor go flat.
#ifndef TG_TOWN_FAR
#define TG_TOWN_FAR

float4 _TgTownEye; float _TgDressAt;      // the eye the town chose its walls by; how far the middle walls reach

// a far-off building's dress shows only where its own walls are not drawn: d = its middle (x, z), its reach, its top
bool tgDressHidden(float4 d)
{
    float flat = max(0, length(_TgTownEye.xz - d.xy) - d.z), up = max(0, _TgTownEye.y - d.w);
    return flat * flat + up * up < _TgDressAt * _TgDressAt;
}

#ifdef TG_TOWN_LIGHT
static const half3 tgShut[6] = { half3(0.490, 0.702, 0.604), half3(0.431, 0.573, 0.710), half3(0.710, 0.459, 0.361), half3(0.561, 0.651, 0.416), half3(0.373, 0.498, 0.549), half3(0.788, 0.639, 0.416) };
static const half3 tgAcc[8] = { half3(0.910, 0.537, 0.486), half3(0.310, 0.549, 0.576), half3(0.941, 0.725, 0.353), half3(0.431, 0.525, 0.722), half3(0.816, 0.416, 0.416), half3(0.498, 0.690, 0.541), half3(0.780, 0.498, 0.659), half3(0.949, 0.827, 0.478) };
static const half3 tgDoor[8] = { half3(0.310, 0.549, 0.576), half3(0.710, 0.282, 0.235), half3(0.247, 0.345, 0.471), half3(0.420, 0.557, 0.353), half3(0.541, 0.353, 0.557), half3(0.851, 0.643, 0.255), half3(0.353, 0.290, 0.259), half3(0.184, 0.435, 0.416) };

struct TgBay { float2 f, fp, s; float H; };
// how much of the pixel round x lies in [a, b] (fp: the pixel's width there); at s = 1 simply the share of the bay
float tgCov(float x, float a, float b, float fp, float s)
{
    float h = max(fp * 0.5, 1e-4);
    return lerp(saturate((min(x + h, b) - max(x - h, a)) / (2 * h)), b - a, s);
}
// a rectangle given in the kit's metres: x -1.5..1.5 across the bay, y up from the floor (H high)
half tgR(TgBay q, float x0, float x1, float y0, float y1)
{
    return tgCov(q.f.x, (x0 + 1.5) / 3.0, (x1 + 1.5) / 3.0, q.fp.x, q.s.x) * tgCov(q.f.y, y0 / q.H, y1 / q.H, q.fp.y, q.s.y);
}
#define TG_PAINT(k, col) c = lerp(c, col, k)
#define TG_GLASS(k) { half k_ = k; c = lerp(c, gl, k_); g = max(g, k_); }

// the wall at uv: its colour c, how much of it is glass (g), and how much of that glass is lit tonight (lit)
void farWall(float2 uvIn, float code, half3 wall, out half3 c, out half g, out half lit)
{
    int look = max(0, (int)(code + 0.5) - 1), style = look / 48, sh = (look / 8) % 6, ac = look % 8;
    bool shop = uvIn.x >= 4000.0; float2 uv = float2(uvIn.x - (shop ? 4096.0 : 0.0), uvIn.y);
    TgBay q; q.f = frac(uv); q.fp = max(fwidth(uv), 1e-4); q.s = saturate(q.fp * 1.6 - 0.6);
    float2 cell = floor(uv); bool ground = cell.y < 0.5; q.H = ground ? 4.0 : 3.2;
    half r = th2(cell + 0.5), rc = th2(float2(cell.x, 3.7) + 0.5); half far = max(q.s.x, q.s.y);
    // which part this bay is: ground 0 window, 1 door, 2 shop; upper 0 window, 1 the second kind (port: a column of loading doors)
    int kind = ground ? (shop ? 2 : (r < 0.18 ? 1 : 0)) : (style == 3 ? (rc < 0.2 ? 1 : 0) : (r < 0.25 ? 1 : 0));
    if (far > 0.5) kind = ground && shop ? 2 : 0;
    half3 trim = srgb(style == 3 ? half3(0.898, 0.855, 0.792) : half3(0.984, 0.973, 0.949));
    half3 gl = srgb(half3(0.40, 0.52, 0.61)), shut = srgb(tgShut[sh]), acc = srgb(tgAcc[ac]), door = srgb(tgDoor[(ac + sh) & 7]);
    half3 stone = srgb(half3(0.867, 0.824, 0.753)), metal = srgb(half3(0.271, 0.294, 0.341)), wood = srgb(half3(0.612, 0.431, 0.322));
    half3 leaf = srgb(half3(0.420, 0.659, 0.384)), bloom = srgb(half3(0.945, 0.576, 0.702));
    c = wall; g = 0;
    if (style == 0)            // the old town: shutters, flower boxes, stone plinths, arched doors
    {
        if (ground)
        {
            TG_PAINT(tgR(q, -1.5, 1.5, 3.8, 4.0), trim); TG_PAINT(tgR(q, -1.5, 1.5, 0, 0.45), stone);
            if (kind == 2) { TG_GLASS(tgR(q, -1.25, 1.25, 0, 2.85)); TG_PAINT(tgR(q, -1.25, 1.25, 0, 0.6), wood); TG_PAINT(tgR(q, -1.32, 1.32, 3.0, 3.55), acc); TG_PAINT(tgR(q, -1.3, 1.3, 2.25, 2.95), acc * 0.72); }
            else if (kind == 1) { TG_PAINT(tgR(q, -0.92, 0.92, 0, 3.2), stone); TG_PAINT(tgR(q, -0.68, 0.68, 0, 2.85), door); }
            else { TG_PAINT(tgR(q, -0.65, 0.65, 1.0, 2.95), trim); TG_GLASS(tgR(q, -0.55, 0.55, 1.05, 2.85)); TG_PAINT(tgR(q, -1.23, -0.71, 1.05, 2.85), shut); TG_PAINT(tgR(q, 0.71, 1.23, 1.05, 2.85), shut); TG_PAINT(tgR(q, -0.71, 0.71, 0.97, 1.05), trim); }
        }
        else
        {
            TG_PAINT(tgR(q, -1.5, 1.5, 3.0, 3.2), trim);
            if (kind == 1) { TG_PAINT(tgR(q, -1.22, -0.26, 0.85, 2.55), trim); TG_PAINT(tgR(q, -1.12, -0.36, 0.9, 2.45), shut); TG_PAINT(tgR(q, 0.26, 1.22, 0.85, 2.55), trim); TG_GLASS(tgR(q, 0.36, 1.12, 0.9, 2.45)); TG_PAINT(tgR(q, 0.36, 1.12, 0.85, 1.8), metal * 0.5 + gl * 0.5); }
            else { TG_PAINT(tgR(q, -0.58, 0.58, 0.85, 2.6), trim); TG_GLASS(tgR(q, -0.48, 0.48, 0.9, 2.5)); TG_PAINT(tgR(q, -1.12, -0.64, 0.9, 2.5), shut); TG_PAINT(tgR(q, 0.64, 1.12, 0.9, 2.5), shut); TG_PAINT(tgR(q, -0.53, 0.53, 0.6, 0.98), leaf); TG_PAINT(tgR(q, -0.5, 0.5, 0.9, 1.04), lerp(leaf, bloom, 0.6)); }
        }
    }
    else if (style == 1)       // the beach: bands of windows under eyebrow ledges, portholes, striped trim
    {
        if (ground)
        {
            TG_PAINT(tgR(q, -1.5, 1.5, 0, 0.5), trim); TG_PAINT(tgR(q, -1.5, 1.5, 3.4, 3.62), trim);
            if (kind == 2) { TG_GLASS(tgR(q, -1.3, 1.3, 0.45, 2.65)); TG_PAINT(tgR(q, -1.5, 1.5, 2.85, 3.45), acc); }
            else if (kind == 1) { TG_GLASS(tgR(q, -0.7, 0.7, 0, 2.6)); TG_PAINT(tgR(q, -0.95, 0.95, 2.6, 3.75), trim); TG_GLASS(tgR(q, -1.3, -1.0, 0.5, 2.3)); TG_GLASS(tgR(q, 1.0, 1.3, 0.5, 2.3)); }
            else { TG_GLASS(tgR(q, -1.0, 1.0, 0.9, 2.9)); TG_PAINT(tgR(q, -1.15, 1.15, 3.05, 3.13), trim); TG_PAINT(tgR(q, -1.42, -1.2, 0.5, 3.3), trim); TG_PAINT(tgR(q, 1.2, 1.42, 0.5, 3.3), trim); }
        }
        else
        {
            TG_PAINT(tgR(q, -1.5, 1.5, 0, 0.16), trim); TG_PAINT(tgR(q, -1.5, 1.5, 2.75, 2.98), trim);
            if (kind == 1) { TG_GLASS(tgR(q, -1.2, -0.8, 0.85, 2.45)); TG_GLASS(tgR(q, 0.8, 1.2, 0.85, 2.45)); TG_PAINT(tgR(q, -0.55, 0.55, 1.1, 2.2), trim); TG_GLASS(tgR(q, -0.24, 0.24, 1.4, 1.9)); }
            else { TG_GLASS(tgR(q, -0.8, 0.8, 0.9, 2.3)); c *= 1 - 0.22 * tgR(q, -0.95, 0.95, 2.3, 2.42); TG_PAINT(tgR(q, -0.95, 0.95, 2.42, 2.49), trim); }
        }
    }
    else if (style == 3)       // the harbour: brick piers, iron windows of many panes, loading doors, cart arches
    {
        TG_PAINT(tgR(q, -1.5, -1.3, 0, q.H), wall * 0.86); TG_PAINT(tgR(q, 1.3, 1.5, 0, q.H), wall * 0.86);
        if (ground)
        {
            TG_PAINT(tgR(q, -1.3, 1.3, 0, 0.5), stone);
            if (kind == 2) { TG_PAINT(tgR(q, -1.22, 1.22, 0, 3.45), trim); TG_GLASS(tgR(q, -1.1, 1.1, 0.6, 3.2)); TG_PAINT(tgR(q, -1.1, 1.1, 0, 0.6), wood); }
            else if (kind == 1) { TG_PAINT(tgR(q, -1.17, 1.17, 0, 3.5), trim); TG_PAINT(tgR(q, -1.05, 1.05, 0, 3.25), door); }
            else { TG_PAINT(tgR(q, -0.87, 0.87, 1.0, 3.4), trim); TG_GLASS(tgR(q, -0.75, 0.75, 1.0, 3.15)); }
        }
        else if (kind == 1) { TG_PAINT(tgR(q, -0.82, 0.82, 0.1, 2.7), trim); TG_PAINT(tgR(q, -0.7, 0.7, 0.1, 2.55), wood); }
        else
        {
            TG_PAINT(tgR(q, -0.87, 0.87, 0.8, 2.9), trim); TG_GLASS(tgR(q, -0.75, 0.75, 0.8, 2.65));
            // the panes: four across, five up, in dark iron (only while there is room to see them)
            float2 pn = float2((q.f.x * 3.0 - 0.75) / 1.5 * 4.0, (q.f.y * 3.2 - 0.8) / 1.85 * 5.0), pw = max(fwidth(pn), 1e-3);
            float2 ln = 1 - smoothstep(0.06, 0.06 + pw, abs(frac(pn + 0.5) - 0.5));
            TG_PAINT(saturate(max(ln.x, ln.y)) * tgR(q, -0.75, 0.75, 0.8, 2.65) * (1 - far) * 0.7, metal);
        }
    }
    else                       // the towers of the centre: fins the full height, tall windows, dark spandrels
    {
        TG_PAINT(tgR(q, -1.5, -1.38, 0, q.H), trim); TG_PAINT(tgR(q, 1.38, 1.5, 0, q.H), trim);
        if (ground)
        {
            if (kind == 2) { TG_PAINT(tgR(q, -1.28, 1.28, 0, 3.0), stone); TG_GLASS(tgR(q, -1.1, 1.1, 0, 2.9)); TG_PAINT(tgR(q, -1.3, 1.3, 3.0, 3.45), acc); }
            else if (kind == 1) { TG_GLASS(tgR(q, -0.8, 0.8, 0, 3.3)); TG_PAINT(tgR(q, -1.2, 1.2, 3.38, 3.55), acc); }
            else { TG_GLASS(tgR(q, -0.72, 0.72, 0.65, 3.25)); TG_PAINT(tgR(q, -1.5, 1.5, 3.55, 3.8), trim); }
        }
        else
        {
            c = lerp(c, c * 0.8, tgR(q, -1.38, 1.38, 0, 0.55));
            if (kind == 1) { TG_GLASS(tgR(q, -1.28, -0.58, 0.5, 2.95)); TG_GLASS(tgR(q, -0.35, 0.35, 0.5, 2.95)); TG_GLASS(tgR(q, 0.58, 1.28, 0.5, 2.95)); TG_PAINT(tgR(q, -0.585, -0.345, 0, 3.2), trim); TG_PAINT(tgR(q, 0.345, 0.585, 0, 3.2), trim); }
            else { TG_GLASS(tgR(q, -1.22, -0.26, 0.55, 2.95)); TG_GLASS(tgR(q, 0.26, 1.22, 0.55, 2.95)); TG_PAINT(tgR(q, -0.12, 0.12, 0, 3.2), trim); }
        }
    }
    // windows lit tonight: each its own when they can be told apart, their share when they cannot
    half most = min(0.82, _TgTownLit * 2.5); lit = lerp(smoothstep(0, 0.03, most * 1.03 - 1 + r) * (0.6 + 0.5 * frac(r * 37.0)), most * 0.8, far);      // (_TgTownLit is a third at the height of the evening: the houses' own numbers are dealt out for that)
}
#endif
#endif
