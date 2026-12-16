// The town's surfaces, painted by the computer's processor (no graphics card): brick, plaster, stone, tiles, slate, wood,
// copper and the rest. Every sheet joins up with itself on all four sides.
//   node Art/town/skins.js [name ...]        writes Art/town/skins/<n>_<name>_a.png and _b.png
// a: how much the wall's own paint is tinted (128 = not at all) and, in alpha, how much of it is mortar (keeps its own colour)
// b: the lie of the surface (x, y), how deep in a crack it is (blue, 255 = not), how glossy (alpha)
const fs = require('fs'), path = require('path'), zlib = require('zlib');
const S = 2048, M = S - 1, OUT = path.join(__dirname, 'skins');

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

// ------------------------------------------------------------------ the sheets: each gives, at a spot, its tint (r g b, 1 = the paint itself),
// its height in millimetres, how much mortar, how glossy
const SKIN = {
  // two metres of brick: 32 courses, a long one and a short one by turns (Flemish bond)
  brick(u, v, o) {
    const C = 32, N = 6, wob = (fbm(u, v, 24, 24, 3, 3) - 0.5) * 0.06;
    const y = v * C + wob, row = Math.floor(y), fy = y - row, off = row % 2 ? 0.5 : 0; let x = (u * N + off + (hash(mod(row, C), 3, 8) - 0.5) * 0.04 + wob * 0.1); const per = Math.floor(x), fx = x - per;
    const long = fx < 0.6667, a = long ? fx / 0.6667 : (fx - 0.6667) / 0.3333, wide = long ? 22.2 : 11.1, id = mod(per, N) * 4 + (long ? 0 : 1), r = mod(row, C);
    // how far in from the brick's own edge, in centimetres
    const ragged = (noise(u, v, 256, 256, 11) - 0.5) * 0.34 + (noise(u, v, 90, 90, 12) - 0.5) * 0.3;
    const ex = Math.min(a, 1 - a) * wide - 0.48, ey = Math.min(fy, 1 - fy) * 6.25 - 0.46, e = Math.min(ex, ey, ex > 0 && ey > 0 ? 0.35 * (ex + ey) : 9) + ragged;
    const face = smooth(-0.06, 0.16, e), h1 = hash(id, r, 21), h2 = hash(id, r, 22), h3 = hash(id, r, 23);
    const stroke = fbm(u, v, 40, 400, 31, 3) - 0.5, grain = noise(u, v, 700, 700, 33) - 0.5, spot = smooth(0.74, 0.86, noise(u, v, 190, 190, 35));
    let L = 0.86 + (h1 - 0.5) * 0.30 + stroke * 0.26 + grain * 0.07 - spot * 0.14; if (h2 > 0.9) L *= 0.70; else if (h2 < 0.08) L *= 1.16;      // some burnt, some pale
    // painted light along the upper edge, shade along the lower
    L += smooth(0.75, 0.0, e) * (fy > 0.5 ? 0.13 : -0.12) * face;
    const warm = (h3 - 0.5) * 0.22; o.r = L * (1 + warm); o.g = L * (1 - warm * 0.35); o.b = L * (1 - warm * 0.9 + (h2 > 0.9 ? 0.16 : 0));
    const mo = 0.90 + (fbm(u, v, 60, 60, 41, 3) - 0.5) * 0.3 + grain * 0.1; if (face < 1) { o.r = lerp(mo, o.r, face); o.g = lerp(mo * 0.98, o.g, face); o.b = lerp(mo * 0.95, o.b, face); }
    o.m = 1 - face; o.h = face * (6 + (h1 - 0.5) * 2.6) + stroke * 1.6 * face + grain * 0.8 - spot * 1.2 * face; o.s = 0.10 + face * 0.06; o.c = lerp(0.55, 1, smooth(-0.3, 0.5, e));
  },
  // smooth plaster with the trowel's sweeps and a hair crack or two
  plaster(u, v, o) {
    const a = fbm(u + (fbm(u, v, 5, 5, 2, 3) - 0.5) * 0.10, v, 7, 11, 5, 5), b = fbm(u, v, 30, 46, 9, 4), g = noise(u, v, 600, 600, 13) - 0.5, sweep = fbm(u + v * 2, v - u * 0 + 0, 18, 90, 15, 3);
    const c = cells(u + (fbm(u, v, 12, 12, 19, 3) - 0.5) * 0.08, v + (fbm(u, v, 12, 12, 23, 3) - 0.5) * 0.08, 4, 3, 27, 1), keep = smooth(0.60, 0.72, fbm(u, v, 5, 5, 29, 2)), crack = smooth(0.016, 0.004, c.d2 - c.d1) * keep;
    const worn = smooth(0.62, 0.70, fbm(u, v, 6, 5, 37, 5)) * 0.5; let L = 0.95 + (a - 0.5) * 0.22 + (b - 0.5) * 0.13 + g * 0.045 + (sweep - 0.5) * 0.07 - crack * 0.30 - worn * 0.10;
    const warm = (a - 0.5) * 0.10 + worn * 0.05; o.r = L * (1 + warm); o.g = L; o.b = L * (1 - warm * 1.2); o.m = 0; o.h = (a - 0.5) * 5 + (b - 0.5) * 2.6 + g * 0.5 + (sweep - 0.5) * 1.6 - crack * 2.4 - worn * 1.2; o.s = 0.08; o.c = 1 - crack * 0.5;
  },
  // smooth cut stone, for frames, cornices and steps
  stone(u, v, o) {
    const a = fbm(u, v, 5, 6, 3, 5), b = fbm(u, v, 60, 60, 7, 3), g = noise(u, v, 800, 800, 9) - 0.5, p = cells(u, v, 110, 110, 13, 1), pit = smooth(0.16, 0.05, p.d1) * (hash(p.id, 1, 15) > 0.86 ? 1 : 0), vein = smooth(0.035, 0.0, Math.abs(fbm(u, v, 4, 5, 17, 5) - 0.5)) * 0.06;
    const L = 0.97 + (a - 0.5) * 0.14 + (b - 0.5) * 0.10 + g * 0.06 - pit * 0.20 - vein; o.r = L * (1 + (a - 0.5) * 0.05); o.g = L; o.b = L * (1 - (a - 0.5) * 0.07); o.m = 0; o.h = (b - 0.5) * 1.1 + g * 0.6 - pit * 2.2; o.s = 0.16; o.c = 1 - pit * 0.35;
  },
  // big squared blocks: 2 m across, five courses of 40 cm
  ashlar(u, v, o) {
    const C = 5, N = 3, y = v * C, row = Math.floor(y), fy = y - row, x = u * N + (row % 2 ? 0.5 : 0) + (hash(mod(row, C), 1, 4) - 0.5) * 0.16 * 0, per = Math.floor(x), fx = x - per, id = mod(per, N) + mod(row, C) * 7;
    const rag = (noise(u, v, 130, 130, 5) - 0.5) * 0.5, e = Math.min(Math.min(fx, 1 - fx) * 66.7, Math.min(fy, 1 - fy) * 40) + rag, face = smooth(0.25, 0.7, e), bev = smooth(0.4, 2.2, e);
    const a = fbm(u + hash(id, 1, 1), v, 9, 9, 7, 4), tool = fbm(u, v, 50, 300, 11, 2) - 0.5, g = noise(u, v, 700, 700, 13) - 0.5, t = hash(id, 2, 17); let L = 0.94 + (t - 0.5) * 0.16 + (a - 0.5) * 0.14 + tool * 0.12 + g * 0.06; L += (1 - bev) * (fy > 0.5 ? 0.08 : -0.10) * face; L *= lerp(0.62, 1, face);
    const w = (hash(id, 3, 19) - 0.5) * 0.10; o.r = L * (1 + w); o.g = L; o.b = L * (1 - w); o.m = 0; o.h = bev * 11 + tool * 1.6 + g * 0.7 + (a - 0.5) * 1.6; o.s = 0.12; o.c = lerp(0.5, 1, smooth(0, 1.6, e));
  },
  // rough field stones in mortar
  rubble(u, v, o) {
    const wx = (fbm(u, v, 14, 14, 3, 3) - 0.5) * 0.035, wy = (fbm(u, v, 14, 14, 5, 3) - 0.5) * 0.035, c = cells(u + wx, v + wy, 8, 13, 9, 0.86), gap = c.d2 - c.d1 + (noise(u, v, 200, 200, 11) - 0.5) * 0.07, face = smooth(0.06, 0.16, gap), dome = smooth(0.06, 0.55, gap), t = hash(c.id, 1, 13);
    const a = fbm(u, v, 40, 40, 15, 4), g = noise(u, v, 700, 700, 17) - 0.5; let L = 0.86 + (t - 0.5) * 0.34 + (a - 0.5) * 0.28 + g * 0.08 + c.cy * 0.16 * (1 - dome); const w = (hash(c.id, 2, 19) - 0.5) * 0.26; const mo = 0.92 + (a - 0.5) * 0.2;
    o.r = lerp(mo, L * (1 + w), face); o.g = lerp(mo * 0.98, L, face); o.b = lerp(mo * 0.94, L * (1 - w * 0.8), face); o.m = 1 - face; o.h = dome * 22 + (a - 0.5) * 6 + g; o.s = 0.1; o.c = lerp(0.5, 1, smooth(0.0, 0.3, gap));
  },
  // curved roof tiles: ten across two metres, six rows down
  pantile(u, v, o) {
    const N = 10, C = 6, y = v * C, row = Math.floor(y), fy = y - row, x = u * N + (hash(mod(row, C), 1, 3) - 0.5) * 0.05, col = Math.floor(x), fx = x - col, id = mod(col, N) + mod(row, C) * 13, t = hash(id, 1, 5), t2 = hash(id, 2, 7);
    const roll = fx < 0.62 ? -Math.sin(fx / 0.62 * Math.PI) * 0.55 : Math.sin((fx - 0.62) / 0.38 * Math.PI), lip = smooth(0.0, 0.075, fy + (noise(u, v, 160, 40, 9) - 0.5) * 0.02), g = noise(u, v, 600, 600, 11) - 0.5, a = fbm(u, v, 24, 30, 13, 4), moss = smooth(0.63, 0.75, fbm(u, v, 16, 20, 15, 4)) * smooth(0.5, 0.0, fy);
    let L = 0.88 + (t - 0.5) * 0.34 + (a - 0.5) * 0.24 + roll * 0.11 + g * 0.06; if (t2 > 0.93) L *= 0.74; L *= lerp(0.52, 1, lip); L += smooth(0.22, 0.08, fy) * lip * 0.07; const w = (t2 - 0.5) * 0.18;
    o.r = L * (1 + w) * (1 - moss * 0.36); o.g = L * (1 - moss * 0.06); o.b = L * (1 - w) * (1 - moss * 0.45); o.m = 0; o.h = roll * 26 + (1 - fy) * 18 * lip + (t - 0.5) * 5 + g * 0.8; o.s = 0.20; o.c = lerp(0.45, 1, lip) * lerp(0.78, 1, smooth(-0.6, 0.1, roll));
  },
  // slates: eight across, ten rows, each row half a slate along
  slate(u, v, o) {
    const N = 8, C = 10, y = v * C, row = Math.floor(y), fy = y - row, x = u * N + (row % 2 ? 0.5 : 0) + (noise(u, v, 60, 60, 3) - 0.5) * 0.03, col = Math.floor(x), fx = x - col, id = mod(col, N) + mod(row, C) * 17, t = hash(id, 1, 5), t2 = hash(id, 2, 7);
    const chip = (noise(u, v, 100, 60, 9) - 0.5) * 0.10, lip = smooth(0.02, 0.07, fy + chip), side = smooth(0.012, 0.05, Math.min(fx, 1 - fx)), f = lip * side, a = fbm(u, v, 14, 90, 11, 4), g = noise(u, v, 700, 700, 13) - 0.5; let L = 0.90 + (t - 0.5) * 0.32 + (a - 0.5) * 0.26 + g * 0.05; L *= lerp(0.5, 1, f); L += smooth(0.2, 0.07, fy) * f * 0.09;
    o.r = L * (1 + (t2 - 0.5) * 0.10); o.g = L; o.b = L * (1 + (0.5 - t2) * 0.16); o.m = 0; o.h = (1 - fy) * 9 * f + (t - 0.5) * 3 + (a - 0.5) * 2.4; o.s = 0.34; o.c = lerp(0.5, 1, f);
  },
  // flat clay tiles with rounded ends: ten across, twelve rows
  flattile(u, v, o) {
    const N = 10, C = 12, y = v * C, row = Math.floor(y), fy = y - row, x = u * N + (row % 2 ? 0.5 : 0), col = Math.floor(x), fx = x - col, id = mod(col, N) + mod(row, C) * 19, t = hash(id, 1, 5), t2 = hash(id, 2, 7);
    const round = 0.34 * (1 - Math.sqrt(Math.max(0, 1 - Math.pow((fx - 0.5) * 2, 2)))), low = fy - round + (noise(u, v, 120, 90, 9) - 0.5) * 0.04, lip = smooth(0.0, 0.06, low), side = smooth(0.01, 0.045, Math.min(fx, 1 - fx)), under = low < 0, g = noise(u, v, 700, 700, 13) - 0.5, a = fbm(u, v, 24, 40, 15, 4);
    let L = 0.90 + (t - 0.5) * 0.32 + (a - 0.5) * 0.22 + g * 0.05; L *= under ? 0.66 : lerp(0.6, 1, Math.min(lip, side)); L += smooth(0.16, 0.05, low) * lip * 0.08; const w = (t2 - 0.5) * 0.2; o.r = L * (1 + w); o.g = L * (1 - w * 0.2); o.b = L * (1 - w); o.m = 0; o.h = under ? 0 : 9 * lip * side + (1 - fy) * 5 + (t - 0.5) * 2; o.s = 0.16; o.c = under ? 0.6 : lerp(0.55, 1, Math.min(lip, side));
  },
  // painted wood: the brush goes up and down (u across, v along)
  wood(u, v, o) {
    const a = fbm(u, v, 220, 7, 3, 4), b = fbm(u, v, 40, 5, 7, 3), g = noise(u, v, 900, 260, 9) - 0.5, drip = smooth(0.7, 0.9, noise(u, v, 90, 3, 11)); const L = 0.97 + (a - 0.5) * 0.18 + (b - 0.5) * 0.10 + g * 0.04 + drip * 0.03; o.r = L; o.g = L; o.b = L * (1 + (b - 0.5) * 0.05); o.m = 0; o.h = (a - 0.5) * 1.7 + g * 0.3; o.s = 0.55; o.c = 1;
  },
  // bare boards: sixteen across two metres
  boards(u, v, o) {
    const N = 16, x = u * N, col = Math.floor(x), fx = x - col, t = hash(mod(col, N), 1, 3), vv = v + t, knotY = hash(mod(col, N), 2, 5), dx = (fx - 0.5) * 12.5, dy = (mod(v - knotY + 0.5, 1) - 0.5) * 200, kd = Math.hypot(dx * 1.5, dy * 0.5), bend = Math.exp(-kd * kd * 0.02) * 0.5, ring = fbm(u + t, vv, 160, 5, 9, 4), knot = smooth(1.7, 1.0, kd);
    const edge = smooth(0.02, 0.07, Math.min(fx, 1 - fx)), g = noise(u, v, 900, 200, 11) - 0.5; let L = 0.88 + (t - 0.5) * 0.24 + (ring - 0.5) * (0.42 + bend) + g * 0.07 - knot * 0.34; L *= lerp(0.42, 1, edge); o.r = L * 1.02; o.g = L; o.b = L * 0.95; o.m = 0; o.h = edge * 7 + (ring - 0.5) * 2.4 - knot * 1; o.s = 0.18; o.c = lerp(0.45, 1, edge);
  },
  // old copper: standing seams each half metre, streaked green
  copper(u, v, o) {
    const N = 4, x = u * N, fx = x - Math.floor(x), seam = smooth(0.030, 0.012, Math.abs(fx - 0.5)), streak = fbm(u, v, 70, 3, 3, 5), a = fbm(u, v, 6, 6, 7, 5), g = noise(u, v, 500, 500, 9) - 0.5, joint = smooth(0.006, 0.0, Math.abs(mod(v * 2 + Math.floor(x) * 0.5, 1) - 0.5)), bare = smooth(0.62, 0.8, fbm(u, v, 20, 4, 13, 5));
    let L = 0.95 + (streak - 0.5) * 0.36 + (a - 0.5) * 0.20 + g * 0.05 + seam * 0.08 - joint * 0.2; o.r = L * (1 + bare * 0.40 - 0.02); o.g = L * (1 - bare * 0.12); o.b = L * (1 - bare * 0.26); o.m = 0; o.h = seam * 22 + (a - 0.5) * 5 - joint * 2; o.s = 0.34; o.c = 1 - joint * 0.3;
  },
  // painted or plain metal
  metal(u, v, o) { const a = fbm(u, v, 12, 12, 3, 5), g = noise(u, v, 700, 700, 5) - 0.5, rub = fbm(u, v, 300, 12, 7, 3); const L = 0.97 + (a - 0.5) * 0.14 + g * 0.05 + (rub - 0.5) * 0.06; o.r = L * (1 + (a - 0.5) * 0.05); o.g = L; o.b = L; o.m = 0; o.h = (a - 0.5) * 1.2 + g * 0.3; o.s = 0.62; o.c = 1; },
  // leaves and petals: only a breath of brushwork
  leaf(u, v, o) { const a = fbm(u, v, 50, 50, 3, 4), g = noise(u, v, 400, 400, 5) - 0.5; const L = 0.98 + (a - 0.5) * 0.28 + g * 0.06; o.r = L; o.g = L * (1 + (a - 0.5) * 0.06); o.b = L * (1 - (a - 0.5) * 0.08); o.m = 0; o.h = (a - 0.5) * 2; o.s = 0.30; o.c = 1; },
  // cloth (awnings, curtains, flags): a fine weave
  cloth(u, v, o) { const w = Math.sin(u * Math.PI * 2 * 400) * Math.sin(v * Math.PI * 2 * 400), a = fbm(u, v, 9, 5, 3, 4), f = fbm(u, v, 60, 6, 7, 3); const L = 0.97 + w * 0.035 + (a - 0.5) * 0.14 + (f - 0.5) * 0.10; o.r = L; o.g = L; o.b = L; o.m = 0; o.h = w * 0.4 + (f - 0.5) * 2; o.s = 0.05; o.c = 1; },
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

fs.mkdirSync(OUT, { recursive: true });
const want = process.argv.slice(2), list = want.length ? want : NAMES;
for (const name of list) {
  const t0 = Date.now(), k = NAMES.indexOf(name), fn = SKIN[name]; if (!fn) { console.log('no sheet called ' + name); process.exitCode = 1; continue; }
  const A = new Uint8Array(S * S * 4), B = new Uint8Array(S * S * 4), H = new Float32Array(S * S), o = { r: 1, g: 1, b: 1, m: 0, h: 0, s: 0, c: 1 }; let sum = [0, 0, 0], lo = 9, hi = -9;
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    fn((x + 0.5) / S, (y + 0.5) / S, o); const i = y * S + x, q = i * 4; H[i] = o.h; sum[0] += o.r; sum[1] += o.g; sum[2] += o.b; const l = o.g; if (l < lo) lo = l; if (l > hi) hi = l;
    A[q] = clamp(o.r * 0.5) * 255 + 0.5; A[q + 1] = clamp(o.g * 0.5) * 255 + 0.5; A[q + 2] = clamp(o.b * 0.5) * 255 + 0.5; A[q + 3] = clamp(o.m) * 255 + 0.5; B[q + 2] = clamp(o.c) * 255 + 0.5; B[q + 3] = clamp(o.s) * 255 + 0.5;
  }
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
