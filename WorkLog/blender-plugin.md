# Blender plugin for Together items

## What was asked
Valerie, 2026-12-15: a Blender plugin to make "Together"-specific items, so "anyone can build for example their own
TV screen and drop it in, and the game knows which part is the screen thanks to the pipeline".

Brief: add-on (Blender 4.2+/5.x) with a Together sidebar panel (name, category, placement, front, part marks:
screen, seat, light, mirror, opening part, surface/inside, grip, picture, recolourable), visible removable marks,
a check button with fixes, one-file export, templates (TV, chair, lamp), send to the game's Items folder.
Game side: runtime GLB loading from an Items folder beside the game, marks become real features, build mode
catalogue, placing/saving/recolouring, collision, sent to guests by hash in pieces, stand-in until arrived,
received files treated as untrusted. Silent test test_items.sh (-tg-itemstest).

## Decided
- Add-on source in `Tools_src/blender_addon/together_items/` (an extension: blender_manifest.toml, 4.2+, plus bl_info so
  "Install from disk" works too); the built zip and GUIDE.md beside it. Tools_src is copied into the game's Tools folder
  by the build, so everyone who has the game has the add-on. Headless test script: `Art/items_addon_test/`.
- One file per item: a .glb (self-contained). Item facts travel as JSON in the glTF scene extras, key "together"
  (Blender's exporter writes scene custom properties as scene extras when export_extras is on: checked in
  Blender 5.1's io_scene_gltf2/blender/exp/gather.py).
- Marks follow the catalogue's own conventions so the game's existing code picks them up: screen faces get a material
  the game names `tv_screen`, mirror faces `mirror`, picture faces `photo_slot`, lamp faces `lamp_*`; moving parts are
  `<slug>__<part>` with origin on the hinge plus `<slug>__<part>__open` empty (as cat_kit.py writes); spaces
  `<slug>__in_<name>__lo/__hi`; points `<slug>__at_seat`, `__at_grip`, `__at_light`.
  In Blender, part marks are custom properties on objects (tg_role...) and point/space marks are empties the user can
  move and scale; face marks are materials. A viewport overlay labels every mark.
- Export always works on copies (modifiers applied, transforms baked), turns the item so its front is -Y (catalogue
  convention), and puts the origin at the bottom centre. The user's scene is never changed by exporting.
- Game: ids are `item:<first 40 hex digits of SHA-256 of the file>` (+ `@colour`, `#photo=` as usual). Files only ever stored under
  their hash; names inside files are shown as text only. Items folder beside the game (`Items/`), received ones cached
  in persistentDataPath/items. Loaded with UniGLTF (ImporterContext, invertAxis X so Blender's -Y front comes in as +z
  like the catalogue), materials rebuilt with the game's Together/Painted shader.
- Limits on any file (own or received): 24 MB, 150 000 triangles, 32 images each at most 4096 px, no external or data
  URIs, no required extensions except a known harmless few, 2000 nodes. Files are checked before UniGLTF sees them.
- Transfer: envelopes (NetGame.Phone.cs already splits them into pieces). Whoever lacks an item asks ("item.want");
  whoever has it answers ("item.file", bytes); the receiver checks the hash matches before keeping it. A thing whose
  file is missing stands as a soft rounded crate of its size (from the house state) until it arrives, then becomes
  itself in place.
- One copy of the game at a time (WorkLog README rule) wins over a two-copy guest test: the guest's receiving path is
  tested in one copy (request, reply, hash check, cache, stand-in becoming the real thing) through the same handlers.
- Not sold in the shops/Home store; free to place (Wares.PriceOf is 0 for them).

## Done
- Log created.
- Add-on written (not yet run, not committed): `Tools_src/blender_addon/together_items/` — blender_manifest.toml,
  __init__.py, props.py, common.py, marks.py, check.py, export.py, templates.py (tv, chair, lamp, mirror, cabinet,
  frame), overlay.py, ui.py. Export uses the glTF exporter's `collection=` mode so the file's scene extras are the temp
  collection's custom props (key "together_item", JSON) and none of the user's scene settings/folders leak.
- Headless test script written (not yet run): `Art/items_addon_test/test_addon.py`.
- No C# written yet; no shared files touched.

- 2026-12-15 (second session): add-on test run headless: 85 ok, 0 wrong (fixed: templates now stand at the origin;
  marking faces of an object with no material no longer marked every face). Zip built with
  `blender --command extension build` -> `Tools_src/blender_addon/together_items-1.0.0.zip`; installed into a
  throwaway profile (BLENDER_USER_RESOURCES = temp dir, deleted after) and it registers as
  bl_ext.user_default.together_items with its prefs, template operator and three panels. GUIDE.md written.
  Coordinator commits; I don't.

- Game side written (third session, not yet compiled): Items/GlbCheck.cs, UserItems.cs, ItemShare.cs,
  BuildMode.Items.cs, ItemsTest.cs; test_items.sh (host + guest over a local relay, port 47971, real add-on files).
  Shared hooks (one or two lines each): HouseLayout.Spawn (item: ids, label), BuildMode.cs (MergeUserItems +
  "Add your own…" button in FillTabs, Thumb() in tiles/swatch, Hangs* read the file's placement), BuildMode.Drawer.cs
  (Thumb()), Seats.cs (CanSitOn, '__at_seat' in OnPlaced), Glow.cs (AttachLight, Key finds Placed late), Hands.cs
  (grip from '__at_grip'), Property.cs (a guest may place made things in their own rooms, free).
- Decided: guests who own rooms may place things they made (the host then fetches the file from them).

- Compiled into Build_blender (Quick build OK, no errors). test_items.sh: host 69 ok / 0 wrong, guest 6 ok / 0 wrong,
  summary all ok (real guest over a local relay: cabinet sent in 6 pieces, lamp in 4; the guest's own file fetched
  by the host). Two test fixes on the way: the guest records stand-ins as they appear (files arrived before the
  test looked); without graphics a shader has no properties, so the photo check proves the slot was taken, not the
  picture. GUIDE updated for the "Add your own…" button.

## Half done right now
Nothing. Waiting for the coordinator to read and commit.

## Left to do
- Valerie to look at it in the real game (with graphics): see "Not tested".

## Not tested / known wrong
- The add-on's panels were never drawn (background Blender has no UI); every operator was run.
- With graphics only, never run: thumbnails in the drawer, mirror reflecting, the photo actually showing in the frame,
  how the things look (Painted shader, textures), the drawer refreshing while open.
- A guest placing their own made thing in their own rooms (Property.cs change) is not run in a test.
- Grip mark ('__at_grip') has no template and no game test.
- Ids use 40 hex characters (160 bits) of SHA-256 (changed before release; no longer a weakness): someone could deliberately make two files with the same id (a
  birthday attack on 96 bits is costly but possible); harm is only that the wrong one of their own two models shows.
