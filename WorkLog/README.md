# Work logs

One file per piece of work. Whoever works on it keeps its log current, so that anyone can carry on from it cold.
Started 2026-12-15.

## Keeping your log
Update `WorkLog/<your piece>.md` after every meaningful step (not only at the end): the session can stop at any moment.
Keep these headings: **What was asked** (Valerie's own words), **Decided** (and why), **Done** (files, commits),
**Half done right now** (exactly where, what the next edit is), **Left to do**, **Not tested / known wrong**.

## Rules for everyone
- Project: Unity 6000.3 URP game in `Game/`, C# in `Game/Assets/Scripts`. Valerie uses they-neutral wording for people; the AI companion is Cappie.
- Several people work in this one folder at once. Edit only your own files. If you must touch a shared file, re-read it
  immediately before, make the smallest edit, and never reformat or revert anything you did not write. Never `git stash`,
  `git checkout`, `git reset` or `git clean`.
- Commit only your own files, by name, after each finished piece, when it compiles:
  `git -c user.email=v.a.pond@outlook.com -c user.name=ValwareIRC commit -m "..." -- <your files>` (git add new ones by name first).
  Never push. Never commit `gametest_out.txt` or `walks_check.txt`.
- Compile and build only into a folder of your own, never into `Build/` (Valerie may be playing it):
  `TG_BUILD_DIR="$(cygpath -w $PWD/Build_<piece>)" ./run_unity.sh TogetherBuild.Quick > /tmp/<piece>.log 2>&1`, then look for
  `error CS` and `Quick build finished OK`. It takes a minute or two and queues behind other Unity runs. If an error is in
  somebody else's file, wait a few minutes and try again; don't fix it. Delete nothing of Valerie's. Delete your own
  `Build_<piece>` only if you made it.
- Never close or touch a running Together.exe you did not start yourself (check its command line).
- Tests are silent: `-batchmode -nographics`, saving off (`HouseLayout.SaveEnabled = false`), their own relay port, as in
  `test_store.sh` with `Game/Assets/Scripts/Cooking/StoreTest.cs`. One copy of the game at a time per person.
- Never take screenshots or renders to judge looks: Valerie does that. Check with numbers and logs.
- No GPU-heavy jobs. Blender: one at a time, `--background --factory-startup`, CPU only.
- Nothing may look primitive or placeholder: proper modelling, the game's own style, no bare cubes, no stock grey UI.
  Catalogue models are made with `Art/catalogue_gen/cat_kit.py` (see `items/`), then `to_unity.py -- <ids>`, then
  `./run_unity.sh TogetherCatalogueBatch.ImportNewer`.
- The host decides; guests ask through envelopes (see `Net/NetGame*.cs`, `Cooking/Wallet.cs`, `Cooking/Flatpack.cs`).
- Words on screen and hearing reach only as far as sound does (`Media/Hearing.cs`).
- Match the code around you: its comment style, naming and plain wording. Plain British English in anything players read.
- Do the whole thing, with the sub-features that naturally belong to it. Don't ask which parts may be skipped. If a design
  question really is open, choose the sensible answer, write it under **Decided**, and say so in your report.
- Do not start helpers of your own.
