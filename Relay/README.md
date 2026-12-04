# Together relay

A small UDP relay for Together. The host opens a room and gets a six-character invite code; up to three
friends join with that code. Nobody needs port forwarding: every player connects out to the relay.

The relay only forwards packets between the players of a room. It never reads or stores game data.

## Settings

| Flag | Environment variable | Default | Meaning |
|---|---|---|---|
| `--key` | `TOGETHER_KEY` | (required) | Shared secret. Players type the same key into the game's relay settings. |
| `--port` | `TOGETHER_PORT` | `7777` | UDP port to listen on. |
| `--max-rooms` | `TOGETHER_MAX_ROOMS` | `64` | How many rooms may be open at once. |

In the game, everyone enters the same three things: the relay's address, its port and the key.

## Run it on a VPS (Linux)

Build a self-contained binary on any machine with the .NET 8 SDK:

```
dotnet publish Relay/Together.Relay.csproj -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o publish
```

Copy `publish/` to `/opt/together-relay` on the server, then:

```
echo "TOGETHER_KEY=your-secret" | sudo tee /etc/together-relay.env
sudo cp together-relay.service /etc/systemd/system/
sudo systemctl enable --now together-relay
sudo ufw allow 7777/udp        # or open UDP 7777 in your provider's firewall
journalctl -u together-relay -f
```

Or with Docker, from the repository root:

```
docker build -f Relay/Dockerfile -t together-relay .
docker run -d --restart unless-stopped -p 7777:7777/udp -e TOGETHER_KEY=your-secret together-relay
```

## Check it works

`together-relay --selftest` starts a relay with one host and several guests inside one process and checks
every route (invite codes, wrong key, full room, forwarding, leaving).
