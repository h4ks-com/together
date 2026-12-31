// The look on this computer (World/Looks.cs, World/LookRig.cs) as the shaders see it. Every dial is nought in Painted,
// so Painted is drawn exactly as it always was.
#ifndef TG_LOOK_COMMON
#define TG_LOOK_COMMON
#include "Assets/Resources/Shaders/Safe.hlsl"
// _TgLook:  x more or less wrap of light round a shape, y more or less violet in the shade, z a higher ceiling on bright
//           light, w more or less of the far distance hidden by air
// _TgLook2: x the violet in creases and contact shadows turned grey, y glass and wet stone mirror the real sky, z the real
//           sky lies on the water
// _TgCel:   x light in hard steps (anime cel shading), y the shade turned blue-violet, z the fill light flattened (one
//           flat shade colour instead of a soft roll), w the brushwork in the paint flattened (flat colour fields)
half4 _TgLook, _TgLook2, _TgCel;
// _TgRoom:  x how far the eyes are indoors (eased as one steps in and out), y the light painted on edges, z the shade painted
//           low down and underneath (Editor/TogetherPaintedLight.cs puts both on a model's points)
half4 _TgRoom;
half4 _TgRoomFill;      // the fill light in a room (MoodLibrary: rosier at dusk, softer at night than out of doors)

// The richer light (World/Looks.cs, Share; all nought: the light as it was before 2026-12-31).
// _TgDaz:   x shade colored by where its light comes from (the sky above, the lit ground below), y a warm glow where light turns
//           to shade, z light along the edges of things, w rooms lit by their own windows and sunlit floors
half4 _TgDaz;
half4 _TgDazSky, _TgDazSide, _TgDazLow;      // the color of the fill from above, from the sides, from below (1: as it was); Sky.w: how much fill out of doors, Side.w: how much in this room
half4 _TgDazRim;                             // the light of the sky along edges

// how much a point belongs to the room one is in (what is seen out of the window keeps the light of outdoors)
// The rooms of the houses near by, each a box (World/RoomLight.cs): Mid.w how much it counts, Half.w 1 with a ceiling of its own, Turn which way its x and z lie
// in the world, Wall how much of a wall each side has (x low, x high, z low, z high). Whoever asks tgRoomAt about a point also learns which room it is in.
#define TG_ROOMS 12
float _TgRmN; float4 _TgRmMid[TG_ROOMS], _TgRmHalf[TG_ROOMS], _TgRmTurn[TG_ROOMS], _TgRmWall[TG_ROOMS], _TgRmMore[TG_ROOMS];      // (More.x: the flat fill, times: more in a room with few windows or none)
half4 _TgRmFill;        // x the flat fill left in such a room, y how much darker its ceiling, z the shade in its corners, w the dark under and behind furniture
half4 _TgRmSun;         // x the sun (or the moon) through a window, times, y how soft the edge of its pool, z the sheen on floors, w how gently a lamp's light is held near the lamp
half4 _TgRmShade;       // the color the shade in a room leans to
static int tgr_i = -1; static half tgr_in = 0; static float3 tgr_l = float3(0, 0, 0); static half tgr_more = 1;
half tgRoomAt(float3 ws)
{
    half near = 1.0 - smoothstep(9.0, 16.0, distance(_WorldSpaceCameraPos, ws)); tgr_i = -1; tgr_in = 0; tgr_more = 1; half2 more = half2(0, 1e-3);
    UNITY_BRANCH if (_TgRoom.x > 0.001)
        for (int i = 0; i < (int)_TgRmN; i++)
        {
            float3 d = ws - _TgRmMid[i].xyz; float4 t = _TgRmTurn[i]; float3 l = float3(dot(d.xz, t.xy), d.y, dot(d.xz, t.zw)), o = max(abs(l) - _TgRmHalf[i].xyz, 0);
            half in_ = saturate(1.0 - (max(o.x, max(o.y, o.z)) - 0.05) * 6.0) * _TgRmMid[i].w; if (in_ > tgr_in) { tgr_in = in_; tgr_i = i; tgr_l = l; }
            half by = saturate(1.0 - (max(o.x, o.z) + o.y * 6.0) * 1.2); by *= by * _TgRmMid[i].w; more += half2(_TgRmMore[i].x, 1.0) * by;      // (from one room to the next it goes over softly, through the doorway)
        }
    tgr_more = more.x / more.y;
    tgr_in *= _TgRoom.x; return max(_TgRoom.x * near, tgr_in);
}
half3 tgrTurned(half3 n) { float4 t = _TgRmTurn[tgr_i]; return half3(dot(n.xz, t.xy), n.y, dot(n.xz, t.zw)); }

