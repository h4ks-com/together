// Draws house_plan.json as one SVG with the four storeys side by side (2 x 2).
// Run: node tools/draw_plans.js   ->  plans/house_plans.svg
const fs = require('fs');
const path = require('path');
const here = path.join(__dirname, '..');
const plan = JSON.parse(fs.readFileSync(path.join(here, 'house_plan.json'), 'utf8'));

const S = 26;                     // pixels per metre
const [FW, FH] = plan.footprint;
const PAD = 70, GAP = 60;
const cellW = FW * S + PAD * 2, cellH = (FH + 4) * S + PAD * 2;
const W = cellW * 2 + GAP, H = cellH * 2 + GAP + 40;

const fill = {
  hall: '#F6E6D6', attic: '#EBDCCB', outdoor: '#D9E8CF', locked: '#B9A7AE', default: '#FBEFE6',
};
const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;');

function storeySvg(st, ox, oy) {
  const X = x => ox + PAD + x * S;
  const Y = y => oy + PAD + (FH - y) * S;     // north up
  let o = `<text x="${ox + PAD}" y="${oy + 40}" font-size="26" font-weight="700" fill="#7A3B57">${esc(st.name)}</text>`;
  o += `<text x="${ox + PAD + 220}" y="${oy + 40}" font-size="15" fill="#9A7383">floor at ${st.z >= 0 ? '+' : ''}${st.z} m</text>`;
  // rooms
  const rooms = {};
  for (const r of st.rooms) {
    rooms[r.id] = r;
    const [x0, y0, x1, y1] = r.rect;
    const f = fill[r.kind] || fill.default;
    o += `<rect x="${X(x0)}" y="${Y(y1)}" width="${(x1 - x0) * S}" height="${(y1 - y0) * S}" fill="${f}" stroke="#6E4A5A" stroke-width="3"/>`;
  }
  // stair (not on the roof terrace level's outdoor part)
  const [sx0, sy0, sx1, sy1] = plan.stair.rect;
  o += `<rect x="${X(sx0)}" y="${Y(sy1)}" width="${(sx1 - sx0) * S}" height="${(sy1 - sy0) * S}" fill="#E9D3BE" stroke="#6E4A5A" stroke-width="3"/>`;
  const yf = sy0 + plan.stair.foyer, run = (plan.stair.risers / 2 - 1) * plan.stair.tread;
  for (let i = 0; i <= plan.stair.risers / 2 - 1; i++) {
    const y = yf + i * plan.stair.tread;
    o += `<line x1="${X(sx0 + 0.08)}" y1="${Y(y)}" x2="${X(sx1 - 0.08)}" y2="${Y(y)}" stroke="#A57F66" stroke-width="1.2"/>`;
  }
  o += `<line x1="${X((sx0 + sx1) / 2)}" y1="${Y(yf)}" x2="${X((sx0 + sx1) / 2)}" y2="${Y(yf + run)}" stroke="#6E4A5A" stroke-width="4"/>`;
  o += `<text x="${X((sx0 + sx1) / 2)}" y="${Y(sy0 + 0.9)}" font-size="13" text-anchor="middle" fill="#6E4A5A">stairs</text>`;
  // openings
  const mark = (r, side, at, w, colour, dash) => {
    const [x0, y0, x1, y1] = r.rect;
    let a, b;
    if (side === 'N' || side === 'S') {
      const y = side === 'N' ? y1 : y0;
      a = [X(at - w / 2), Y(y)]; b = [X(at + w / 2), Y(y)];
    } else {
      const x = side === 'E' ? x1 : x0;
      a = [X(x), Y(at - w / 2)]; b = [X(x), Y(at + w / 2)];
    }
    return `<line x1="${a[0]}" y1="${a[1]}" x2="${b[0]}" y2="${b[1]}" stroke="${colour}" stroke-width="7" ${dash ? 'stroke-dasharray="5 4"' : ''}/>`;
  };
  const sideOf = (A, B) => {
    if (Math.abs(A[2] - B[0]) < 1e-6) return 'E';
    if (Math.abs(A[0] - B[2]) < 1e-6) return 'W';
    if (Math.abs(A[3] - B[1]) < 1e-6) return 'N';
    if (Math.abs(A[1] - B[3]) < 1e-6) return 'S';
    return null;
  };
  for (const c of st.connections || []) {
    const A = rooms[c.a];
    const Brect = c.b === 'STAIR' ? plan.stair.rect : c.b === 'OUT' ? null : rooms[c.b].rect;
    const side = c.side || sideOf(A.rect, Brect);
    const colour = c.kind === 'open' ? '#FBEFE6' : c.kind === 'arch' ? '#F2B8C6' : '#C2185B';
    o += mark(A, side, c.at, c.w, colour, false);
    if (c.name && (c.name.includes('Locked') || c.name.includes('Front'))) {
      const [x0, y0, x1, y1] = A.rect;
      const p = side === 'S' ? [X(c.at), Y(y0) + 16] : side === 'N' ? [X(c.at), Y(y1) - 8] : side === 'W' ? [X(x0) + 22, Y(c.at) + 4] : [X(x1) - 22, Y(c.at) + 4];
      o += `<text x="${p[0]}" y="${p[1]}" font-size="12" text-anchor="middle" fill="#C2185B">locked</text>`;
    }
  }
  for (const w of st.windows || []) o += mark(rooms[w.room], w.side, w.at, w.w, '#7EC8E3', false);
  // names
  for (const r of st.rooms) {
    const [x0, y0, x1, y1] = r.rect;
    if (r.kind === 'hall' && (x1 - x0) < 3) continue;
    const cx = X((x0 + x1) / 2), cy = Y((y0 + y1) / 2);
    const big = (x1 - x0) * (y1 - y0) > 30;
    o += `<text x="${cx}" y="${cy}" font-size="${big ? 17 : 14}" text-anchor="middle" fill="#4A2B3A" font-weight="600">${esc(r.name)}</text>`;
    o += `<text x="${cx}" y="${cy + 18}" font-size="12" text-anchor="middle" fill="#8A6A78">${(x1 - x0)} × ${(y1 - y0)} m</text>`;
  }
  if (st.id === 'G') {
    o += `<rect x="${X(13)}" y="${Y(22.83)}" width="${13 * S}" height="${1.83 * S}" fill="#E2C9A8" stroke="#6E4A5A" stroke-width="1.5"/>`;
    o += `<text x="${X(19.5)}" y="${Y(21.9)}" font-size="13" text-anchor="middle" fill="#4A2B3A">terrace (outside)</text>`;
    o += `<text x="${X(13)}" y="${Y(-1.2)}" font-size="13" text-anchor="middle" fill="#4A2B3A">front door ↓ garden</text>`;
  }
  if (st.id === 'A') {
    o += `<text x="${X(8)}" y="${Y(2.2)}" font-size="12" text-anchor="middle" fill="#8A6A78">sloped ceilings, roof windows</text>`;
    for (const x of st.roofWindows || []) for (const y of [1.4, 19.6])
      o += `<rect x="${X(x - 0.5)}" y="${Y(y + 0.7)}" width="${S}" height="${1.4 * S}" fill="#7EC8E3" opacity="0.7"/>`;
  }
  o += `<text x="${X(FW / 2)}" y="${Y(FH) - 12}" font-size="12" text-anchor="middle" fill="#9A7383">north</text>`;
  return o;
}

