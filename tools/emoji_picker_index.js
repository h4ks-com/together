// Writes Game/Assets/Resources/Emoji/emoji_picker.txt: what the chat's emoji picker shows, in its order, with the words it
// is found by. One a line, tab between: code points, category, name, short names, other words, its five skin tones.
//   usage: node tools/emoji_picker_index.js <emoji.json> <emoji-en-US.json>
//   emoji.json: npm emoji-datasource-google 16.0.0 (the one the sheet is from); emoji-en-US.json: npm emojilib 4.0.2, dist/
const fs = require('fs'), path = require('path');
const all = JSON.parse(fs.readFileSync(process.argv[2], 'utf8')), words = JSON.parse(fs.readFileSync(process.argv[3], 'utf8'));
const cats = ['Smileys & Emotion', 'People & Body', 'Animals & Nature', 'Food & Drink', 'Activities', 'Travel & Places', 'Objects', 'Symbols', 'Flags'];
const str = u => String.fromCodePoint(...u.split('-').map(h => parseInt(h, 16)));
const clean = w => w.toLowerCase().replace(/[\s_]+/g, '_').replace(/[^\p{L}\p{N}_+\-]/gu, '');
const bare = {};
for (const k in words) bare[k.replace(/️/g, '')] = words[k];
const out = [];
for (const e of all.filter(e => e.has_img_google && cats.includes(e.category)).sort((a, b) => a.sort_order - b.sort_order)) {
  const keys = (bare[str(e.unified).replace(/️/g, '')] || []).map(clean).filter(Boolean);
  let name = (keys[0] || e.name || e.short_name).replace(/_/g, ' ').toLowerCase();
  if (e.category === 'Flags' && e.name) name = e.name.toLowerCase().replace(/ flag$/, '').replace(/^/, e.subcategory === 'country-flag' ? 'flag of ' : '');
  const v = e.skin_variations || {};
  const tones = ['1F3FB', '1F3FC', '1F3FD', '1F3FE', '1F3FF'].map(t => v[t] || v[t + '-' + t]).filter(Boolean).map(x => x.unified.toLowerCase());
  out.push([e.unified.toLowerCase(), cats.indexOf(e.category), name, e.short_names.join(' '), [...new Set(keys)].join(' '), tones.length === 5 ? tones.join(' ') : ''].join('\t'));
}
fs.writeFileSync(path.join(__dirname, '..', 'Game/Assets/Resources/Emoji/emoji_picker.txt'), out.join('\n') + '\n');
console.log(out.length, 'emoji,', out.filter(l => l.split('\t')[5]).length, 'with skin tones,', out.filter(l => !l.split('\t')[4]).length, 'without other words');