// how open a point of a room is to the light in it: less where wall meets wall, floor or ceiling, a soft wide shade and a small deeper one in it
half tgrClose(float d) { d = max(d, 0); return 0.42 / (1.0 + d * d * 90.0) + 0.58 / (1.0 + d * d * 3.2); }
half tgRoomCorners(half3 n)
{
    float3 h = _TgRmHalf[tgr_i].xyz, a = h + tgr_l, b = h - tgr_l; half4 w = _TgRmWall[tgr_i]; half3 m = tgrTurned(n), across = 1.0 - abs(m); half k = _TgRmFill.z;
    half x = max(tgrClose(a.x) * w.x, tgrClose(b.x) * w.y) * across.x, z = max(tgrClose(a.z) * w.z, tgrClose(b.z) * w.w) * across.z, y = max(tgrClose(a.y), tgrClose(b.y) * 1.15 * _TgRmHalf[tgr_i].w) * across.y;
    return (1.0 - k * x) * (1.0 - k * z) * (1.0 - k * y);
}

// the soft dark a piece of furniture throws on the floor it stands on and the wall it stands at: each is a box, At.w how much, Half.w how it is turned
#define TG_THINGS 40
float _TgOcN; float4 _TgOcAt[TG_THINGS], _TgOcHalf[TG_THINGS];
half tgrUnder(float2 off, float2 h, float gap, float reach)
{
    float2 q = abs(off) - h; float s = length(max(q, 0)) + min(max(q.x, q.y), 0); half k = 0.5 + 0.5 * s / sqrt(s * s + reach * reach); return (1.0 - k * sqrt(k)) * reach / (reach + 1.4 * max(gap, 0));
}
half tgRoomThings(float3 ws, half3 n)
{
    float3 h = _TgRmHalf[tgr_i].xyz; half3 m = tgrTurned(n); bool floor_ = m.y > 0.7 && tgr_l.y + h.y < 0.07;
    // (on a wall: close to the side it looks away from)
    float3 side = m * tgr_l + h; bool wall_ = abs(m.y) < 0.2 && (abs(m.x) > 0.9 && side.x < 0.06 || abs(m.z) > 0.9 && side.z < 0.06);
    half open = 1; UNITY_BRANCH if (!floor_ && !wall_) return 1;
    for (int i = 0; i < (int)_TgOcN; i++)
    {
        float3 d = _TgOcAt[i].xyz - ws, e = _TgOcHalf[i].xyz; if (dot(d.xz, d.xz) > 16.0) continue; float si, co; sincos(_TgOcHalf[i].w, si, co); half k = 0;      // (its right: co, 0, -si)
        if (floor_) { float gap = d.y - e.y; if (gap < -0.25 || gap > 1.1) continue; k = tgrUnder(float2(d.x * co - d.z * si, d.x * si + d.z * co), e.xz, gap, clamp(e.y, 0.08, 0.42)); }
        else
        {
            half2 t = half2(-n.z, n.x); half r = abs(t.x * co - t.y * si), f = abs(t.x * si + t.y * co); float deep = f * e.x + r * e.z, gap = dot(d.xz, n.xz) - deep; if (gap < -0.3 || gap > 0.7) continue;
            k = tgrUnder(float2(dot(d.xz, t), d.y), float2(r * e.x + f * e.z, e.y), gap, clamp(deep * 1.2, 0.05, 0.26));
        }
        open *= 1.0 - k * _TgOcAt[i].w * _TgRmFill.w;
    }
    return open;
}
// Asked once for a point, after tgRoomAt and before its light is added up: how open it is to the light in its room
static half tgr_open = 1;
void tgRoomOpen(float3 ws, half3 n) { tgr_open = 1; UNITY_BRANCH if (tgr_i >= 0) tgr_open = tgRoomCorners(n) * tgRoomThings(ws, n); }
half3 tgrDeep(half open) { return open * lerp(_TgRmShade.rgb, half3(1, 1, 1), open); }      // (never a gray shade: it goes toward plum)

