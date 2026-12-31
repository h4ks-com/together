// Together: the island's ground. One picture says how far inside the paving, the cobbles, the sand and the grass strips
// each spot is (so their edges stay crisp however near you stand); each has its own stones or grain. And the big land
// round it: twelve kinds of country run into each other (their shares every 16 m), with the snow, sand and bare rock on
// them (every 8 m), the roads and the river banks (how far from each, every 2.5 m). One ground, one shader: how much of a
// spot is the island's own is a number between nought and one, and everything is worked out for both and run together.
Shader "Together/TownGround"
{
    Properties { _Ctl ("Where", 2D) = "black" {} _Flag ("Flagstones", 2D) = "grey" {} _Cob ("Cobbles", 2D) = "grey" {} _Area ("Area", Vector) = (0, 0, 1, 1) _Wall ("1 a quay wall, 2 to 5 a street's paving", Float) = 0 _OffsetF ("Drawn over the ground it lies on", Float) = 0 _OffsetU ("(units)", Float) = 0
        _KindA ("City, farm, moor, frost", 2D) = "black" {} _KindB ("Canyon, dunes, savanna, jungle", 2D) = "black" {} _KindC ("Wood, marsh, fire, isle", 2D) = "black" {} _Cover ("Snow, trees, sand, rock", 2D) = "black" {} _Lines ("Roads, rivers", 2D) = "black" {} _Own ("The island's own", 2D) = "white" {} _Big ("The big land: x, z, size, there", Vector) = (0, 0, 1, 0) }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Offset [_OffsetF], [_OffsetU]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "TownLight.hlsl"
            TEXTURE2D(_Ctl); SAMPLER(sampler_Ctl); TEXTURE2D(_Flag); SAMPLER(sampler_Flag); TEXTURE2D(_Cob); SAMPLER(sampler_Cob);
            float4 _Area, _TgHomeLand, _Big; float _Wall;
            #include "WildLand.hlsl"
            #include "Wind.hlsl"
            #include "TownFloor.hlsl"
            #include "LandMatter.hlsl"
            #include "WonderGlow.hlsl"
            #include "GrassFar.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; centroid half3 n : TEXCOORD1; half3 c : TEXCOORD2; };
            V vert(A i) { V o; o.c = i.c.rgb; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half3 stones(half4 m, half3 base, half3 joint, half ja, half3 other, half oa) { return lerp(lerp(base, joint, m.r * ja), other, m.g * oa) * m.b * 2.0; }
            // the lakes (water.json): middle x and z, half as wide as they are and a little, the height of the water
            static const float4 Lakes[11] = { float4(3360, -1084, 104, 163.985), float4(3500, -1480, 116, 160.843), float4(4536, -1876, 60, 359.089), float4(2744, -2956, 464, 57), float4(2304, -4072, 164, 96.921), float4(4056, -4260, 128, 106.169), float4(3796, -4248, 84, 100.871), float4(2304, -4280, 68, 101.476), float4(1720, -4616, 140, 94.584), float4(2100, -4732, 64, 93.88), float4(3584, -3888, 36, 114.18) };
            // the home street's own land, well away from the shore (TownPlan.Inland): its lawns roll, and their hollows lie lower than the sea and are dry
            half tgInland(float2 p) { if (p.x < -150 || p.x > 200 || p.y < -180 || p.y > 140) return 0; float2 d = abs(p - float2(-600, 1050)) / float2(1050, 1500); return step(dot(d * d, d), 0.80); }
            half3 asSeen(half3 c) { return 1.055 * pow(max(c, 1e-5), 0.4166667) - 0.055; }      // (srgb, the other way)
            half4 frag(V i) : SV_Target
            {
                half3 n = normalize(i.n), nd = n, nb = n, col, flat_; half LAID = 0, open = 1, wet = 0, rocky = 0, open_ = 0, big_ = 0; float2 p = -i.ws.xz; float3 toEyes = _WorldSpaceCameraPos - i.ws; float away = max(length(toEyes), 0.01); toEyes /= away;      // (nd: how the matter itself faces; nb: how the big shape of it does; flat_: its color as from far off)
                if (_Wall > 1.5 || _Wall > 0.5 && n.y < 0.5)
                {
                    // a quay's wall; or a street's paving (StreetBuilder.cs): 2 asphalt, 3 cobbles, 4 a curb's long stones, 5 flagstones. What the paving's corners carry: r a little shadow by the curb, g and b which way lies away from the road
                    bool wall = _Wall < 1.5, curb = _Wall > 3.5 && _Wall < 4.5; int k = wall ? 15 : _Wall < 2.5 || curb ? 16 : _Wall < 3.5 ? 12 : 13; float2 q = wall ? float2(dot(i.ws.xz, float2(-n.z, n.x)), i.ws.y) : p; float slow = tn2(q * (wall ? 0.35 : 0.17)), wide = wall ? slow : tn2(q * 0.045 + 3.3);
                    half3 tone = wall ? half3(0.70, 0.66, 0.61) : k == 12 ? half3(0.590, 0.565, 0.545) : k == 13 ? half3(0.735, 0.685, 0.610) : curb ? half3(0.735, 0.715, 0.690) : half3(0.420, 0.412, 0.440); half there = 1 - smoothstep(LandWide[k] * 9, LandWide[k] * 60, away), grain = curb ? 0.35 * there : there; col = srgb(tone) * lerp(half3(0.86, 0.86, 0.90), half3(1.12, 1.09, 1.04), slow * 0.6 + wide * 0.4);
                    Matter m = landTake(k, q, ddx(q), ddy(q)); col *= lerp(1, m.tint, grain); open = lerp(1, m.open, there); m.lean *= grain; nd = normalize(n + (wall ? half3(-n.z, 0, n.x) * m.lean.x + half3(0, m.lean.y, 0) : half3(-m.lean.x, 0, -m.lean.y)));
                    UNITY_BRANCH if (curb)
                    {
                        // (stones a good step long, each its own shade, a dark joint between them)
                        float2 off = i.c.gb * 2 - 1; if (dot(off, off) < 1.5 && dot(off, off) > 0.5) { float u = dot(i.ws.xz, normalize(float2(-off.y, off.x))) / 0.94, w = max(fwidth(u), 1e-4), f = frac(u), d = min(f, 1 - f); col *= lerp(1, 0.86 + 0.26 * th2(float2(floor(u), 7)), saturate(0.4 / w)) * lerp(1, 0.42, (1 - smoothstep(0.006, 0.012 + w, d)) * saturate(0.03 / w)); }
                    }
                    if (wall) { half weed = smoothstep(-0.55, -1.15, i.ws.y + 0.35 * (tn2(q * 1.7) - 0.5)); col = lerp(col, col * half3(0.46, 0.60, 0.40), weed); wet = weed * 0.7; }      // green where the water wets it
                    else { col *= i.c.r; LAID = 1; }
                    flat_ = col;
                }
                else
                {
                    // ---- what lies there: the island's own, from its picture; the big land's; the towns' floors; the roads and the rivers' edges over them
                    float2 fold = landFold(i.ws); LandMix x = landNone(); LandHere here = (LandHere)0; half4 cover = 0; half mine = 1, edge_ = 1; float2 l = 0; half road = 0; half3 bed = 0;      // (bed: a field's rows, which way across them and how plain to see)
                    float big = tn2(p * 0.021), mid = tn2(p * 0.19), fine = tn2(p * 2.3), e = max(length(fwidth(p)) * 0.6, 0.03);
                    UNITY_BRANCH if (_Big.w > 0.5)
                    {
                        float2 at = ((i.ws.xz - _Big.xy) / 8.0 + 0.5) / 2049.0; cover = SAMPLE_TEXTURE2D(_Cover, sampler_Cover, at); half own = SAMPLE_TEXTURE2D(_Own, sampler_Cover, at).r; mine = own < 0.999 ? smoothstep(0.35, 0.65, own + (mid - 0.5) * 0.3) : 1;
                        UNITY_BRANCH if (mine < 0.999) { x = wildMix(i.ws, n, cover, big, mid, fine, here); landTimes(x, 1 - mine); here.snowy *= 1 - mine; here.mossy = lerp(here.mossy, 1, mine); }
                    }
                    UNITY_BRANCH if (mine > 0.001)
                    {
                        LandMix y = landNone(); float4 d = (SAMPLE_TEXTURE2D(_Ctl, sampler_Ctl, (p - _Area.xy) / (_Area.zw - _Area.xy)) - 0.5) * 16.0;
                        // the very lawn of the street at home (ground_lawn); further from home it drifts a little, greener here, drier there, and there, like the land outside, there are many greens
                        // (centered on her lawn: on average the drift is the lawn itself, so the island's grass as a whole is no darker or yellower than the street's)
                        float2 off = max(_TgHomeLand.xy - p, p - _TgHomeLand.zw); half wild = saturate(max(off.x, off.y) / 60.0);
                        half3 grass = half3(0.6235, 0.7569, 0.4863) * lerp(1, lerp(half3(0.931, 0.975, 0.958), half3(1.064, 1.025, 1.040), big) * (0.97 + 0.04 * mid + 0.02 * fine), wild) * tgGreens(i.ws.xz, wild * 0.75);
                        grass *= lerp(1, half3(0.70, 0.82, 0.62) * (0.92 + 0.16 * fine), tgInland(p) * smoothstep(-0.60, -0.92, i.ws.y + (mid - 0.5) * 0.18));      // (moss and dark grass where the wet gathers)
                        half turf = smoothstep(0.80, 0.90, n.y + (mid - 0.5) * 0.06), steep = 1 - smoothstep(0.56, 0.74, n.y); half3 rock = half3(0.655, 0.620, 0.580) * (0.90 + 0.18 * tn2(p * 0.12 + i.ws.y * 0.3)); LAND_ADD(y, turf, 0, grass); LAND_ADD(y, (1 - turf) * steep, 10, rock); LAND_ADD(y, (1 - turf) * (1 - steep), 9, rock);
                        float sd = d.b + (mid - 0.5) * 1.2 + (fine - 0.5) * 0.3; LAND_LAY(y, smoothstep(-0.45 - e, 0.45 + e, sd), 7, half3(0.930, 0.850, 0.680) * (0.95 + 0.07 * mid)); LAND_LAY(y, smoothstep(-2.6, -4.5, i.ws.y), 7, half3(0.52, 0.62, 0.50) * (0.8 + 0.3 * mid));      // (the bottom, deeper)
                        float c = smoothstep(-e, e, d.g), f = smoothstep(-e, e, d.r), g = smoothstep(-e, e, d.a); LAND_LAY(y, c, 12, half3(0.612, 0.580, 0.561) * (0.94 + 0.10 * mid));
                        half kerb = smoothstep(0.34 + e, 0.34 - e, d.r); LAND_LAY(y, f, 13, lerp(half3(0.840, 0.785, 0.700) * (0.95 + 0.08 * mid), half3(0.780, 0.745, 0.690), kerb * 0.9)); LAND_LAY(y, g, 0, grass);
                        half dc = lerp(lerp(0.88, 1, smoothstep(0, -0.5, d.g)), lerp(0.80, 1, smoothstep(0.0, 0.5, d.g)), c), df = lerp(lerp(0.88, 1, smoothstep(0, -0.4, d.r)), lerp(0.80, 1, smoothstep(0.30, 0.40 + e, abs(d.r - 0.34) + 0.3)), f); edge_ = lerp(dc, 1, f) * df * lerp(1, 0.85, saturate(1 - abs(d.a) / (0.12 + e)) * step(-7.5, d.a)); edge_ = lerp(1, edge_, mine);
                        LAID = max(max(c, f), g) * step(max(abs(p.x - (_Area.x + _Area.z) * 0.5) - (_Area.z - _Area.x) * 0.5, abs(p.y - (_Area.y + _Area.w) * 0.5) - (_Area.w - _Area.y) * 0.5), 0);
                        [unroll] for (int q = 0; q < 16; q++) x.m[q] += y.m[q] * mine;
                    }
                    UNITY_BRANCH if (_Big.w > 0.5)
                    {
                        TownSpot spot = townSpot(i.ws);
                        UNITY_BRANCH if (spot.k > 0)
                        {
                            half3 was = landColor(x), now = asSeen(townFloor(srgb(was), spot, i.ws, big, mid, fine)); int what = spot.use == 1 || spot.use == 8 || spot.use == 10 || spot.use == 4 || spot.use == 11 ? 5 : 0;      // (its beds and yards are earth, the rest of it grass)
                            if (spot.use == 0) landTint(x, clamp(now / max(was, 0.03), 0.4, 2.5)); else landLay(x, spot.k * smoothstep(0.1, 1.0, spot.edge + (fine - 0.5) * 0.5), what, now);
                        }
                        // roads: earth trodden hard, grass creeping in from the sides; and the rivers' stony edges
                        l = (tgLines(i.ws.xz) - 0.5) * 32.0; float el = max(length(fwidth(p)) * 0.6, 0.05); l.x = lerp(l.x, -spot.lane, spot.k);      // (in a town: its lanes, half a meter fine)
                        if (spot.use == 1 || spot.use == 8 || spot.use == 10) { landEarth = 17; bed = half3(cos(spot.turn), sin(spot.turn), spot.k); }
                        // (a lake's edge, by how high over its water one stands and how steep it is there)
                        { float over = 99; [unroll] for (int w = 0; w < 11; w++) { float2 q = abs(i.ws.xz - Lakes[w].xy); if (max(q.x, q.y) < Lakes[w].z) over = i.ws.y - Lakes[w].w; } l.y = max(l.y, clamp(-0.42 * over / max(sqrt(saturate(1 - n.y * n.y)) / max(n.y, 0.2), 0.09), -20, 3)); }
                        half3 under = srgb(landColor(x)), earth = lerp(half3(0.640, 0.565, 0.470), half3(0.740, 0.670, 0.565), mid); earth = lerp(earth, half3(0.800, 0.545, 0.390), saturate(under.r * 1.6 - under.g * 2.0)); earth = lerp(earth, half3(0.840, 0.860, 0.900), smoothstep(0.45, 0.65, cover.r) * 0.75);
                        half laid = smoothstep(0.35, 0.75, spot.k); road = lerp(smoothstep(-0.55 - el, 0.55 + el, l.x + (mid - 0.5) * 0.9 + (fine - 0.5) * 0.45), smoothstep(-0.14 - el, 0.14 + el, l.x + (fine - 0.5) * 0.24), laid) * (1 - LAID); LAND_LAY(x, road, 5, earth); edge_ *= lerp(1, lerp(0.90, 1, smoothstep(0.0, 0.7, l.x)), road);
                        // (a town's lanes are laid with cobbles, worn pale along the middle, a gutter down each side)
                        LAND_LAY(x, road * laid, 12, lerp(half3(0.535, 0.520, 0.505), half3(0.665, 0.635, 0.595), smoothstep(0.45, 1.9, l.x + (mid - 0.5) * 0.7)) * lerp(0.95, 1.05, mid)); edge_ *= lerp(1, 0.66, laid * road * smoothstep(0.14, 0.28, l.x) * (1 - smoothstep(0.42, 0.62, l.x)) * saturate(1.6 - el * 2)); if (landEarth == 17 && road > 0.5) landEarth = 5;
                        LAND_LAY(x, smoothstep(-3.8, -1.3, l.y + (mid - 0.5) * 2.2 + (fine - 0.5) * 0.8) * (1 - road) * 0.7, 5, half3(0.430, 0.390, 0.325)); half shore = smoothstep(-1.7, 0.5, l.y + (mid - 0.5) * 1.6 + (fine - 0.5) * 0.5); LAND_LAY(x, shore * (1 - road), 6, lerp(half3(0.640, 0.625, 0.590), half3(0.420, 0.450, 0.360), smoothstep(0.2, 2.5, l.y)));
                        wet = smoothstep(-0.7, 0.25, l.y + (mid - 0.5) * 0.4) * (1 - road);
                        // a square: stones of all sizes set by hand, worn paler where people walk, moss at the sides
                        UNITY_BRANCH if (spot.use == 13) LAND_LAY(x, smoothstep(0.05, 0.75, spot.edge + (fine - 0.5) * 0.5) * spot.k, 12, half3(0.655, 0.630, 0.600) * lerp(0.93, 1.05, mid) * lerp(1, half3(0.90, 0.96, 0.82), smoothstep(1.6, 0.2, spot.edge) * 0.55));
                    }
                    // ---- and how it looks
                    rocky = saturate(x.m[9].a + x.m[10].a + x.m[11].a); big_ = max(saturate(rocky + x.m[8].a), 0.9 * (1 - mine) * (1 - LAID) * smoothstep(0.985, 0.95, n.y)); LandSeen s = landSeen(x, i.ws, fold, n, away, toEyes); col = s.col; flat_ = s.flat_; nd = s.n; open = s.open; UNITY_BRANCH if (bed.z > 0.01) { float across = dot(i.ws.xz, bed.xy); half ph = across / 1.5 * 6.2831853, k = bed.z * x.m[5].a * saturate(1.6 - fwidth(across) / 1.5 * 2.2); nd = nd - half3(bed.x, 0, bed.y) * (cos(ph) * 0.45 * k); col *= lerp(1, 0.88 + 0.24 * sin(ph), k); } half snowed = x.m[8].a; open_ = saturate(1 - 1.4 * (rocky + snowed + x.m[5].a + x.m[6].a + x.m[12].a + x.m[13].a + x.m[14].a * 0.6 + x.m[7].a * (1 - here.dune)));
                    UNITY_BRANCH if (rocky + snowed * here.snowy * step(n.y, 0.9) > 0.02)
                    {
                        // the big shapes of the rock; and what lies on its ledges: snow, or moss and grass
                        LandBig g = landBig(i.ws, fold, n, away); LandPeak top = landPeak(i.ws, n, away); g.face = g.face * 0.8 + top.lean; g.tint *= top.tint; half rough = saturate(rocky + snowed * smoothstep(0.90, 0.70, n.y) * 0.6); nb = normalize(n + (g.face + g.lean * 0.35) * rough); nd = nd + (nb - n) + g.lean * (rough * 0.5); half3 t = lerp(1, g.tint, rocky); col *= t; flat_ *= t; open *= lerp(1, g.open, rough);
                        half ledge = g.lean.y * 0.6 + g.face.y * 0.8 + (s.n.y - n.y) * 0.6; half white = max(smoothstep(0.08, 0.30, ledge) * here.snowy, top.cap * smoothstep(0.40, 0.62, n.y + ledge * 0.5 + (mid - 0.5) * 0.10)) * rocky; half3 w = srgb(here.white); col = lerp(col, w, white); flat_ = lerp(flat_, w, white);
                        half blown = smoothstep(0.06, 0.26, -ledge) * snowed * smoothstep(0.86, 0.70, n.y); half3 r = srgb(here.rock) * g.tint; col = lerp(col, r, blown); flat_ = lerp(flat_, r, blown);
                        half moss = smoothstep(0.16, 0.42, ledge + (mid - 0.5) * 0.25) * here.mossy * rocky * 0.85; half3 m = srgb(half3(0.400, 0.535, 0.250) * tgGreens(i.ws.xz, 0.7)) * (0.75 + 0.5 * s.high); col = lerp(col, m, moss);
                    }
                    // wet: the sand the sea has just left, mud, stones by a river
                    wet = saturate(max(wet * x.m[6].a, max(x.m[7].a * smoothstep(-0.52, -0.98, i.ws.y + (mid - 0.5) * 0.22), x.m[14].a * smoothstep(0.42, 0.22, s.high)))) * (1 - snowed); half3 dark = lerp(half3(0.50, 0.47, 0.49), half3(0.72, 0.72, 0.74), saturate(x.m[14].a + x.m[6].a)); col *= lerp(1, dark, wet) * edge_; flat_ *= lerp(1, dark, wet) * edge_;
                    // (from so far that its water is less than a pixel deep, a river is the color of its water)
                    half stream = smoothstep(0.0, 1.2, l.y) * smoothstep(500, 1100, away); half3 water = srgb(lerp(half3(0.36, 0.58, 0.64), half3(0.84, 0.91, 0.93), smoothstep(0.90, 0.55, n.y))); col = lerp(col, water, stream); flat_ = lerp(flat_, water, stream);      // (and where it goes over a cliff it is white: in its own color a brook that falls into the sea stood before the pale rock as a black hook)
                }
                // where grass grows (World/Grass.cs): between the blades that stand the ground is deep and cool, and from where they can't be told apart any more it is painted as the meadow they make (GrassFar.hlsl)
                GrHere grows = grHere(i.ws.xz); half over = grOver(grows, open_ * smoothstep(0.75, 0.9, n.y)); col = grUnder(col, over, grows, away);
                // the anime look lights gently rolling ground as level (a slope of more than about 15 degrees keeps its own
                // light): its hard light steps turn a roll of a few degrees into darker blue patches, and her street's lawn
                // rolls while the island beside it is level, so the street showed as a mottled square. Nought in Painted.
                half level = smoothstep(0.966, 0.985, n.y) * _TgCel.x * (1 - rocky); half3 nl = normalize(lerp(nb, half3(0, 1, 0), level));
                half3 light = townLight(i.ws, nl, i.cs);
                // the small shapes in that light: soft, not in steps, so that nothing of them turns over all at once as the sun goes round; only as much as the sun reaches there
                half3 fill = townFill(nl, tgRoomAt(i.ws)), nr = normalize(nl + (nd - n));
                // (rock, snowfields and steep hillsides turn from light to shade in one broad sweep: a hard step on slopes that waver round it makes blotches)
                UNITY_BRANCH if (big_ > 0.02) { Light s = GetMainLight(TransformWorldToShadowCoord(i.ws), i.ws, half4(1, 1, 1, 1)); s.color *= townClouded; light = max(light + (townSun(s, s.direction) * smoothstep(-0.12, 0.78, dot(nl, s.direction)) - townSun(s, nl)) * big_, fill * 0.6); }
                half sunny = saturate((light.g - fill.g) / max(_MainLightColor.g * 0.6, 0.05)), r = clamp((dot(nr, _MainLightPosition.xyz) - dot(nl, _MainLightPosition.xyz)) * 1.15 * sunny + (nr.y - nl.y) * 0.45, -0.62, 0.5);
                light *= (r > 0 ? 1 + r * half3(1.05, 0.94, 0.72) : 1 + r * half3(1.00, 0.94, 0.72)) * lerp(half3(0.34, 0.31, 0.44), 1, open);
            #if defined(_SCREEN_SPACE_OCCLUSION)
                half ao = smoothstep(0.25, 0.8, SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs))); light *= lerp(half3(0.74, 0.66, 0.84), 1, ao);
            #endif
                half3 lit = col * light;
                lit += tgMossGlow(i.ws, n) * (1 - LAID);
                UNITY_BRANCH if (over > 0.004) { Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws), i.ws, half4(1, 1, 1, 1)); lit = grGround(lit, flat_, light, grows, over, i.ws, nl, sun.direction, sun.color * townClouded, sun.shadowAttenuation, away); }
                // what is wet has the sky lying on it, softly
                UNITY_BRANCH if (wet > 0.01) { half3 nw = normalize(n + (nd - n) * 0.22), m = reflect(-toEyes, nw); m.y = abs(m.y); half g = 1 - saturate(dot(nw, toEyes)); g *= g * g; TgSky k = tgSkyNow(); lit = lerp(lit, lerp(k.horizon, k.zenith, pow(saturate(m.y), 0.55)), wet * (0.05 + 0.75 * g) * open); }
                return half4(tgSafe(townAir(lit, i.ws)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            Offset [_OffsetF], [_OffsetU]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Offset [_OffsetF], [_OffsetU]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 cs : SV_POSITION; centroid half3 n : TEXCOORD0; float3 at : TEXCOORD1; };
            float _TgGloss;
            // the home street's own land, well away from the shore (TownPlan.Inland): its lawns roll, and their hollows lie lower than the sea and are dry
            half tgInland(float2 p) { if (p.x < -150 || p.x > 200 || p.y < -180 || p.y > 140) return 0; float2 d = abs(p - float2(-600, 1050)) / float2(1050, 1500); return step(dot(d * d, d), 0.80); }
            V vert(float4 p : POSITION, float3 n : NORMAL) { V o; float3 ws = TransformObjectToWorld(p.xyz); o.cs = TransformWorldToHClip(ws); o.n = TransformObjectToWorldNormal(n); o.at = ws; return o; }
            half4 frag(V i) : SV_Target
            {
                half3 n = normalize(i.n); half wet = 0;
                // the level ground the sea has just wetted (it lies at -1; the sand is painted dark up to -0.72) is smooth: less than
                // nought in the fourth number, for the soft reflections (Reflections.hlsl). Under the water, nothing
                UNITY_BRANCH if (_TgGloss > 0.001) wet = 0.45 * (1 - tgInland(-i.at.xz)) * smoothstep(-0.70, -0.92, i.at.y) * smoothstep(-1.10, -1.0, i.at.y) * smoothstep(0.93, 0.985, n.y);
                return half4(n, -wet);
            }
            ENDHLSL
        }
    }
}
