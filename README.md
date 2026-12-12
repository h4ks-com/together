# Together

A multiplayer apartment hangout for up to four players. This file covers the two things you need to play with
friends: getting the relay online, and connecting the game to it.

## What is where

| Folder | What it is |
|---|---|
| `Build/Together.exe` | The game. Send the whole `Build` folder to friends. |
| `Relay/publish-linux/` | The relay, ready to copy to a Linux server (one file, nothing to install). Made by the relay command under *Rebuilding*; not in git. |
| `Relay/` | The relay's source. |
| `Game/` | The Unity project. |
| `Art/blender/` | The Blender scripts that build the apartment. |
| `Art/catalogue_gen/` | The Blender scripts that model the build-mode catalogue. |
| `tools/` | Helper scripts (fetching the bundled programs, drawing the floor plans). |

## Starting from a clone

The repository keeps the source, the Unity project and the art. Large files (models, textures, baked lightmaps) are
in Git LFS, so install it before cloning (`git lfs install`). Built games and the third-party programs the game ships
with are not in git.

1. Install Unity **6000.3.29f1** (with Windows, and Mac if you build for it), Blender 5.1 if you change the art, and
   the .NET 8 SDK for the relay.
2. Fetch the bundled programs (ffmpeg, Node and the YouTube receiver's packages, whisper.cpp and its model):
   `./tools/fetch_helpers.sh` from Git Bash.
3. Open `Game/` in Unity once so it imports everything (this takes a while the first time), or go straight to
   `./run_unity.sh TogetherNet.InstallAndBuild`, which builds the game into `Build/`.

Built games are best handed out as GitHub releases rather than committed.

## Put the relay online (Linux VPS)

The relay is one program that listens on one UDP port. Players never connect to each other, only to it, so nobody
needs port forwarding.

You need: a Linux server (x64) you can SSH into, and its public IP address.

**1. Pick a key.** Any password-like string. Everyone who plays types the same one into the game.

**2. Copy the relay to the server.** From this folder on your PC:

```
scp -r Relay/publish-linux  you@YOUR.SERVER.IP:/tmp/together-relay
```

**3. On the server, install it as a service** (so it starts on boot and restarts if it stops):

```
sudo mkdir -p /opt/together-relay
sudo cp /tmp/together-relay/together-relay /opt/together-relay/
sudo chmod +x /opt/together-relay/together-relay
echo "TOGETHER_KEY=your-key-here" | sudo tee /etc/together-relay.env
sudo cp /tmp/together-relay/together-relay.service /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable --now together-relay
```

**4. Open the port.** UDP 7777, in both places that can block it:

```
sudo ufw allow 7777/udp
```

and in your VPS provider's own firewall or security group, if it has one (allow inbound UDP 7777).

**5. Check it is running:**

```
sudo systemctl status together-relay
journalctl -u together-relay -f
```

You should see `Together relay listening on UDP 7777`. When someone hosts, a line like `Room ABC123 opened by ...`
appears.

### Just trying it first

To run it by hand without installing anything (stops when you close the terminal):

```
/tmp/together-relay/together-relay --key your-key-here
```

### Settings

| Flag | Environment variable | Default | Meaning |
|---|---|---|---|
| `--key` | `TOGETHER_KEY` | (required) | The shared key. |
| `--port` | `TOGETHER_PORT` | `7777` | UDP port. If you change it, change the firewall rule and the game's port too. |
| `--max-rooms` | `TOGETHER_MAX_ROOMS` | `64` | Rooms allowed at once. |

To change the port with the service, edit `ExecStart` in `/etc/systemd/system/together-relay.service`, then
`sudo systemctl daemon-reload && sudo systemctl restart together-relay`.

### Docker, if you prefer

From this folder on a machine with Docker:

```
docker build -f Relay/Dockerfile -t together-relay .
docker run -d --restart unless-stopped -p 7777:7777/udp -e TOGETHER_KEY=your-key-here together-relay
```

### On your own PC, for testing

```
dotnet Relay\bin\Release\net8.0\together-relay.dll --key anything
```

Then use the address `127.0.0.1` in the game.

## Connect the game

1. Run `Build/Together.exe` and press **Tab**.
2. Fill in **Relay address** (your server's IP), **Relay port** (7777) and **Relay key**. These are remembered.
3. One person presses **Host a room** and reads out the six-character invite code shown.
4. Everyone else types the code into **Invite code** and presses **Join with this code**.

Up to four people per room, the host included.

### If it won't connect

| The game says | Likely cause |
|---|---|
| Couldn't reach the relay | Wrong address or port, the relay isn't running, or UDP 7777 is blocked by a firewall. |
| The relay key doesn't match | The key typed in the game differs from `TOGETHER_KEY` on the server. |
| No room has that invite code | Typo, or the host has left (the room closes when the host leaves). |
| That room is full | Four players are already in it. |
| This game version doesn't match the relay | The relay on the server is older or newer than the game; copy the new one over. |

## Controls

| Key | Does |
|---|---|
| W A S D, mouse | Move and look. Shift moves faster. |
| Esc | Menu (resume, invite code, leave, name, avatar, relay, accessibility, settings). |
| E | Use what you are looking at: prop a door open (or let it shut again), sit (sofa, bed, bench, chairs, stools; E again to stand), wear a jacket. |
| L | Host only: lock or unlock the door you are looking at (locking shuts it). |
| G | Hang your jacket back up. |
| V (hold) | Talk. Or set the microphone to "Open" in Settings. |
| Enter | Type a line; Enter again to send it. |
| F1 to F4 | Time of day: day, dusk, night, eerie (host only when in a room). |

Doors: walk into an unlocked door and it swings away from you (the terrace door slides) and shuts behind you once nobody is at it; E props one open so it stays, E again lets it shut. Locked doors stay shut, and secret doors only answer to their hidden spot. Everyone in the room sees them the same way.
The front door and the basement's locked door start locked; the host can unlock them with L.

The house has four storeys (basement, downstairs, upstairs, attic) joined by one staircase. Its layout is
`Art/blender/house_plan.json`; `Art/blender/plans/house_plans.svg` is a drawing of it
(`node Art/blender/tools/draw_plans.js` redraws it). To rebuild after changing the plan:
`blender -b Art/blender/apartment.blend -P Art/blender/h01_house.py -- --export`, then `./run_unity.sh TogetherBuild.Batch`.

### Your avatar

Put `.vrm` files in an `Avatars` folder next to `Together.exe` and pick one in the session panel, or type a file's
full path there. Other players receive it automatically.

## Accessibility (each player's own)

Everything here runs on your own computer, for you. Nobody else needs it switched on.

Open it from the session panel (Tab), under **Accessibility…**, and press **Save accessibility settings**.

- **Show what others say as text.** Your game listens to the other players' voices as they arrive, turns them into
  text on your PC and floats the words beside each person. Speech recognition (Whisper) ships with the game in
  `Build/Accessibility/whisper`; the game starts it by itself the first time it's needed. It understands most
  languages.
- **Speak what I type, as my voice.** When you type a line (Enter), your game turns it into speech and sends it as
  your voice, so everyone hears it from your avatar. The words also go out as text, so everyone sees them too.

### Setting up Chatterbox for "speak what I type"

Chatterbox is a free, local text-to-speech model. It isn't bundled; run it yourself alongside the game.

**On this PC:** double-click `Chatterbox\start-chatterbox.bat` and leave its window open. It runs
`Chatterbox\chatterbox_server.py` with the Chatterbox install in `C:\AI\Chatterbox`, on port 8004, speaking in the
same voice as the PersonalNews project (its `hamnet-reference.wav` clip, liveliness 0.75). To use another voice,
change the `--voice` path in the .bat to any 10 to 30 second clip of clear speech, or type a clip's name from that
folder into the game's **Voice** field.

**On another PC**, any server with the same kind of endpoint works:

1. Install a Chatterbox server that offers the OpenAI-style speech endpoint (`POST /v1/audio/speech`), for example
   *Chatterbox-TTS-Server* from GitHub. Follow its own install steps. An NVIDIA graphics card makes it much faster.
2. Start it. Note the address it listens on.
3. In the game, pick **Chatterbox**, and set **Speech address** to that server's speech endpoint
   (the default is `http://127.0.0.1:8004/v1/audio/speech`). Put a voice name in **Voice** if your server uses one.

**Drama 3** (Fish Audio's acting voice model) is the other local choice: double-click `Drama3\start-drama3.bat`,
pick **Drama 3** in the game, and choose your recording. It acts out tags typed into a line (`[laughs]`, `[sighs]`,
`[whispers]`). It is much heavier than Chatterbox (a 20 GB model, slower than real time on a 16 GB card): see
`Drama3\README.md` for setup and `Drama3\bench\results.md` for how it measures on this PC.

The game asks for WAV audio. Any other service with the same kind of endpoint works through **Other** (address,
model, voice, key), and **OpenAI** works with your OpenAI key.

## The TV and the radios

**Cast to the TV** (it's in the basement cinema). Each player's game shows up on that player's own home network:

- **YouTube app** (phone, or YouTube in Chrome/Edge): tap Cast and pick *Together TV (your name)*. The video plays in
  YouTube's own player on the TV, and your phone is the remote. Sound gets quieter the further you are from the TV.
- **DLNA / "Cast to device"**: Windows' *Cast to device* on a video file, VLC, BubbleUPnP and many other apps. Videos,
  music and photos play on the TV with sound coming from it.
- In a room, everyone sees and hears the same thing. YouTube: every game plays the video itself and keeps to the
  caster's position. DLNA: the caster's game streams it to everyone through the relay (about 2.5 Mbit/s per player).
- The first time, Windows asks whether to let Together on your network: allow it on private networks, or your phone
  won't find the TV.

**Radios** are in the kitchen, the living room (on the bookcase), her bedroom and the attic. Look at one and press
**E** to go to the next station (after the last one it turns off). The host keeps the list of stations in
**Menu → Radio stations** (name and stream address; .m3u and .pls links work). Everyone hears the same station.

Helpers that ship with the game, in `Build/Tools`: ffmpeg (plays the casts and radio streams), Node and the YouTube
cast helper (yt-cast-receiver, MIT; its network part, peer-dial, is free for non-commercial use only).

## Build mode (rearranging the house)

The host (or anyone playing alone) presses **B**. The view lifts up over the house, one floor at a time; everything
above the floor you're on is hidden.

| Do this | How |
|---|---|
| Place something new | Pick a category and a thing in the panel at the bottom, move the mouse, click to set it down (it stays on the mouse so you can place more; right-click or Esc to stop) |
| Move something already there | Click it to pick it up, click again to set it down |
| Turn it | Q / E (45°), with Shift for 15° |
| Grid snapping on/off | G |
| Remove / copy | Point at it: Delete removes, C copies |
| Undo / redo | Ctrl+Z / Ctrl+Y |
| Other floors | Page Up / Page Down |
| Look around | Right-drag turns, middle-drag or W A S D moves, wheel zooms |
| Leave | B or Esc |

Pictures, mirrors, clocks and wall shelves hang on walls when you point at a wall. The box round the thing is green
where it fits and red where it doesn't. Everyone in the room sees the changes, and the host's house is saved on their
computer for next time.

## Mac

`Build_Mac` has two versions: *Mac with Apple chip (M1 and later)* and *Mac with Intel chip*. Read `READ ME FIRST.txt`
in each: run `xattr -cr Together.app` and `codesign --force --deep -s - Together.app` once in Terminal, and
`brew install ffmpeg node whisper-cpp` for the TV, radios, YouTube casting and captions.

## Rebuilding

- Relay for Linux: `dotnet publish Relay/Together.Relay.csproj -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o Relay/publish-linux`
- Relay self-check: `dotnet Relay/bin/Release/net8.0/together-relay.dll --selftest`
- Game (code only, keeps the baked lighting): `./run_unity.sh TogetherNet.InstallAndBuild`
- Game (everything, re-bakes lighting on the CPU, about 40 minutes): `./run_unity.sh TogetherBuild.Batch`
- Multiplayer check with three local copies of the game: `./test_multiplayer.sh`
