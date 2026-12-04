// Together's YouTube cast receiver. The YouTube app on a phone (or YouTube in Chrome/Edge) sees the game as a TV and
// casts to it. This only relays: what the phone asks for goes to the game as one JSON line per command on stdout,
// and the game reports what its player is doing as JSON lines on stdin (so the phone's progress bar is right).
//
//   node receiver.js "<TV name>" <port>
//
// to the game:   {"ev":"ready"} {"ev":"play","id":"<video id>","pos":12.3} {"ev":"pause"} {"ev":"resume"} {"ev":"stop"}
//                {"ev":"seek","pos":40} {"ev":"volume","level":60,"muted":false} {"ev":"sender","name":"...","connected":true}
// from the game: {"state":"playing"|"paused"|"ended"|"stopped","pos":12.3,"dur":245.1}
import YouTubeCastReceiver, { Player, Constants } from 'yt-cast-receiver';
import readline from 'node:readline';

const name = process.argv[2] || 'Together TV';
const port = parseInt(process.argv[3] || '3000', 10);
const send = o => process.stdout.write(JSON.stringify(o) + '\n');

let position = 0, duration = 0, volume = { level: 60, muted: false };

class GamePlayer extends Player {
  async doPlay(video, pos) { position = pos || 0; duration = 0; send({ ev: 'play', id: video.id, pos: position }); return true; }
  async doPause() { send({ ev: 'pause' }); return true; }
  async doResume() { send({ ev: 'resume' }); return true; }
  async doStop() { send({ ev: 'stop' }); position = 0; return true; }
  async doSeek(pos) { position = pos; send({ ev: 'seek', pos }); return true; }
  async doSetVolume(v) { volume = v; send({ ev: 'volume', level: v.level, muted: v.muted }); return true; }
  async doGetVolume() { return volume; }
  async doGetPosition() { return position; }
  async doGetDuration() { return duration; }
}

const player = new GamePlayer();
const silent = { error() {}, warn() {}, info() {}, debug() {}, setLevel() {} };
const receiver = new YouTubeCastReceiver(player, {
  device: { name, screenName: name, brand: 'Together', model: 'Together TV' },
  dial: { port },
  logger: silent,
});

receiver.on('senderConnect', s => send({ ev: 'sender', name: s?.name || 'someone', connected: true }));
receiver.on('senderDisconnect', s => send({ ev: 'sender', name: s?.name || 'someone', connected: false }));
receiver.on('error', e => send({ ev: 'error', message: String(e && e.message || e) }));

readline.createInterface({ input: process.stdin }).on('line', async line => {
  let m;
  try { m = JSON.parse(line); } catch { return; }
  if (typeof m.pos === 'number') position = m.pos;
  if (typeof m.dur === 'number') duration = m.dur;
  const S = Constants.PLAYER_STATUSES;
  try {
    if (m.state === 'playing') await player.notifyExternalStateChange(S.PLAYING);
    else if (m.state === 'paused') await player.notifyExternalStateChange(S.PAUSED);
    else if (m.state === 'stopped') await player.notifyExternalStateChange(S.STOPPED);
    else if (m.state === 'ended') { if (!(await player.next())) await player.notifyExternalStateChange(S.STOPPED); }
    else if (m.state === 'tick') await player.notifyExternalStateChange();
  } catch (e) { send({ ev: 'error', message: String(e && e.message || e) }); }
});

process.stdin.on('end', async () => { try { await receiver.stop(); } catch {} process.exit(0); });

try {
  await receiver.start();
  send({ ev: 'ready', port });
} catch (e) {
  send({ ev: 'error', message: 'could not start: ' + (e && e.message || e) });
  process.exit(1);
}
