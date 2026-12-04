// Stand-in for a Chatterbox server in tests: answers /v1/audio/speech with a fixed WAV and logs what it was asked.
const http = require('http'), fs = require('fs');
const wav = fs.readFileSync(process.argv[2]);
http.createServer((req, res) => {
  let body = '';
  req.on('data', d => body += d);
  req.on('end', () => {
    console.log('asked:', req.method, req.url, body);
    res.writeHead(200, { 'Content-Type': 'audio/wav' });
    res.end(wav);
  });
}).listen(Number(process.argv[3]), '127.0.0.1', () => console.log('mock tts listening'));
