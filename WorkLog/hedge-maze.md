# Hedge maze

## What was asked
2026-12-15: "I'd also like to be able to build a maze out of hedges somewhere". How: "Drawn plus generator": drag hedges on a grid in the street editor, plus a button that fills a marked area with a random maze that can always be solved, which can then be edited by hand.

## Decided
- Hedges live on a 0.5 m lattice (HedgeDoc): each unit edge has a height (low 0.7 / chest 1.25 / tall 2.1 m) and a kind (hedge, arch, gate). Saved inside StreetDoc JSON under "hedges" (absent = none, so old streets load unchanged); undo/redo (json steps), saving and the host's envelope to friends need no extra plumbing.
- Walking thickness 0.6 m. Maze path pitch 2.0 / 2.5 / 3.0 m = 1.4 / 1.9 / 2.4 m clear (bicycle 0.6 m, two people side by side).
- Joins: node ownership rules in HedgeBuilder.EndOf (corners, T, cross covered once, free ends rounded).
- Looks: within 9 m of the camera (dropped past 12 m) each 6 m chunk is modules of the street_hedge model, built on demand; otherwise and in the map view a noise-lumped extruded body (19x lighter). One BoxCollider per piece under Street.Root, so the AI nav map (BuildYourNav Take(Street.Root)) includes them with no AI change.
- Maze: growing-tree generator (twist level), optional clearing with bench, arches at entrance and exit, max 40 x 40 cells. Solvability proved on a 0.5 m grid: a square is free only if all four corner nodes are hedge-free (a corridor at least 1 m wide).
- Refused: road/sidewalk, first garden, plots with a house or shop, across a plot fence, on a prop. Empty plots allow hedges inside (0.8 m from fence).
- Hand edits that close a maze are allowed but warned about (HedgeDoc.Warning), also on load.

## Done
- Files: Build/HedgeDoc.cs, HedgeMaze.cs, HedgeBuilder.cs, BuildMode.Hedge.cs (editor tools + public Test* methods that drive them), HedgeTest.cs, ../test_hedges.sh. Small edits: StreetDoc.cs, StreetBuilder.cs, BuildMode.Street.cs, Games/GamesHub.cs.
- Quick build into Build_hedge OK; test_hedges.sh Build_hedge: 63 ok lines, "done: everything right". Not committed (coordinator commits).

## Half done right now
Nothing.

## Left to do
Commit. Valerie to look at the hedges' look.

## Not tested / known wrong
- Real mouse input and the panel's look (driven only through the tool's methods). Looks of the far lumpy body and arch (flat-topped, curved underside) are unseen. The test clears the game's scene nav map (so only the street is on it); the real AI's own rebuild on Street.Changed was not run (no companion in the test).
- Far look of a 40 x 40 maze: 352k triangles in 528 draws over 194 chunks (map view); model near look at most ~340k triangles on show.
- Build_hedge/ is my own build folder (untracked); delete when no longer needed.