// light in hard steps: none, half, full (a sliver of softness, so the steps do not shimmer)
half tgCelSteps(half a) { return smoothstep(0.14, 0.2, a) * 0.5 + smoothstep(0.52, 0.58, a) * 0.5; }

// how much of a light reaches a point: its facing times its shadow, in hard steps and with sharp shadow edges as far as
// the look asks (Painted: facing times shadow, as always)
// (in a room we know light rolls softly, or a lamp would draw a ring on the ceiling)
half tgCelReach(half facing, half shadow)
{
    half s = lerp(shadow, smoothstep(0.3, 0.7, shadow), _TgCel.x);
    return lerp(facing * s, tgCelSteps(facing * s), _TgCel.x * (1.0 - tgr_in * _TgDaz.w));
}

// the fill light's colour: in the anime look the shade is painted blue-violet
half3 tgCelShade() { return lerp(half3(1, 1, 1), half3(0.72, 0.77, 1.1), _TgCel.y); }
// in a room the shade is warm: the light that fills it has come off its walls and floor
half3 tgCelShade(half room) { return lerp(tgCelShade(), half3(1.07, 0.99, 0.92), room * _TgCel.y * 1.6); }

// the fill light's color by the way a face looks: blue from the sky above, warm off the sunlit ground below, the far air from the sides
half3 tgFillFrom(half3 n, half room)
{
    half3 c = n.y > 0 ? lerp(_TgDazSide.rgb, _TgDazSky.rgb, n.y) : lerp(_TgDazSide.rgb, _TgDazLow.rgb, -n.y);
    c = lerp(half3(1, 1, 1), c * _TgDazSky.w, _TgDaz.x * (1.0 - room)); UNITY_BRANCH if (tgr_i < 0) return c * lerp(1.0, _TgDazSide.w, room * _TgDaz.w);
    // in a room we know: little of it, less toward the ceiling and least on it, and less in corners
    half up = saturate(tgr_l.y / _TgRmHalf[tgr_i].y * 0.5 + 0.5);
    half shape = (1.0 - _TgRmFill.y * saturate(-n.y)) * lerp(1.0, lerp(1.10, 1.0 - _TgRmFill.y * 0.55, up), 1.0 - abs(n.y));
    // (what fills a room has come off its floor: honey low down and on the ceiling over it, a little paler halfway up)
    half off = saturate(1.0 - up * 1.5) * (1.0 - saturate(n.y)) + 0.8 * saturate(-n.y); half3 floor_ = lerp(half3(1, 1, 1), half3(1.08, 0.99, 0.88), off);
    return lerp(c, tgrDeep(tgr_open) * _TgRmShade.rgb * floor_ * (_TgRmFill.x * tgr_more * shape), tgr_in * _TgDaz.w);
}

// the color light takes where it turns to shade, as at the edge of a shadow in a painting: a clear warm line, and a little warmth in
// all that the light only grazes. (facing and shadow as for tgCelReach.) Far off the line is finer than a pixel and fades
half3 tgTurn(half facing, half shadow)
{
    half a = facing * lerp(shadow, smoothstep(0.3, 0.7, shadow), _TgCel.x);
    half line_ = smoothstep(0.10, 0.17, a) * (1.0 - smoothstep(0.19, 0.36, a)), graze = 1.0 - smoothstep(0.46, 0.62, a);
    return lerp(half3(1, 1, 1), half3(1.10, 0.99, 0.88), graze * _TgDaz.y) * lerp(half3(1, 1, 1), half3(1.55, 0.92, 0.58), line_ * _TgDaz.y);
}

