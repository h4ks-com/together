// Casts a test video to a Together TV on this network the way a phone app would (SSDP search, then UPnP
// SetAVTransportURI + Play), then reads back its state. Usage: node cast_test.js <video file> [name part]
const dgram = require('dgram'), http = require('http'), fs = require('fs'), os = require('os'), path = require('path');
const file = process.argv[2], want = process.argv[3] || 'Together TV';
const myIp = Object.values(os.networkInterfaces()).flat().find(a => a.family === 'IPv4' && !a.internal).address;

const server = http.createServer((req, res) => {
  const st = fs.statSync(file);
  const m = /bytes=(\d+)-(\d*)/.exec(req.headers.range || '');
  if (m) {
    const a = +m[1], b = m[2] ? +m[2] : st.size - 1;
    res.writeHead(206, { 'Content-Type': 'video/mp4', 'Accept-Ranges': 'bytes', 'Content-Range': `bytes ${a}-${b}/${st.size}`, 'Content-Length': b - a + 1 });
    fs.createReadStream(file, { start: a, end: b }).pipe(res);
  } else {
    res.writeHead(200, { 'Content-Type': 'video/mp4', 'Accept-Ranges': 'bytes', 'Content-Length': st.size });
    fs.createReadStream(file).pipe(res);
  }
  console.log('[test] the TV fetched the video');
}).listen(0, myIp);

function soap(url, service, action, args) {
  const body = `<?xml version="1.0"?><s:Envelope xmlns:s="http://schemas.xmlsoap.org/soap/envelope/" s:encodingStyle="http://schemas.xmlsoap.org/soap/encoding/"><s:Body><u:${action} xmlns:u="urn:schemas-upnp-org:service:${service}:1"><InstanceID>0</InstanceID>${args || ''}</u:${action}></s:Body></s:Envelope>`;
  return new Promise((ok, bad) => {
    const u = new URL(url);
    const r = http.request({ host: u.hostname, port: u.port, path: u.pathname, method: 'POST',
      headers: { 'Content-Type': 'text/xml; charset="utf-8"', SOAPACTION: `"urn:schemas-upnp-org:service:${service}:1#${action}"`, 'Content-Length': Buffer.byteLength(body) } },
      res => { let d = ''; res.on('data', c => d += c); res.on('end', () => ok({ code: res.statusCode, body: d })); });
    r.on('error', bad); r.end(body);
  });
}
const get = url => new Promise((ok, bad) => http.get(url, res => { let d = ''; res.on('data', c => d += c); res.on('end', () => ok(d)); }).on('error', bad));
const sleep = ms => new Promise(r => setTimeout(r, ms));

(async () => {
  const sock = dgram.createSocket('udp4');
  const found = new Set();
  sock.on('message', m => { const loc = /LOCATION:\s*(\S+)/i.exec(m.toString()); if (loc) found.add(loc[1]); });
  await new Promise(r => sock.bind(0, myIp, r));
  const msg = Buffer.from('M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: "ssdp:discover"\r\nMX: 2\r\nST: urn:schemas-upnp-org:device:MediaRenderer:1\r\n\r\n');
  for (let i = 0; i < 3; i++) { sock.send(msg, 1900, '239.255.255.250'); await sleep(800); }
  await sleep(1500);
  sock.close();
  let tv = null;
  for (const loc of found) {
    try { const d = await get(loc); const n = /<friendlyName>(.*?)<\/friendlyName>/.exec(d); console.log('[test] found', n && n[1], 'at', loc); if (n && n[1].includes(want)) tv = loc; } catch (e) {}
  }
  if (!tv) { console.log('[test] FAIL: no TV called', want); process.exit(1); }
  const base = new URL(tv).origin;
  const url = `http://${myIp}:${server.address().port}/test.mp4`;
  const meta = `&lt;DIDL-Lite xmlns="urn:schemas-upnp-org:metadata-1-0/DIDL-Lite/" xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:upnp="urn:schemas-upnp-org:metadata-1-0/upnp/"&gt;&lt;item id="1" parentID="0" restricted="1"&gt;&lt;dc:title&gt;Cast test&lt;/dc:title&gt;&lt;res protocolInfo="http-get:*:video/mp4:*"&gt;${url}&lt;/res&gt;&lt;upnp:class&gt;object.item.videoItem&lt;/upnp:class&gt;&lt;/item&gt;&lt;/DIDL-Lite&gt;`;
  let r = await soap(base + '/AVTransport/control', 'AVTransport', 'SetAVTransportURI', `<CurrentURI>${url}</CurrentURI><CurrentURIMetaData>${meta}</CurrentURIMetaData>`);
  console.log('[test] SetAVTransportURI', r.code);
  r = await soap(base + '/AVTransport/control', 'AVTransport', 'Play', '<Speed>1</Speed>');
  console.log('[test] Play', r.code);
  for (let i = 0; i < (+process.env.POLLS || 4); i++) {
    await sleep(2500);
    const t = await soap(base + '/AVTransport/control', 'AVTransport', 'GetTransportInfo');
    const p = await soap(base + '/AVTransport/control', 'AVTransport', 'GetPositionInfo');
    console.log('[test] state', /<CurrentTransportState>(.*?)</.exec(t.body)?.[1], 'position', /<RelTime>(.*?)</.exec(p.body)?.[1], 'of', /<TrackDuration>(.*?)</.exec(p.body)?.[1]);
  }
  r = await soap(base + '/AVTransport/control', 'AVTransport', 'Stop');
  console.log('[test] Stop', r.code);
  server.close();
  process.exit(0);
})();
