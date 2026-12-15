# Hedge maze

## What was asked
2026-12-15: "I'd also like to be able to build a maze out of hedges somewhere". How: "Drawn plus generator": drag hedges on a grid in the street editor, plus a button that fills a marked area with a random maze that can always be solved, which can then be edited by hand.

## Decided
- Hedges live on a 0.5 m lattice (HedgeDoc): each unit edge has a height (low 0.7 / chest 1.25 / tall 2.1 m) and a kind (hedge, arch, gate). Saved inside StreetDoc JSON under "hedges" (absent = none, so old streets load unchanged); undo/redo, saving and the host's envelope to friends need no extra plumbing.
- Walking thickness 0.6 m. Maze path pitch 2.0 / 2.5 / 3.0 m = 1.4 / 1.9 / 2.4 m clear.
- Joins: node ownership rules in HedgeBuilder.EndOf (corners, T, cross covered once, free ends rounded).
- Looks: near (within 9 m of camera) modules of the street_hedge model, built per 6 m chunk on demand; far and map view a noise-lumped extruded body (about 20x lighter). One BoxCollider per piece under Street.Root, so the AI nav map (BuildYourNav Take(Street.Root)) includes them with no AI change.
- Maze: growing-tree generator, clearing with bench, arches at entrance and exit, max 40 x 40 cells. Solvability proved on a 0.5 m grid of free squares (corridor at least 1 m wide).
- Refused: road/sidewalk, first garden, plots with a house or shop, across a plot fence, on a prop.

## Done (all uncommitted; compile NOT yet confirmed for these files)
- New: Build/HedgeDoc.cs, HedgeMaze.cs, HedgeBuilder.cs, BuildMode.Hedge.cs, HedgeTest.cs (wrapped in `#if HEDGE_TEST_READY`, so it is not compiled yet).
- Small edits: StreetDoc.cs (hedges field, ToJson/FromJson), StreetBuilder.cs (HedgeBuilder.Build call before the final log), BuildMode.Street.cs (two tool tiles, HedgeTool dispatch, FillHedgeTabs branch, FillTabs on tile click).
- A Quick build earlier (before BuildMode.Hedge.cs and HedgeTest.cs existed) only failed in Restaurant/WalkMap.cs (not mine).

## Half done right now
Nothing mid-edit. Next step: run the Quick build (TG_BUILD_DIR Build_hedge), fix any error CS in my files.

## Left to do
1. Build and fix compile errors. 2. Remove the `#if HEDGE_TEST_READY` wrapper in HedgeTest.cs, add one line in Games/GamesHub.cs (`-tg-hedgetest` -> AddComponent<Together.Build.HedgeTest>()), write test_hedges.sh (copy test_ride.sh, key/port hedgetest/47983, grep "[HedgeTest]"), run it, fix. 3. Commit by name (git add new files first). 4. Final report.

## Not tested / known wrong
Nothing has been run. Editor drag interactions cannot be tested headless. L1 lumpy-body look and the winding of its triangles are unverified (Valerie to look). Arch lintel is flat-topped with a curved underside.
