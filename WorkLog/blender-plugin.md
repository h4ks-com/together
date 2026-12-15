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
- Game: ids are `item:<24 hex of SHA-1 of the file>` (+ `@colour`, `#photo=` as usual). Files only ever stored under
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

## Half done right now
Stopped on the coordinator's word (usage limit). Next step: run
`"C:/Program Files/Blender Foundation/Blender 5.1/blender.exe" --background --factory-startup --python Art/items_addon_test/test_addon.py -- Art/items_addon_test/out`
and fix what it finds; then `blender --command extension build --source-dir Tools_src/blender_addon/together_items --output-dir Tools_src/blender_addon`; write GUIDE.md; commit the add-on.

## Left to do
- Game side (Game/Assets/Scripts/Items): GLB checker (limits above), UniGLTF load (ImporterContext, Axes.X, materials
  rebuilt as Together/Painted named by role: tv_screen, mirror, photo_slot, lamp_*), item library (Items folder beside
  the game + persistentDataPath/items cache, polled), stand-in crate, thumbnails rendered in game, envelopes
  item.want/item.file, BuildMode.Items.cs partial (catalogue entries, thumbs).
- Small shared hooks planned: HouseLayout.Spawn (item: ids -> UserItems.Make, label), BuildMode thumbnails
  (Resources.Load -> ThumbOf in Drawer/Swatch), HangsOnWalls/HangsFromCeiling(+Id), Seats.CanSitOn + "__at_seat" in
  OnPlaced, Glow: public attach with a custom light, Hands.Take: grip from "__at_grip".
- ItemsTest.cs (-tg-itemstest) + test_items.sh; guest path tested in one copy.

## Not tested / known wrong
Nothing run yet: the add-on has never been loaded in Blender.
