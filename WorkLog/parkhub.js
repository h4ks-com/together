const fs = require('fs'), f = 'Game/Assets/Scripts/Phone/PhoneHub.cs';
let s = fs.readFileSync(f, 'utf8');
for (const [a, b] of [[/^\s*AppsStart\(\);.*\r?\n/m, ''], ['ServeCached(req) ?? await AskHost(req);', 'await AskHost(req);'],
  [/^\s*case "appnote": case "appschanged".*\r?\n/m, ''], [/^\s*if \(req\.Path\.StartsWith\("\/appicon\/"\)\).*\r?\n/m, '']]) {
  const t = s.replace(a, b); if (t === s) { console.log('MISS', a); process.exit(1) } s = t }
fs.writeFileSync(f, s);