let body = `<rect width="${W}" height="${H}" fill="#FFF8F3"/>`;
const order = ['A', 'U', 'G', 'B'];       // top storey first
order.forEach((id, i) => {
  const st = plan.storeys.find(s => s.id === id);
  body += storeySvg(st, (i % 2) * (cellW + GAP), Math.floor(i / 2) * (cellH + GAP));
});
const ly = H - 22;
body += `<line x1="70" y1="${ly}" x2="100" y2="${ly}" stroke="#C2185B" stroke-width="7"/><text x="108" y="${ly + 5}" font-size="14" fill="#4A2B3A">door</text>`;
body += `<line x1="170" y1="${ly}" x2="200" y2="${ly}" stroke="#F2B8C6" stroke-width="7"/><text x="208" y="${ly + 5}" font-size="14" fill="#4A2B3A">archway</text>`;
body += `<line x1="290" y1="${ly}" x2="320" y2="${ly}" stroke="#7EC8E3" stroke-width="7"/><text x="328" y="${ly + 5}" font-size="14" fill="#4A2B3A">window</text>`;
const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${H}" font-family="Segoe UI, sans-serif">${body}</svg>`;
fs.mkdirSync(path.join(here, 'plans'), { recursive: true });
fs.writeFileSync(path.join(here, 'plans', 'house_plans.svg'), svg);
console.log('wrote plans/house_plans.svg', W, 'x', H);