// light along the edges of things: the sun's when it stands behind them, the sky's all round. n and v (toward the eyes) unit; sun: its color times
// its shadow there; away: how far off it is. Not on level ground, which is all edge from far off
half3 tgEdge(half3 n, half3 v, half3 toSun, half3 sun, float away)
{
    UNITY_BRANCH if (_TgDaz.z <= 0) return 0;
    half e = 1.0 - saturate(dot(n, v)), r = smoothstep(0.55, 0.92, e) * (1.0 - smoothstep(0.6, 0.92, abs(n.y))) * (1.0 - smoothstep(35.0, 110.0, (half)min(away, 200.0)));
    half behind = saturate(0.4 - 0.6 * dot(v, toSun)), turned = saturate(dot(n, toSun) * 0.7 + 0.55);
    return (min(sun, 2.0) * (behind * behind * turned * 1.1) + _TgDazRim.rgb * saturate(n.y * 0.5 + 0.6)) * (r * _TgDaz.z);
}

// The rooms lit by their own windows (World/RoomLight.cs): each window is a wide soft lamp of the sky's color, and where the sun falls
// on a floor or a wall that patch throws warm light back into the room. Kept to the window's own room, with a soft end in its doorways.
#define TG_WINDOWS 16
float _TgWinN; float4 _TgWinAt[TG_WINDOWS], _TgWinIn[TG_WINDOWS], _TgWinColor[TG_WINDOWS], _TgSunAt[TG_WINDOWS], _TgSunColor[TG_WINDOWS]; float _TgWinRoom[TG_WINDOWS];
// how much of window i's light there is at a place, by how far outside its room that is
float tgrOf(int i, float3 ws)
{
    int r = (int)(_TgWinRoom[i] + 0.5); if (r == tgr_i) return 1; float3 d = ws - _TgRmMid[r].xyz; float4 t = _TgRmTurn[r]; float3 o = max(abs(float3(dot(d.xz, t.xy), d.y, dot(d.xz, t.zw))) - _TgRmHalf[r].xyz, 0); float k = saturate(1 - length(o) * 1.25); return k * k;
}
half3 tgRoomLight(float3 ws, half3 n, half room)
{
    UNITY_BRANCH if (_TgWinN < 0.5 || _TgDaz.w * room <= 0.001) return 0;
    float3 sum = 0;
    for (int i = 0; i < (int)_TgWinN; i++)
    {
        float in_ = tgrOf(i, ws); if (in_ <= 0) continue;
        // the window: At.w its area; In: the way into the room
        float3 d = _TgWinAt[i].xyz - ws; float q = dot(d, d) + 0.05; float3 l = d * rsqrt(q);
        float sees = saturate(-dot(l, _TgWinIn[i].xyz) * 0.88 + 0.12), faces = saturate(dot(n, l) * 0.78 + 0.22), area = _TgWinAt[i].w;
        sum += _TgWinColor[i].rgb * (in_ * sees * faces * area / (q * 1.6 + area));
        // the patch of sun it lets in: At.w its area
        float3 e = _TgSunAt[i].xyz - ws; float k = dot(e, e) + 0.12; float up = saturate(dot(n, e * rsqrt(k)) * 0.74 + 0.26);
        sum += _TgSunColor[i].rgb * (in_ * up * _TgSunAt[i].w / (k * 1.8 + _TgSunAt[i].w));
    }
    // (a corner shuts out some of it too; what comes straight from a window reaches further in than the rest)
    half3 deep = tgr_i < 0 ? half3(1, 1, 1) : lerp(half3(1, 1, 1), tgrDeep(lerp(tgr_open, 1.0, 0.1)), tgr_in);
    return sum * deep * (_TgDaz.w * room);
}
// The windows on a polished floor: each a soft field of light under it, drawn out toward the eyes, wider the further it lies. v toward the eyes
half3 tgRoomSheen(float3 ws, half3 n, half3 v, half shine)
{
    // (and on what stands upright and is polished: a dark screen, a glazed door, tiles: see shine)
    bool up_ = abs(n.y) < 0.2; half much = tgr_in * (up_ ? smoothstep(0.62, 0.86, shine) * 1.4 : smoothstep(0.92, 0.98, n.y)) * _TgRmSun.z; UNITY_BRANCH if (tgr_i < 0 || much <= 0.001) return 0;
    float3 m = up_ ? normalize(float3(n.x, 0, n.z)) : float3(0, 1, 0), r = reflect(-v, m), sum = 0; half away = 1.0 - saturate(dot(v, m)); half fr = (up_ ? 0.07 : 0.05) + 0.95 * away * away * away * away;
    for (int i = 0; i < (int)_TgWinN; i++)
    {
        float3 in_ = _TgWinIn[i].xyz, d = _TgWinAt[i].xyz - ws; float to = dot(r, in_); if (to > -0.02) continue; float t = dot(d, in_) / to; if (t <= 0 || t > 16.0) continue;
        float3 o = r * t - d; float2 q = float2(abs(dot(o, float3(in_.z, 0, -in_.x))), abs(o.y)) - float2(_TgWinIn[i].w, _TgWinColor[i].w), w = float2(0.22 + 0.13 * t, 0.40 + 0.26 * t);
        float2 k = saturate(0.5 - q / (2.0 * w)); k = k * k * (3.0 - 2.0 * k); sum += _TgWinColor[i].rgb * (k.x * k.y * tgrOf(i, ws) * saturate(-to * 6.0));
    }
    return sum * (much * fr * tgr_open * tgr_open);
}
// A lamp in a room: held near by, so that what stands under it keeps its color, and going to amber as it falls off
half3 tgRoomLamps(half3 c)
{
    half k = tgr_in * _TgDaz.w; UNITY_BRANCH if (k <= 0.001) return c; half m = max(c.r, max(c.g, c.b)); half3 held = c / (1.0 + m * _TgRmSun.w) * lerp(half3(1.14, 0.92, 0.76), half3(1, 1, 1), saturate(m * 1.4));
    return lerp(c, held * lerp(tgr_open, 1.0, 0.35), k);
}
// The sun (or the moon) in a room: one clear field of light, soft at its edge, with a warm line where it ends. facing and shadow 0 to 1
half3 tgRoomSun(half facing, half shadow)
{
    half s = shadow * smoothstep(0.02, 0.55, facing), rim = s * (1.0 - s) * 4.0, moon = saturate((_MainLightColor.b - _MainLightColor.r) * 6.0);
    return lerp(half3(1, 1, 1), lerp(half3(1.12, 0.90, 0.70), half3(0.72, 1.0, 1.5), moon), max(rim * 0.8 * _TgDaz.y, moon)) * (s * _TgRmSun.x);
}

// what the painted look tints contact shadow and creases, and the same turned a neutral grey as the look asks
half3 lookShadeTint(half3 painted) { return lerp(painted, dot(painted, half3(0.3333, 0.3333, 0.3333)).xxx, _TgLook2.x); }

// The light and shade painted on a thing: its points carry red (how open), and in green and blue how much less than red.
// Shade is not a greyer copy of a color but a deeper one, and light a paler one: a color raised to a power does both by
// itself (wood goes redder and richer in its shade, and white hardly changes at all).
half3 tgPaintedOn(half3 c, half3 base, half room)
{
    half r = max(c.r, 0.02), edge = saturate((r - c.g) / r), low = saturate((r - c.b) / r), shut = 1.0 - saturate(c.r);
    half3 crease = lerp(half3(1, 1, 1), lerp(lookShadeTint(half3(0.60, 0.50, 0.72)), half3(0.82, 0.69, 0.68), room), shut);      // (out of doors tinted violet, as ever)
    return crease * pow(clamp(base, 0.16, 1.0), low * _TgRoom.z + shut * room * 0.5 - edge * _TgRoom.y);
}

#endif
