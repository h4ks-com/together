// The town's surfaces, painted by the computer's processor (no graphics card): brick, plaster, stone, tiles, slate, wood,
// copper and the rest. Every sheet joins up with itself on all four sides.
//   node Art/town/skins.js [name ...]        writes Art/town/skins/<n>_<name>_a.png and _b.png
// a: how much the wall's own paint is tinted (128 = not at all) and, in alpha: brick, field stones, flint: how much of it is mortar
//    (keeps its own color); every other sheet: in what order it wears away (255 = first): where paint flakes off, plaster falls,
//    moss takes hold. TownWalls.hlsl holds a level against it
// b: the lie of the surface (x, y), how deep in a crack it is (blue, 255 = not), how glossy (alpha)
const fs = require('fs'), path = require('path'), zlib = require('zlib');
const S = 2048, M = S - 1, OUT = process.env.SKINS_OUT || path.join(__dirname, 'skins');

// ------------------------------------------------------------------ numbers that join up
const clamp = (x, a = 0, b = 1) => x < a ? a : x > b ? b : x, lerp = (a, b, t) => a + (b - a) * t;
const smooth = (a, b, x) => { const t = clamp((x - a) / (b - a)); return t * t * (3 - 2 * t); };
const mod = (a, n) => ((a % n) + n) % n;
function hash(x, y, s) { let h = Math.imul(x | 0, 374761393) ^ Math.imul(y | 0, 668265263) ^ Math.imul(s | 0, 1274126177); h = Math.imul(h ^ (h >>> 13), 1103515245); h ^= h >>> 16; return (h >>> 0) / 4294967296; }
// soft noise with px by py cells across the sheet
function noise(u, v, px, py, s) {
  const x = u * px, y = v * py, i = Math.floor(x), j = Math.floor(y); let f = x - i, g = y - j; f = f * f * (3 - 2 * f); g = g * g * (3 - 2 * g);
  const a = mod(i, px), b = mod(i + 1, px), c = mod(j, py), d = mod(j + 1, py);
  return lerp(lerp(hash(a, c, s), hash(b, c, s), f), lerp(hash(a, d, s), hash(b, d, s), f), g);
}
function fbm(u, v, px, py, s, o = 4) { let a = 0, w = 0.5, t = 0; for (let k = 0; k < o; k++) { a += w * noise(u, v, px, py, s + k * 17); t += w; w *= 0.5; px *= 2; py *= 2; } return a / t; }
// nearest and second nearest of scattered points (stones, cracks)
function cells(u, v, px, py, s, jit = 0.8) {
  const x = u * px, y = v * py, i = Math.floor(x), j = Math.floor(y); let d1 = 9, d2 = 9, id = 0, cx = 0, cy = 0;
  for (let a = -1; a <= 1; a++) for (let b = -1; b <= 1; b++) {
    const gi = mod(i + a, px), gj = mod(j + b, py), qx = i + a + 0.5 + (hash(gi, gj, s) - 0.5) * jit, qy = j + b + 0.5 + (hash(gi, gj, s + 5) - 0.5) * jit, d = Math.hypot(x - qx, y - qy);
    if (d < d1) { d2 = d1; d1 = d; id = gi * 733 + gj * 31; cx = x - qx; cy = y - qy; } else if (d < d2) d2 = d;
  }
  return { d1, d2, id, cx, cy };
}

// noise that need not join up (for what lies within one stone)
function nz(x, y, s) { const i = Math.floor(x), j = Math.floor(y); let f = x - i, g = y - j; f = f * f * (3 - 2 * f); g = g * g * (3 - 2 * g); return lerp(lerp(hash(i, j, s), hash(i + 1, j, s), f), lerp(hash(i, j + 1, s), hash(i + 1, j + 1, s), f), g); }
const wide = x => clamp((x - 0.5) * 2.1 + 0.5);
// stones: px by py of them, their corners rounded by k (mm). e: how far in from the stone's edge (mm), x y: where on it (mm)
const Q = { e: 0, id: 0, x: 0, y: 0 };
function stones(u, v, px, py, s, jit, k) {
  const w = S1 / px, h = S1 / py, X = u * px, Y = v * py, i = Math.floor(X), j = Math.floor(Y); let best = 1e9, bi = 0, bj = 0, bx = 0, by = 0;
  for (let a = -1; a <= 1; a++) for (let b = -1; b <= 1; b++) { const gi = mod(i + a, px), gj = mod(j + b, py), x = (i + a + 0.5 + (hash(gi, gj, s) - 0.5) * jit - X) * w, y = (j + b + 0.5 + (hash(gi, gj, s + 5) - 0.5) * jit - Y) * h, d = x * x + y * y; if (d < best) { best = d; bi = a; bj = b; bx = x; by = y; Q.id = gi * 733 + gj * 31; } }
  let sum = 0; for (let a = bi - 2; a <= bi + 2; a++) for (let b = bj - 2; b <= bj + 2; b++) { if (a === bi && b === bj) continue; const gi = mod(i + a, px), gj = mod(j + b, py), x = (i + a + 0.5 + (hash(gi, gj, s) - 0.5) * jit - X) * w, y = (j + b + 0.5 + (hash(gi, gj, s + 5) - 0.5) * jit - Y) * h, dx = x - bx, dy = y - by, l = Math.hypot(dx, dy); const d = ((x + bx) * dx + (y + by) * dy) * 0.5 / l; if (d < k * 9) sum += Math.exp(-d / k); }
  Q.e = sum > 0 ? -k * Math.log(sum) : k * 9; Q.x = -bx; Q.y = -by; return Q;
}
// a broken face: the lowest of a few leaning planes (n of them), so that each lies to the light its own way. Gives mm
function broken(x, y, id, s, n, lean, reach) { let m = 1e9; for (let q = 0; q < n; q++) { const a = (q + hash(id, q, s) * 0.9) / n * 6.2832, l = lean * (0.35 + hash(id, q, s + 1)), o = reach * (0.2 + 0.8 * hash(id, q, s + 2)) * lean; const h = o - (x * Math.cos(a) + y * Math.sin(a)) * l; if (h < m) m = h; } return m; }
// the trowel's way over a coat: patches as wide as an arm moves, each swept in its own direction, with the ridge the blade leaves
const TR = { h: 0, t: 0 };
function trowel(u, v, px, py, s) {
  const wob = (fbm(u, v, px * 3, py * 3, s + 40, 2) - 0.5) * 30 / S1, q = stones(u + wob, v - wob, px, py, s, 0.95, 5), a = (hash(q.id, 1, s) - 0.5) * 2.4, c = Math.cos(a), n = Math.sin(a), bow = (q.x * c + q.y * n), across = -q.x * n + q.y * c + bow * bow * 0.0011 * (hash(q.id, 4, s) < 0.5 ? -1 : 1), e = q.e;
  TR.h = (nz(bow / 160 + q.id, across / 4.2, s + 2) - 0.5) * 0.34 + (nz(bow / 260 + q.id, across / 17, s + 3) - 0.5) * 0.9 + across * (hash(q.id, 2, s) - 0.5) * 0.020 + Math.exp(-Math.max(0, e) / 2.4) * 0.5 * (hash(q.id, 3, s) > 0.45 ? 1 : 0); TR.t = hash(q.id, 5, s) - 0.5; return TR;
}
// pits: torn little hollows, many in one place and none in another. Gives 0..1
function pits(u, v, px, s, much) { const c = cells(u + (noise(u, v, px * 5, px * 5, s + 1) - 0.5) * 0.7 / px, v + (noise(u, v, px * 5, px * 5, s + 2) - 0.5) * 0.45 / px, px, px, s, 1), k = hash(c.id, 1, s + 3); return k < much * smooth(0.40, 0.72, fbm(u, v, 7, 7, s + 4, 3)) ? smooth(0.34, 0.10, Math.hypot(c.cx * 0.7, c.cy * 1.2) / (0.25 + 0.75 * hash(c.id, 2, s + 3) ** 2)) : 0; }
const S1 = 2000;      // (a sheet is two metres: mm)
// lichen: little pale rosettes. Gives 0..1
function lichen(u, v, px, s, much) { const c = cells(u + (noise(u, v, px * 4, px * 4, s + 9) - 0.5) * 0.35 / px, v + (noise(u, v, px * 4, px * 4, s + 10) - 0.5) * 0.35 / px, px, px, s, 0.9); return hash(c.id, 3, s) < much ? smooth(0.42, 0.30, c.d1 / (0.35 + 0.65 * hash(c.id, 4, s))) * (0.75 + 0.25 * smooth(0.0, 0.25, c.d1)) : 0; }
// wood as it is sawn: the rings run along it in long arches. x: across (-1..1), phase wraps along v
function rings(p) { const f = p - Math.floor(p); return smooth(0, 0.72, f) * smooth(1, 0.86, f); }

