# Supermarket modelling: shared rules (read BRIEF.md first, then this)

The corner shop in Together is becoming a full supermarket. Everything it sells is listed in
`Art\catalogue_gen\goods.py` (read its docstring: id, name, aisle, origin, kind, pack, size, label...). A good with id
`jasmine_rice` is the catalogue item `food_jasmine_rice` (category `food`), already in `items.json` with its
description (`p`), size (longest side in metres, as sold) and triangle budget (`faces`). Shop fittings and new kitchen
things are in `mk_goods.py` (FITTINGS, KITCHEN), also already in items.json.

## Where your work goes

- One script per item: `Art\catalogue_gen\items\<cat>\<item id>.py` (cat is `food`, `street` or `kitchen`).
  If your items share code, put it in a module of your own in `Art\catalogue_gen\` (named in your task) and keep
  each item script to the usual three lines (see `items\food\food_tomato.py`).
- Run each with Blender 5.1 in the background (see BRIEF.md). Success is `[kit] DONE <id>`.
  Output lands in `Art\catalogue\final\<cat>\`.
- Do NOT run `to_unity.py`, Unity, `run_unity.sh`, git, or anything that builds or launches the game. Do not edit
  `cat_kit.py`, `foodkit.py` (except where your task says), `items.json`, `goods.py`, `mk_*.py`, or any file another
  helper owns. Other helpers are working beside you in the same folder at the same time.
- Never run more than one Blender at a time yourself, and never use the GPU (no Cycles GPU, no viewport renders).
- Don't judge your models by rendering pictures and looking at them; the owner reviews them. Work from how the real
  thing is made.

## Printed labels (packaged goods)

Packaged goods carry printed labels in real languages: Chinese (simplified) for origin `china`, Portuguese for
`brazil`, Russian for `russia`, English otherwise. The pictures are made by `labels.py` (the packaging helper writes
it; it uses Python 3.12 with PIL: `C:\Users\Valerie\AppData\Local\Programs\Python\Python312\python.exe`) into
`Art\catalogue_gen\labels\food_<id>.png`. Fonts: `C:\Windows\Fonts\NotoSansSC-VF.ttf` (Chinese),
`arial.ttf` / `arialbd.ttf` (Latin and Cyrillic), `georgia*.ttf`, `segoeui*.ttf`.

The convention every model with a label follows:
- The printed part is its own set of faces with a material named exactly `label_food_<id>` (e.g. `label_food_tofu`),
  UV-mapped onto the picture (0..1 covers the whole picture). Nothing else uses that material.
- In Blender, give that material an Image Texture of the label picture if the file exists (so the catalogue
  thumbnail shows it); if it doesn't exist yet, a plain light colour is fine: the game puts the picture on by name.
- Brand names are made up (goods.py gives them); never a real brand.

## Quality

The bar in BRIEF.md holds: modelled as the real thing is made, bevelled, with the detail where the eye lands
(crimped seals, screw caps with ridges, ring pulls, lids, folds, tears, punnet ribs, stalks, skins, netting).
Food should look good enough to eat at arm's length in a cosy painted game: soft, warm, slightly stylised colours.
Model at real size; front faces -y; standing on z = 0.
