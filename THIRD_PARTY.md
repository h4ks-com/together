# Third-party parts

## In this repository

| What | Where | Licence |
|---|---|---|
| Universal Animation Library by Quaternius | `Game/Assets/Art/Animations/` | CC0 1.0 (see the licence file beside it) |
| Fredoka font | `Game/Assets/Resources/Fredoka.ttf` | SIL Open Font License 1.1 |
| Oswald font | `Game/Assets/Resources/Oswald.ttf` | SIL Open Font License 1.1 |
| Letters on shop signs, umbrellas and wishes: Abril Fatface, Caprasimo, Carter One, DM Serif Display, Fugaz One, Holtwood One SC, Poppins, Righteous, Yesteryear | drawn from their outlines: `Game/Assets/Resources/World/letters.bytes`, `World/sky/*.png`; license texts in `World/letters-licenses.txt` | SIL Open Font License 1.1 |
| Letters on shop signs: Fontdiner Swanky | the same files | Apache License 2.0 |
| LiteNetLib | `Game/Assets/Plugins/LiteNetLib.dll` | MIT |

## Fetched when building (not in this repository)

| What | How it arrives | Licence |
|---|---|---|
| UnityWebBrowser (CEF) | Unity package manager, VoltUPR registry | MIT (Chromium Embedded Framework: BSD) |
| ffmpeg 9.1 essentials build (gyan.dev) | `tools/fetch_helpers.sh` | GPL v3 (its licence ships beside `ffmpeg.exe`) |
| Node.js | `tools/fetch_helpers.sh` | MIT |
| yt-cast-receiver | `tools/fetch_helpers.sh` (npm) | MIT |
| whisper.cpp and the `ggml-base` model | `tools/fetch_helpers.sh` | MIT |
| Unity packages (URP, Input System, UniVRM and others) | Unity package manager | their own licences |

The built game ships ffmpeg, Node, the YouTube receiver and whisper.cpp in `Build/Tools` and
`Build/Accessibility`. ffmpeg's and Node's licence files are copied with them.

## Catalogue models

Some build-catalogue models come from [Poly Haven](https://polyhaven.com) and are CC0 (public domain). Which ones,
and who made each, is listed in `Art/catalogue_gen/cc0_items.json` and in each item's `source` in
`Game/Assets/Art/Catalogue/catalogue.json`. No credit is required; it is given with thanks.

## Recorded water

The sounds of water in `Game/Assets/Resources/Sounds/Water` are cut from recordings on [Freesound](https://freesound.org)
that their makers gave away under CC0 (public domain): 337614 "Murmuring Stream" (brook), 321886 "Waterfall" (fall),
376805 "Waves Up Close 3" (surf), 523392 "Lake waves" (lap), 426893 "River sounds" (wash). No credit is required; it is
given with thanks.