// ------------------------------------------------------------------ the sheets: each gives, at a spot, its tint (r g b, 1 = the paint itself, in light, not in
// screen values), its height in millimetres, mortar or wear (see above), how glossy, how deep in a crack. The middle of each sheet is laid on what it always was (MEAN), so
// that a wall keeps its color far off, where only its color is drawn. CAV: how strongly hollows are painted darker and edges lighter (from the relief itself)
const MEAN = { brick: [0.740, 0.733, 0.732], plaster: [0.872, 0.870, 0.869], stone: [0.929, 0.928, 0.927], ashlar: [0.908, 0.892, 0.877], rubble: [0.777, 0.769, 0.757], pantile: [0.737, 0.740, 0.734], slate: [0.764, 0.758, 0.752], flattile: [0.757, 0.750, 0.749], wood: [0.947, 0.947, 0.946], boards: [0.720, 0.692, 0.625], copper: [0.930, 0.888, 0.870], metal: [0.943, 0.942, 0.942], thatch: [0.826, 0.820, 0.806], flint: [1.058, 1.030, 0.972] };
const CAV = { brick: [0.30, 1.6, 10], plaster: [0.10, 0.5, 12], stone: [0.14, 0.6, 9], ashlar: [0.24, 2.0, 12], rubble: [0.30, 5, 16], pantile: [0.16, 7, 14], slate: [0.26, 2, 9], flattile: [0.28, 2, 9], wood: [0.16, 0.25, 6], boards: [0.22, 1.2, 8], copper: [0.12, 2, 9], metal: [0.10, 0.3, 8], thatch: [0.30, 5, 10], flint: [0.30, 3, 12] };
const SKIN = {
  // two metres of brick: 32 courses, a long one and a short one by turns (Flemish bond). Hand-made: each its own color, its own lean, soft and broken corners
  brick(u, v, o) {
    const C = 32, N = 6, wob = (fbm(u, v, 14, 14, 3, 3) - 0.5) * 0.10, y = v * C + wob, row = Math.floor(y), fy = y - row, off = row % 2 ? 0.5 : 0, x = u * N + off + (hash(mod(row, C), 3, 8) - 0.5) * 0.05 + wob * 0.1, per = Math.floor(x), fx = x - per;
    const long = fx < 0.6667, a = long ? fx / 0.6667 : (fx - 0.6667) / 0.3333, W = long ? 222 : 111, id = mod(per, N) * 4 + (long ? 0 : 1), r = mod(row, C), h1 = hash(id, r, 21), h2 = hash(id, r, 22), h3 = hash(id, r, 23), h4 = hash(id, r, 24);
    const X = (a - 0.5) * W, Y = (fy - 0.5) * 62.5, corner = Math.abs((X > 0 ? 1 : 0) + (Y > 0 ? 2 : 0)), chip = hash(id * 8 + corner, r, 25), rad = 4 + 5 * hash(id * 8 + corner, r, 26) + (chip > 0.86 ? 13 : 0);
    const qx = Math.abs(X) - (W / 2 - 4.6 - 1.6 * h4) + rad, qy = Math.abs(Y) - (31.25 - 4.4 - 1.4 * h3) + rad, sd = Math.hypot(Math.max(qx, 0), Math.max(qy, 0)) + Math.min(Math.max(qx, qy), 0) - rad;
    const e = -sd + (noise(u, v, 300, 300, 11) - 0.5) * 2.2 + (noise(u, v, 90, 90, 12) - 0.5) * 3.4, face = smooth(-0.6, 1.4, e), round = 1 - Math.exp(-Math.max(0, e) / 4.5);
    const crease = nz(X / 26 + id * 7.3, Y / 5 + r * 3.1 + Math.sin(X / 40 + h1 * 6) * 1.2, 31), grain = noise(u, v, 640, 640, 33) - 0.5, blot = nz(X / 34 + id * 3.7, Y / 19 + r * 5.9, 34), pit = smooth(0.80, 0.90, noise(u, v, 170, 170, 35)), fold = smooth(0.10, 0.0, Math.abs(crease - 0.5)) * smooth(0.45, 0.7, blot);
    // what the fire gave them: most of the wall's own red, some orange, some plum, a few burnt nearly blue, a few pale as straw
    let R = 1, G = 1, B = 1; if (h2 > 0.93) { R = 0.42; G = 0.52; B = 0.80; } else if (h2 > 0.78) { R = 0.72; G = 0.66; B = 0.88; } else if (h2 < 0.07) { R = 1.32; G = 1.42; B = 1.34; } else if (h2 < 0.27) { R = 1.16; G = 1.14; B = 0.86; } else if (h2 < 0.42) { R = 0.94; G = 0.80; B = 0.80; }
    const flash = smooth(0.35, 0.75, blot + (h4 - 0.5) * 0.5) * (h3 > 0.55 ? 0.30 : 0.10); let L = (0.80 + (h1 - 0.5) * 0.30) * (1 - flash) * (1 + (crease - 0.5) * 0.30 + grain * 0.14) * (1 - pit * 0.30 - fold * 0.24); const end = smooth(26, 4, Math.min(W / 2 - Math.abs(X), 60)) * (h4 > 0.6 ? 0.18 : 0); L *= 1 - end;
    const mo = (1.0 + (fbm(u, v, 40, 40, 41, 3) - 0.5) * 0.5 + grain * 0.30) * (1 - 0.18 * smooth(0, -4, e));
    o.r = lerp(mo, L * R, face); o.g = lerp(mo * 0.97, L * G, face); o.b = lerp(mo * 0.92, L * B, face); o.m = 1 - face;
    o.h = face * (2.5 + round * 5.5 + (h1 - 0.5) * 3.2 + X * (h2 - 0.5) * 0.030 + Y * (h3 - 0.5) * 0.085) + ((crease - 0.5) * 1.5 - pit * 1.5 - fold * 1.1) * face + grain * lerp(1.1, 0.6, face); o.s = 0.07 + face * (h2 > 0.93 ? 0.22 : 0.07); o.c = lerp(0.42, 1, smooth(-2, 5, e));
  },
  // lime plaster laid on by hand: the sweeps of the trowel over one another, the ridge its edge leaves, thin places, a few hollows
  plaster(u, v, o) {
    const big = trowel(u, v, 5, 6, 51), h1 = big.h, t1 = big.t, sm = trowel(u + 0.13, v + 0.37, 9, 12, 61), over = smooth(0.42, 0.56, fbm(u, v, 5, 6, 71, 3)), h = lerp(h1 * 1.25, sm.h * 0.95, over), t = lerp(t1, sm.t, over);
    const a = fbm(u, v, 4, 5, 5, 4) - 0.5, b = fbm(u, v, 26, 30, 9, 3) - 0.5, g = noise(u, v, 620, 620, 13) - 0.5, bl = cells(u, v, 40, 40, 15, 1), hole = hash(bl.id, 1, 16) > 0.93 ? smooth(0.13, 0.05, bl.d1) : 0, thin = smooth(0.60, 0.72, fbm(u, v, 9, 8, 17, 4));
    const L = 0.88 * (1 + t * 0.12 + a * 0.22 + b * 0.16 + (h - 0.3) * 0.055 + g * 0.05) * (1 - hole * 0.25) * (1 - thin * 0.10), warm = a * 0.22 + t * 0.05 + thin * 0.05; o.r = L * (1 + warm * 0.7); o.g = L; o.b = L * (1 - warm * 1.2);
    // the order it falls in: big scabs with torn edges
    o.m = wide(fbm(u, v, 5, 6, 81, 6) * 0.72 + fbm(u, v, 40, 44, 82, 3) * 0.28); o.h = h * 1.5 + a * 7 + b * 2.4 + g * 0.35 - hole * 2.2 - thin * 0.8; o.s = 0.07 + (1 - thin) * 0.03; o.c = 1 - hole * 0.4;
  },
  // cut stone, for frames, cornices and steps: dressed with a chisel, rubbed since, with shells and pits in it and a little lichen
  stone(u, v, o) {
    const a = fbm(u, v, 5, 6, 3, 4) - 0.5, b = fbm(u, v, 34, 40, 7, 3) - 0.5, g = noise(u, v, 760, 760, 9) - 0.5, bed = fbm(u, v, 3, 46, 11, 3) - 0.5, mark = noise(u, v, 230, 26, 14) - 0.5, rub = smooth(0.45, 0.6, fbm(u, v, 9, 9, 16, 3));
    const pit = pits(u, v, 120, 113, 0.42), li = lichen(u, v, 30, 21, 0.22) * smooth(0.42, 0.60, fbm(u, v, 5, 5, 22, 3));
    const L = 0.92 * (1 + a * 0.46 + b * 0.36 + bed * 0.24 + g * 0.08 + mark * (1 - rub) * 0.18) * (1 - pit * 0.34); o.r = L * (1 + a * 0.12 + li * 0.05); o.g = L * (1 + li * 0.10); o.b = L * (1 - a * 0.18 - li * 0.16);
    o.m = wide(fbm(u, v, 12, 12, 24, 5) * 0.7 + noise(u, v, 130, 130, 25) * 0.3); o.h = b * 2.4 + bed * 1.6 + g * 0.6 + mark * (1 - rub) * 1.0 - pit * 2.6 + li * 0.5; o.s = 0.12 + rub * 0.08; o.c = 1 - pit * 0.45;
  },
  // big squared blocks: 2 m across, five courses of 40 cm; each dressed by another hand, some with a corner gone
  ashlar(u, v, o) {
    const C = 5, N = 3, y = v * C, row = Math.floor(y), fy = y - row, r = mod(row, C), x = u * N + (row % 2 ? 0.5 : 0), per = Math.floor(x), fx = x - per, id = mod(per, N) + r * 7, X = (fx - 0.5) * 666.7, Y = (fy - 0.5) * 400, corner = (X > 0 ? 1 : 0) + (Y > 0 ? 2 : 0), chip = hash(id * 8 + corner, 1, 25), rad = 8 + (chip > 0.8 ? 38 : 0);
    const qx = Math.abs(X) - (333.3 - 3.5) + rad, qy = Math.abs(Y) - (200 - 3.5) + rad, e = -(Math.hypot(Math.max(qx, 0), Math.max(qy, 0)) + Math.min(Math.max(qx, qy), 0) - rad) + (noise(u, v, 120, 120, 5) - 0.5) * 3.6 + (fbm(u, v, 24, 24, 6, 3) - 0.5) * 8 * smooth(60, 10, Math.max(qx, qy) + rad > 0 ? 0 : 60), face = smooth(-0.4, 2.0, e), bev = 1 - Math.exp(-Math.max(0, e) / 6);
    const dir = hash(id, 5, 9), sl = dir < 0.33 ? 0.9 : dir < 0.66 ? -0.7 : 0, tool = nz((X + Y * sl) / 5.2 + id * 9.1, (Y - X * sl) / 60, 11) - 0.5, margin = smooth(30, 24, e), a = nz(X / 130 + id * 5.7, Y / 90, 12) - 0.5, bed = nz(X / 190 + id * 3.3, Y / 11 + Math.sin(X / 70 + id) * 1.4, 13) - 0.5, g = noise(u, v, 700, 700, 14) - 0.5, t = hash(id, 2, 17), w = hash(id, 3, 19) - 0.5;
    const pit = pits(u, v, 100, 123, 0.40), li = lichen(u, v, 24, 31, 0.10) * smooth(0.45, 0.62, fbm(u, v, 4, 4, 32, 3));
    let L = (0.86 + (t - 0.5) * 0.40) * (1 + a * 0.34 + bed * 0.20 + tool * 0.16 * (1 - margin) + g * 0.09) * (1 - pit * 0.32); L *= lerp(0.50, 1, face); o.r = L * (1 + w * 0.26); o.g = L * (1 + li * 0.10); o.b = L * (1 - w * 0.34 - li * 0.18);
    o.m = wide(fbm(u, v, 10, 10, 34, 5)); o.h = bev * 12 + tool * 2.0 * (1 - margin) * bev + bed * 1.3 + a * 3 + g * 0.6 - pit * 2.6 + X * (t - 0.5) * 0.008 + Y * w * 0.016; o.s = 0.10; o.c = lerp(0.40, 1, smooth(-1, 7, e));
  },
  // field stones in lime, each split its own way: flat faces that take the light one by one
  rubble(u, v, o) {
    const wx = (fbm(u, v, 16, 16, 3, 3) - 0.5) * 0.014, wy = (fbm(u, v, 16, 16, 5, 3) - 0.5) * 0.014, c = stones(u + wx, v + wy, 8, 15, 9, 0.86, 5), id = c.id, X = c.x, Y = c.y, e = c.e - 7 + (noise(u, v, 190, 190, 11) - 0.5) * 3.4, t = hash(id, 1, 13), k = hash(id, 2, 19), face = smooth(-0.5, 2.2, e), dome = 1 - Math.exp(-Math.max(0, e) / 11);
    const f = broken(X, Y, id, 41, 5, 0.16, 70), bed = nz(X / 60 + id, Y / 7 + Math.sin(X / 30 + id) * 0.8, 15) - 0.5, a = nz(X / 40 + id * 2.3, Y / 30, 16) - 0.5, g = noise(u, v, 640, 640, 17) - 0.5, sand = noise(u, v, 380, 380, 18) - 0.5, li = lichen(u, v, 26, 27, 0.09), chalk = k > 0.86 ? 1 : 0;
    let R = 1, G = 1, B = 1; if (k < 0.18) { R = 1.16; G = 1.0; B = 0.72; } else if (k < 0.36) { R = 0.80; G = 0.86; B = 0.98; } else if (k < 0.48) { R = 1.02; G = 0.86; B = 0.78; } else if (chalk) { R = 1.3; G = 1.3; B = 1.22; }
    const L = (0.74 + (t - 0.5) * 0.46) * (1 + a * 0.42 + bed * 0.26 + g * 0.12) * (1 + li * 0.35), mo = 1.02 * (1 + (fbm(u, v, 30, 30, 23, 3) - 0.5) * 0.4 + sand * 0.22) * (1 - 0.15 * smooth(0, -6, e));
    o.r = lerp(mo, L * R, face); o.g = lerp(mo * 0.97, L * G * (1 + li * 0.05), face); o.b = lerp(mo * 0.91, L * B * (1 - li * 0.25), face); o.m = 1 - face; o.h = dome * 13 + Math.max(-9, f) * dome + bed * 2.4 * face + a * 3 * face + g * 0.6 + (1 - face) * sand * 1.4; o.s = 0.08; o.c = lerp(0.38, 1, smooth(-3, 10, e));
  },
  // curved roof tiles: ten across two metres, six rows down; no two lie quite alike, frost has had some of their lips, moss sits in the hollows
  pantile(u, v, o) {
    const N = 10, C = 6, y0 = v * C, col0 = Math.floor(u * N), y = y0 + (hash(mod(col0, N), mod(Math.floor(y0), C), 2) - 0.5) * 0.05 + (fbm(u, v, 5, 3, 1, 2) - 0.5) * 0.10, row = Math.floor(y), fy = y - row, r = mod(row, C), x = u * N + (hash(r, 1, 3) - 0.5) * 0.10, col = Math.floor(x), fx = x - col, id = mod(col, N) + r * 13, t = hash(id, 1, 5), t2 = hash(id, 2, 7), t3 = hash(id, 3, 8);
    const roll = fx < 0.62 ? -Math.sin(fx / 0.62 * Math.PI) * 0.55 : Math.sin((fx - 0.62) / 0.38 * Math.PI), bite = t3 > 0.82 ? smooth(0.16, 0.02, Math.abs(fx - 0.2 - 0.6 * hash(id, 4, 9))) * 0.10 : 0, lip = smooth(0.0, 0.055, fy - bite + (noise(u, v, 150, 60, 9) - 0.5) * 0.03), g = noise(u, v, 600, 600, 11) - 0.5, a = nz(fx * 5 + id * 3.1, fy * 6, 13) - 0.5, run = nz(fx * 14 + id * 5.7, fy * 1.6, 14) - 0.5;
    const mo = fbm(u, v, 13, 14, 15, 4) + smooth(0.0, -0.5, roll) * 0.10 + smooth(0.45, 0.0, fy) * 0.05 + (noise(u, v, 130, 130, 16) - 0.5) * 0.16, moss = smooth(0.70, 0.76, mo), li = lichen(u, v, 34, 17, 0.14) * smooth(0.45, 0.60, fbm(u, v, 5, 5, 18, 3)) * (1 - moss);
    let R = 1, G = 1, B = 1; if (t2 > 0.90) { R = 0.50; G = 0.56; B = 0.72; } else if (t2 > 0.74) { R = 0.78; G = 0.70; B = 0.80; } else if (t2 < 0.12) { R = 1.24; G = 1.40; B = 1.30; } else if (t2 < 0.32) { R = 1.10; G = 1.16; B = 0.86; }
    let L = (0.80 + (t - 0.5) * 0.36) * (1 + a * 0.40 + run * 0.26 + g * 0.10 + roll * 0.14) * lerp(0.34, 1, lip) * (1 + smooth(0.16, 0.06, fy) * lip * 0.16); o.r = lerp(L * R, 0.27 + a * 0.2, moss); o.g = lerp(L * G, 1.30 + a * 0.7, moss); o.b = lerp(L * B, 0.62, moss); o.r += li * 0.30; o.g += li * 0.36; o.b += li * 0.22;
    o.m = wide(mo); o.h = roll * 27 + (1 - fy) * 20 * lip + (t - 0.5) * 7 + (fx - 0.5) * (t3 - 0.5) * 14 + g * 0.9 + a * 1.6 + moss * (5 + noise(u, v, 240, 240, 19) * 5) + li * 1; o.s = 0.20 * (1 - moss) + 0.03; o.c = lerp(0.36, 1, lip) * lerp(0.72, 1, smooth(-0.6, 0.1, roll));
  },
  // slates: eight across, ten rows, each row half a slate along; split along their grain, corners gone, one or two slipped
  slate(u, v, o) {
    const N = 8, C = 10, x0 = u * N, y0 = v * C, c0 = Math.floor(x0 + (Math.floor(y0) % 2 ? 0.5 : 0)), slip = hash(mod(c0, N), mod(Math.floor(y0), C), 31), y = y0 + (slip > 0.93 ? 0.16 : (slip - 0.5) * 0.08), row = Math.floor(y), fy = y - row, r = mod(row, C), x = x0 + (row % 2 ? 0.5 : 0) + (noise(u, v, 40, 40, 3) - 0.5) * 0.04, col = Math.floor(x), fx = x - col, id = mod(col, N) + r * 17, t = hash(id, 1, 5), t2 = hash(id, 2, 7), t3 = hash(id, 3, 9);
    const X = (fx - 0.5) * 250, Y = fy * 200, corner = X > 0 ? 1 : 0, cut = hash(id * 2 + corner, 4, 11) > 0.72 ? 14 + 26 * hash(id * 2 + corner, 5, 11) : 3, chip = (noise(u, v, 90, 60, 9) - 0.5) * 9 + (noise(u, v, 260, 260, 10) - 0.5) * 3, side = 125 - 2.2 - Math.abs(X), e = Math.min(side, Y - 3 + chip, (side + Y - cut) * 0.707 + chip), f = smooth(0, 3.2, e);
    const ly = nz(X / 90 + id * 3.7, Y / 60, 12), step = Math.floor(ly * 5) / 5, lam = nz(X / 34 + id, Y / 80 + id, 13) - 0.5, vein = smooth(0.05, 0, Math.abs(ly * 5 - Math.floor(ly * 5) - 0.02)), g = noise(u, v, 700, 700, 14) - 0.5, moss = smooth(0.71, 0.77, fbm(u, v, 14, 15, 15, 4) + smooth(24, 0, e) * 0.10 + (noise(u, v, 140, 140, 16) - 0.5) * 0.14), li = lichen(u, v, 30, 17, 0.16) * smooth(0.42, 0.60, fbm(u, v, 5, 5, 18, 3)) * (1 - moss);
    let R = 1, G = 1, B = 1; if (t2 > 0.80) { R = 1.08; G = 0.86; B = 1.06; } else if (t2 > 0.62) { R = 0.86; G = 1.04; B = 0.96; } else if (t2 < 0.12) { R = 1.24; G = 1.06; B = 0.84; }
    let L = (0.78 + (t - 0.5) * 0.50) * (1 + (step - 0.4) * 0.24 + lam * 0.30 + g * 0.08) * (1 - vein * 0.10) * lerp(0.26, 1, f) * (1 + smooth(16, 4, e) * f * 0.18); o.r = lerp(L * R, 0.50, moss) + li * 0.34; o.g = lerp(L * G, 0.86 + g * 0.3, moss) + li * 0.36; o.b = lerp(L * B, 0.40, moss) + li * 0.24;
    o.m = wide(fbm(u, v, 14, 15, 15, 4)); o.h = (1 - fy) * 10 * f + (t - 0.5) * 3.4 + step * 1.6 + lam * 1.0 + X * (t3 - 0.5) * 0.022 + moss * (3 + noise(u, v, 240, 240, 19) * 4) + li * 0.6; o.s = 0.36 * (1 - moss) * (1 - li * 0.6); o.c = lerp(0.36, 1, f);
  },
  // flat clay tiles with rounded ends: ten across, twelve rows; each a little warped
  flattile(u, v, o) {
    const N = 10, C = 12, y0 = v * C, c0 = Math.floor(u * N + (Math.floor(y0) % 2 ? 0.5 : 0)), y = y0 + (hash(mod(c0, N), mod(Math.floor(y0), C), 31) - 0.5) * 0.13 + (fbm(u, v, 5, 4, 1, 2) - 0.5) * 0.16, row = Math.floor(y), fy = y - row, r = mod(row, C), x = u * N + (row % 2 ? 0.5 : 0) + (noise(u, v, 30, 30, 3) - 0.5) * 0.05, col = Math.floor(x), fx = x - col, id = mod(col, N) + r * 19, t = hash(id, 1, 5), t2 = hash(id, 2, 7), t3 = hash(id, 3, 8), X = (fx - 0.5) * 200;
    const round = 0.34 * (1 - Math.sqrt(Math.max(0, 1 - Math.pow((fx - 0.5) * 2, 2)))), bite = t3 > 0.84 ? smooth(0.20, 0.04, Math.abs(fx - 0.25 - 0.5 * hash(id, 4, 9))) * 0.12 : 0, low = fy - round - bite + (noise(u, v, 120, 90, 9) - 0.5) * 0.06, lip = smooth(0.0, 0.05, low), side = smooth(0.012, 0.04, Math.min(fx, 1 - fx)), under = low < 0, f = Math.min(lip, side), g = noise(u, v, 700, 700, 13) - 0.5, a = nz(fx * 4 + id * 3.1, fy * 4, 15) - 0.5, run = nz(fx * 16 + id * 5.7, fy * 1.3, 14) - 0.5;
    const mo = fbm(u, v, 13, 15, 15, 4) + smooth(0.25, 0.0, low) * 0.06 + (noise(u, v, 130, 130, 16) - 0.5) * 0.16, moss = smooth(0.71, 0.76, mo), li = lichen(u, v, 34, 17, 0.14) * smooth(0.45, 0.60, fbm(u, v, 5, 5, 18, 3)) * (1 - moss);
    let R = 1, G = 1, B = 1; if (t2 > 0.90) { R = 0.50; G = 0.56; B = 0.72; } else if (t2 > 0.74) { R = 0.78; G = 0.70; B = 0.80; } else if (t2 < 0.10) { R = 1.24; G = 1.40; B = 1.30; } else if (t2 < 0.32) { R = 1.10; G = 1.16; B = 0.86; }
    let L = (0.82 + (t - 0.5) * 0.40) * (1 + a * 0.36 + run * 0.24 + g * 0.09); L *= under ? 0.34 : lerp(0.36, 1, f); L *= 1 + smooth(0.16, 0.05, low) * f * 0.18; o.r = lerp(L * R, 0.27 + a * 0.2, moss) + li * 0.30; o.g = lerp(L * G, 1.30 + a * 0.7, moss) + li * 0.36; o.b = lerp(L * B, 0.62, moss) + li * 0.22;
    o.m = wide(mo); o.h = (under ? 0 : 10 * f + (1 - fy) * 5 + (t - 0.5) * 3 + X * (t3 - 0.5) * 0.05 - X * X * 0.00035 * (t2 - 0.3)) + a * 1.0 + g * 0.5 + moss * (4 + noise(u, v, 240, 240, 19) * 4) + li * 0.8; o.s = 0.16 * (1 - moss) + 0.02; o.c = under ? 0.42 : lerp(0.42, 1, f);
  },
  // painted wood: the brush goes up and down (u across, v along), the grain has risen under the paint, here and there it has cracked along it
  wood(u, v, o) {
    const br = fbm(u, v, 150, 5, 3, 3) - 0.5, br2 = noise(u, v, 420, 8, 4) - 0.5, slow = fbm(u, v, 12, 3, 7, 3) - 0.5, p = fbm(u, v, 14, 1, 8, 2) * 15 + slow * 2, ring = rings(p), pore = noise(u, v, 760, 36, 9) - 0.5, cr = Math.abs(fbm(u, v, 60, 3, 11, 3) - 0.5), crack = smooth(0.012, 0.002, cr) * smooth(0.58, 0.70, fbm(u, v, 20, 6, 12, 3)), drip = smooth(0.72, 0.9, noise(u, v, 90, 3, 13));
    const L = 0.94 * (1 + br * 0.34 + br2 * 0.12 + slow * 0.22 + (ring - 0.5) * 0.11 + pore * 0.07 + drip * 0.05) * (1 - crack * 0.45); o.r = L; o.g = L; o.b = L * (1 + slow * 0.10); o.m = clamp(wide(fbm(u, v, 46, 5, 14, 5)) * 0.75 + (noise(u, v, 300, 40, 15) - 0.5) * 0.3 + (1 - ring) * 0.12 + crack * 0.3);
    o.h = br * 1.1 + br2 * 0.45 + ring * 0.55 + pore * 0.30 - crack * 1.3; o.s = 0.50 - crack * 0.3; o.c = 1 - crack * 0.45;
  },
  // bare boards: sixteen across two metres; the rings run through them in long arches, round a knot or two, and weather has gone deeper between them
  boards(u, v, o) {
    const N = 16, x = u * N, col = Math.floor(x), fx = x - col, id = mod(col, N), t = hash(id, 1, 3), t2 = hash(id, 2, 4), t3 = hash(id, 3, 5), X = (fx - 0.5) * 125, mid = (t2 - 0.5) * 70 + (noise(u, v, N, 3, 6) - 0.5) * 34, w = X - mid, B = (t3 < 0.5 ? -1 : 1) * (3 + Math.floor(t * 5)); let near = 0, kn = 0, kd = 99;
    for (let q = 0; q < 2; q++) { if (hash(id, q, 7) < 0.45) continue; const dy = (mod(v - hash(id, q, 8) + 0.5, 1) - 0.5) * 2000, dx = X - (hash(id, q, 9) - 0.5) * 80, d = Math.hypot(dx, dy * 0.42) / (5 + 6 * hash(id, q, 10)); if (d < kd) kd = d; near += Math.exp(-d * d * 0.10); }
    kn = smooth(1.35, 0.9, kd); const p = w * w * 0.0021 + B * v + near * 3.2 + (fbm(u, v, 30, 4, 11, 3) - 0.5) * 1.6 + t * 7, ring = kd < 1.4 ? 0.5 + 0.5 * Math.sin(kd * 16) : rings(p), pore = noise(u, v, 700, 26, 12) - 0.5, slow = fbm(u, v, 20, 4, 13, 3) - 0.5, shake = smooth(0.010, 0.002, Math.abs(fbm(u, v, 40, 2, 14, 3) - 0.5)) * smooth(0.60, 0.72, fbm(u, v, 12, 5, 15, 3)), e = 62.5 - 2.2 - Math.abs(X) + (noise(u, v, 60, 40, 16) - 0.5) * 1.6, edge = smooth(-0.4, 2.6, e);
    let L = (0.70 + (t - 0.5) * 0.40) * (1 - (1 - ring) * 0.40 + slow * 0.40 + pore * 0.22) * (1 - kn * 0.55) * (1 - shake * 0.6) * (1 - 0.22 * smooth(0.0, 1, near) * (1 - kn)); L *= lerp(0.20, 1, edge); const nail = Math.min(Math.hypot(Math.abs(X) - 38, (mod(v * 3 + 0.5, 1) - 0.5) * 667), 99), na = smooth(4, 3, nail); L = lerp(L, 0.22, na); o.r = L * (1.04 + slow * 0.2); o.g = L * (1 + na * 0.1); o.b = L * (0.92 - slow * 0.3 + na * 0.2);
    o.m = wide(fbm(u, v, 40, 5, 17, 5)); o.h = edge * 7 + (ring - 0.5) * 1.8 + pore * 0.7 - shake * 2.6 - kn * 0.6 + (t - 0.5) * 3 + X * (t2 - 0.5) * 0.03 + na * 1; o.s = 0.14; o.c = lerp(0.36, 1, edge) * (1 - shake * 0.4);
  },
  // old copper: standing seams each half metre, streaked green
  copper(u, v, o) {
    const N = 4, x = u * N, fx = x - Math.floor(x), id = mod(Math.floor(x + 0.5), N), seam = smooth(0.030, 0.016, Math.abs(fx - 0.5)), foot = smooth(0.09, 0.03, Math.abs(fx - 0.5)) * (1 - seam), streak = fbm(u, v, 60, 2, 3, 4) - 0.5, a = fbm(u, v, 6, 6, 7, 4) - 0.5, dent = fbm(u, v, 9, 11, 8, 2) - 0.5, g = noise(u, v, 500, 500, 9) - 0.5, joint = smooth(0.006, 0.0, Math.abs(mod(v * 2 + Math.floor(x) * 0.5, 1) - 0.5)), bare = smooth(0.60, 0.74, fbm(u, v, 26, 3, 13, 5) + seam * 0.10), t = hash(id, 1, 14) - 0.5;
    const L = 0.90 * (1 + streak * 0.70 + a * 0.30 + t * 0.12 + g * 0.08) * (1 + seam * 0.18 - foot * 0.22 - joint * 0.4); o.r = L * (1 + bare * 0.95); o.g = L * (1 - bare * 0.30); o.b = L * (1 - bare * 0.52 + streak * 0.2); o.m = wide(fbm(u, v, 26, 3, 13, 5)); o.h = seam * 22 + a * 4 + dent * 9 - joint * 2.4 + g * 0.3; o.s = 0.30 + bare * 0.12; o.c = 1 - joint * 0.4 - foot * 0.22;
  },
  // painted or plain metal
  metal(u, v, o) { const a = fbm(u, v, 12, 12, 3, 4) - 0.5, g = noise(u, v, 620, 620, 5) - 0.5, rub = fbm(u, v, 200, 10, 7, 3) - 0.5, ham = cells(u, v, 90, 90, 8, 1), h = smooth(0.7, 0.0, ham.d1); const L = 0.94 * (1 + a * 0.24 + g * 0.08 + rub * 0.12 + (h - 0.5) * 0.05); o.r = L * (1 + a * 0.10); o.g = L; o.b = L * (1 - a * 0.06); o.m = clamp(wide(fbm(u, v, 22, 22, 9, 5)) * 0.8 + (noise(u, v, 260, 260, 10) - 0.5) * 0.3); o.h = a * 1.4 + g * 0.3 + h * 0.5; o.s = 0.60 + a * 0.2; o.c = 1; },
  // leaves and petals: only a breath of brushwork
  leaf(u, v, o) { o.old = 1; const a = fbm(u, v, 50, 50, 3, 4), g = noise(u, v, 400, 400, 5) - 0.5; const L = 0.98 + (a - 0.5) * 0.28 + g * 0.06; o.r = L; o.g = L * (1 + (a - 0.5) * 0.06); o.b = L * (1 - (a - 0.5) * 0.08); o.m = 0; o.h = (a - 0.5) * 2; o.s = 0.30; o.c = 1; },
  // cloth (awnings, curtains, flags): a fine weave
  cloth(u, v, o) { o.old = 1; const w = Math.sin(u * Math.PI * 2 * 400) * Math.sin(v * Math.PI * 2 * 400), a = fbm(u, v, 9, 5, 3, 4), f = fbm(u, v, 60, 6, 7, 3); const L = 0.97 + w * 0.035 + (a - 0.5) * 0.14 + (f - 0.5) * 0.10; o.r = L; o.g = L; o.b = L; o.m = 0; o.h = w * 0.4 + (f - 0.5) * 2; o.s = 0.05; o.c = 1; },
  // reed thatch, laid down the slope: straws, here and there a sunken lock, and every half metre the soft edge of the course above
  thatch(u, v, o) {
    const bend = (fbm(u, v, 9, 5, 3, 3) - 0.5) * 0.034, x = u + bend * (0.5 + 0.5 * Math.sin(v * Math.PI * 2)), straw = noise(x, v, 520, 11, 5), straw2 = noise(x, v, 330, 17, 6), lock = fbm(x, v, 120, 6, 7, 3), tuft = fbm(x, v, 30, 8, 11, 4), g = noise(u, v, 900, 60, 13) - 0.5, one = smooth(0.80, 0.90, straw2);
    const C = 4, w2 = (fbm(u, v, 26, 4, 17, 3) - 0.5) * 0.44 + (noise(u, v, 210, 4, 19) - 0.5) * 0.24, fy = mod(v * C + w2, 1), lip = smooth(0.0, 0.10, fy), under = smooth(0.86, 1.0, fy), deep = smooth(0.36, 0.16, lock) + smooth(0.24, 0.10, straw) * 0.5, moss = smooth(0.74, 0.86, fbm(u, v, 7, 6, 23, 5)) * 0.6;
    const L = 0.80 * (1 + (straw - 0.5) * 0.60 + (lock - 0.5) * 0.60 + (tuft - 0.5) * 0.50 + g * 0.16 + one * 0.24) * (1 - Math.min(1, deep) * 0.42) * (1 - under * 0.32) * (1 + (1 - lip) * 0.12), warm = (tuft - 0.5) * 0.34 + one * 0.08; o.r = L * (1 + warm * 0.6) * (1 - moss * 0.35); o.g = L * (1 + moss * 0.05); o.b = L * (1 - warm * 1.5) * (1 - moss * 0.35);
    o.m = wide(fbm(u, v, 7, 6, 23, 5)); o.h = (straw - 0.5) * 6 + (lock - 0.5) * 16 + (tuft - 0.5) * 16 + lip * 6 - under * 11 + one * 2; o.s = 0.06; o.c = (1 - Math.min(1, deep) * 0.5) * lerp(1, 0.62, under);
  },
  // flints set in lime: knapped ones dark and glassy, whole ones in their pale rind, a course of them now and then nearly straight
  flint(u, v, o) {
    const wx = (fbm(u, v, 22, 22, 3, 3) - 0.5) * 0.013, wy = (fbm(u, v, 22, 22, 5, 3) - 0.5) * 0.010, c = stones(u + wx, v + wy, 17, 24, 9, 0.84, 6), id = c.id, X = c.x, Y = c.y, t = hash(id, 1, 13), k = hash(id, 2, 15), t3 = hash(id, 3, 21), split = k > 0.38 ? 1 : 0, e = c.e - 6.5 - 5 * hash(id, 4, 22) + (noise(u, v, 240, 240, 11) - 0.5) * (split ? 3.6 : 1.8), face = smooth(-0.3, 1.3, e), dome = 1 - Math.exp(-Math.max(0, e) / (split ? 5 : 15));
    const f = split ? broken(X + (nz(X / 14 + id, Y / 14, 41) - 0.5) * 7, Y + (nz(X / 14, Y / 14 + id, 42) - 0.5) * 7, id, 43, 4, 0.30, 26) : 0, a = nz(X / 22 + id * 3.1, Y / 17, 17) - 0.5, g = noise(u, v, 760, 760, 19) - 0.5, sand = noise(u, v, 360, 360, 18) - 0.5, rind = split * smooth(7 + 6 * t, 2, e + a * 6), cloud = split * smooth(0.55, 0.85, nz(X / 16 + id * 7, Y / 16, 20)), li = lichen(u, v, 40, 27, 0.05);
    // split ones: blue-black, honey, smoke; whole ones in their chalky rind
    let R = 1, G = 1, B = 1, L; if (split) { L = 0.42 + (t - 0.5) * 0.36; if (t3 < 0.40) { R = 0.80; G = 0.94; B = 1.24; } else if (t3 < 0.62) { R = 1.42; G = 1.08; B = 0.68; } else if (t3 < 0.80) { R = 0.70; G = 0.78; B = 0.94; } L *= 1 + a * 0.5 + cloud * 0.8 + f * 0.012; const q = rind * 0.9; R = lerp(R, 1.03, q); G = lerp(G, 1.0, q); B = lerp(B, 0.92, q); L = lerp(L, 1.5, q); } else { L = 1.18 + (t - 0.5) * 0.7; L *= 1 + a * 0.34 + g * 0.10; if (t3 < 0.35) { R = 1.10; G = 0.98; B = 0.78; } else if (t3 > 0.75) { R = 0.92; G = 0.97; B = 1.04; } }
    // the lime between, with chips of flint pressed into the wide places
    const gal = cells(u, v, 110, 120, 25, 1), pin = smooth(-1.5, -3.5, e) * (hash(gal.id, 1, 26) > 0.72 ? smooth(0.40, 0.30, gal.d1) : 0), mo = 1.42 * (1 + (fbm(u, v, 40, 40, 23, 3) - 0.5) * 0.5 + sand * 0.24) * (1 - smooth(1, -1.5, e) * 0.12);
    o.r = lerp(lerp(mo * 1.02, 0.34, pin), L * R + li * 0.3, face); o.g = lerp(lerp(mo * 0.98, 0.38, pin), L * G + li * 0.32, face); o.b = lerp(lerp(mo * 0.90, 0.46, pin), L * B, face); o.m = (1 - face) * (1 - pin);
    o.h = face * (3 + dome * (split ? 5 : 11)) + Math.max(-7, f) * dome * 1.0 * split + a * (split ? 0.8 : 3) * face + g * 0.4 + (1 - face) * sand * 1.4 + pin * 2; o.s = lerp(lerp(0.06, 0.4, pin), split ? 0.50 * (1 - rind * 0.8) : 0.12, face); o.c = lerp(0.42, 1, smooth(-3, 7, e));
  },
  // painted siding: sixteen level boards across two metres, each lapped over the one below (u goes up the wall here, v along the boards: lay it with the
  // pattern turned). The paint is even; what shows is the lap's shadow, the brush, and here and there where two boards meet
  siding(u, v, o) { o.old = 1;
    const N = 16, x = u * N, row = mod(Math.floor(x), N), fx = x - Math.floor(x), t = hash(row, 3, 21), at = hash(row, 5, 22), brush = fbm(u, v + t, 300, 6, 23, 3) - 0.5, slow = fbm(u, v, 5, 4, 24, 3) - 0.5, meet = Math.abs(mod(v - at + 0.5, 1) - 0.5) * 2000, joint = smooth(2.4, 0.8, meet), lap = smooth(0.80, 1.0, fx), lip = smooth(0.075, 0.02, fx);
    let L = 0.985 + (t - 0.5) * 0.045 + brush * 0.085 + slow * 0.05 + lip * 0.035; L *= 1 - lap * 0.34 - joint * 0.40; const old = smooth(0.66, 0.82, fbm(u, v, 9, 5, 25, 4)) * smooth(0.40, 0.0, fx) * 0.05; o.r = L; o.g = L * (1 - old * 0.6); o.b = L * (1 - old * 1.6); o.m = 0; o.h = (1 - fx) * 11 + brush * 0.8 - joint * 2.5; o.s = 0.34; o.c = 1 - lap * 0.55;
  },
  // the smooth coat of newer walls: floated flat, a grain of fine sand, no crack in it
  render(u, v, o) { o.old = 1;
    const float = fbm(u, v, 14, 11, 31, 4) - 0.5, slow = fbm(u, v, 3, 2, 32, 3) - 0.5, g = noise(u, v, 620, 620, 33) - 0.5, g2 = noise(u, v, 1000, 1000, 34) - 0.5, L = 0.985 + float * 0.055 + slow * 0.05 + g * 0.035 + g2 * 0.03; o.r = L; o.g = L * (1 - slow * 0.012); o.b = L * (1 - slow * 0.030); o.m = 0; o.h = float * 1.9 + g * 0.75 + g2 * 0.35; o.s = 0.07; o.c = 1;
  },
  // a roof of steel sheets: a standing seam each half metre, hardly a wave in them
  seam(u, v, o) { o.old = 1;
    const N = 4, x = u * N, fx = x - Math.floor(x), d = Math.abs(fx - 0.5) * 500, rib = smooth(14, 10, d), foot = smooth(34, 13, d) * (1 - rib), wave = fbm(u, v, 4, 3, 41, 3) - 0.5, tone = hash(mod(Math.floor(x + 0.5), N), 2, 42) - 0.5, rain = fbm(u, v, 160, 3, 43, 3) - 0.5, L = 0.97 + tone * 0.045 + wave * 0.05 + rain * 0.06 + rib * 0.06 - foot * 0.12; o.r = L; o.g = L; o.b = L * (1 + rain * 0.03); o.m = 0; o.h = rib * 26 + wave * 4; o.s = 0.42; o.c = 1 - foot * 0.35;
  },
};
const NAMES = Object.keys(SKIN);

// ------------------------------------------------------------------ pictures
const CRC = new Int32Array(256).map((_, n) => { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; return c; });
function crc(b) { let c = -1; for (let i = 0; i < b.length; i++) c = CRC[(c ^ b[i]) & 255] ^ (c >>> 8); return (c ^ -1) >>> 0; }
function png(file, rgba) {
  const raw = Buffer.alloc((S * 4 + 1) * S); for (let y = 0; y < S; y++) { raw[y * (S * 4 + 1)] = 1; const at = (S - 1 - y) * S * 4; for (let x = 0; x < S * 4; x++) raw[y * (S * 4 + 1) + 1 + x] = (rgba[at + x] - (x >= 4 ? rgba[at + x - 4] : 0)) & 255; }      // (v goes up: the last row is written first)
  const chunk = (t, d) => { const b = Buffer.alloc(12 + d.length); b.writeUInt32BE(d.length, 0); b.write(t, 4, 'latin1'); d.copy(b, 8); b.writeUInt32BE(crc(b.subarray(4, 8 + d.length)), 8 + d.length); return b; };
  const head = Buffer.alloc(13); head.writeUInt32BE(S, 0); head.writeUInt32BE(S, 4); head[8] = 8; head[9] = 6;
  fs.writeFileSync(file, Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', head), chunk('IDAT', zlib.deflateSync(raw, { level: 4 })), chunk('IEND', Buffer.alloc(0))]));
}

// a soft copy of the relief (three plain averages one after another, joined up at the sides)
function blur(H, r) {
  let a = H; const w = 2 * r + 1; for (let pass = 0; pass < 3; pass++) for (const way of [0, 1]) { const b = new Float32Array(S * S), st = way ? S : 1, ln = way ? 1 : S; for (let j = 0; j < S; j++) { let s = 0; for (let i = -r; i <= r; i++) s += a[j * ln + ((i + S) & M) * st]; for (let i = 0; i < S; i++) { b[j * ln + i * st] = s / w; s += a[j * ln + ((i + r + 1) & M) * st] - a[j * ln + ((i - r + S) & M) * st]; } } a = b; } return a;
}
fs.mkdirSync(OUT, { recursive: true });
const want = process.argv.slice(2), list = want.length ? want : NAMES;
for (const name of list) {
  const t0 = Date.now(), k = NAMES.indexOf(name), fn = SKIN[name]; if (!fn) { console.log('no sheet called ' + name); process.exitCode = 1; continue; }
  const n2 = S * S, A = new Uint8Array(n2 * 4), B = new Uint8Array(n2 * 4), H = new Float32Array(n2), T = [0, 1, 2].map(() => new Float32Array(n2)), o = { r: 1, g: 1, b: 1, m: 0, h: 0, s: 0, c: 1, old: 0 }; let sum = [0, 0, 0], lo = 9, hi = -9;
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    fn((x + 0.5) / S, (y + 0.5) / S, o); const i = y * S + x, q = i * 4; H[i] = o.h; T[0][i] = o.old ? o.r * o.r : o.r; T[1][i] = o.old ? o.g * o.g : o.g; T[2][i] = o.old ? o.b * o.b : o.b;
    A[q + 3] = clamp(o.m) * 255 + 0.5; B[q + 2] = clamp(o.c) * 255 + 0.5; B[q + 3] = clamp(o.s) * 255 + 0.5;
  }
  const cav = CAV[name]; if (cav) { const low = blur(H, cav[2]); for (let i = 0; i < n2; i++) { const k = 1 + cav[0] * Math.tanh((H[i] - low[i]) / cav[1]); T[0][i] *= k; T[1][i] *= k; T[2][i] *= k; } }
  for (let k = 0; k < 3; k++) { let s = 0; for (let i = 0; i < n2; i++) s += T[k][i] = Math.max(0, T[k][i]); const f = MEAN[name] ? MEAN[name][k] / (s / n2) : 1; let clip = 0; for (let i = 0; i < n2; i++) { const l = Math.sqrt(T[k][i] * f); A[i * 4 + k] = clamp(l * 0.5) * 255 + 0.5; sum[k] += l; if (k === 1) { if (l < lo) lo = l; if (l > hi) hi = l; } } }
  const mm = 2000 / S;      // (a sheet is two metres)
  let steep = 0;
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    const i = y * S + x, dx = (H[y * S + ((x + 1) & M)] - H[y * S + ((x - 1) & M)]) / (2 * mm), dy = (H[((y + 1) & M) * S + x] - H[((y - 1) & M) * S + x]) / (2 * mm), l = 1 / Math.hypot(dx, dy, 1); steep += 1 - l;
    B[i * 4] = clamp(-dx * l * 0.5 + 0.5) * 255 + 0.5; B[i * 4 + 1] = clamp(-dy * l * 0.5 + 0.5) * 255 + 0.5;
  }
  // do the edges meet? the step across the seam against the usual step inside
  let seam = 0, inside = 0; for (let y = 0; y < S; y++) { seam += Math.abs(H[y * S] - H[y * S + M]) + Math.abs(H[y] - H[M * S + y]); inside += Math.abs(H[y * S + 1000] - H[y * S + 999]) + Math.abs(H[1000 * S + y] - H[999 * S + y]); }
  const n = String(k).padStart(2, '0'); png(path.join(OUT, `${n}_${name}_a.png`), A); png(path.join(OUT, `${n}_${name}_b.png`), B);
  console.log(`${n} ${name}: middle ${sum.map(q => (q / S / S).toFixed(2)).join(' ')}, light from ${lo.toFixed(2)} to ${hi.toFixed(2)}, relief ${(steep / S / S).toFixed(3)}, seam ${(seam / S).toFixed(2)} against ${(inside / S).toFixed(2)} inside, ${((Date.now() - t0) / 1000).toFixed(1)} s`);
}
