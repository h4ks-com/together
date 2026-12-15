# Making your own things for Together

The **Together items** add-on for Blender (4.2 or newer, including 5.x) turns anything you model into a thing you can
place in the game: a TV whose screen shows what the TV shows, a chair you can sit on, a lamp that lights the room, a
mirror that reflects, a cupboard whose door opens and holds things, a frame that takes your photos.

## Install it (once)
1. In Blender: **Edit > Preferences > Get Extensions**, then the arrow at the top right: **Install from Disk...**
2. Choose `together_items-1.1.0.zip` (it is in the game's `Tools/blender_addon` folder).
3. Start the game once. It leaves a note of where it is, and the add-on finds it. (To use another copy of the game,
   set **Game folder** in Preferences, **Add-ons**, **Together items**.)

## Make a thing
1. In the 3D view press **N** and open the **Together** tab.
2. Either model your own thing, or press **New from a template** (TV, dining chair, table lamp, oval mirror,
   bedside cabinet, photo frame) and change it. Templates come with their marks made.
3. Model in metres, standing on the ground. Fill in:
   - **Name** (what it is called in the game) and **Category** (where it is in build mode's drawer),
   - where it goes: **stands on the floor**, **sits on a surface**, **hangs on a wall**, **hangs from a ceiling**,
   - **Front**: which way its front faces. A pink arrow on the ground shows it. Things are set down facing you,
     hung with their back to the wall, and a screen's picture is laid the right way round by it.

## Mark what its parts do
Select faces (Edit Mode, Tab) or whole objects (Object Mode), then press a button under **Marks**:

| Button | What it does in the game |
|---|---|
| Screen | shows what the TV is showing |
| Mirror | really reflects (keep the glass flat) |
| Light | glows; the thing lights the room and E turns it on and off. Its colour, reach, strength and flicker are set below the buttons |
| Picture | a photo printed on the phone goes here |
| Recolourable | its colour can be changed in build mode |
| Seat | where someone sits (on top of the selection); turn the arrow (R, Z) the way they face |
| Hand grip | where a hand holds it when picked up |
| Light point | where the light shines from (otherwise the middle of the glowing faces) |
| Surface | things can be put on it |
| Inside | things can be put in it: a box you can move and scale. Made from a drawer, it moves with the drawer |
| Door, Lid, Flap, Drawer | a part that opens. Faces become a part of their own. For a door choose the hinge side; for each, how far it opens |

Every mark is labelled in the view and listed under the buttons; the cross beside one takes it off. **Remove marks
from the selection** takes off everything on what is selected.

## Check and export
1. **Check** lists anything that would go wrong in the game, in plain words: its size in metres, too many triangles,
   not standing on the ground, no front, scale that isn't applied, missing or oversized pictures. Most have a
   **Fix** button; **Fix everything it can** does them all.
2. **Put it in the game** writes one `.glb` file (beside your .blend, or in the folder you choose) and copies it into
   the game's `Items` folder. **Only save the file** just writes it. A box under the buttons says which happened.
3. In the game, open build mode (B): it is in the drawer under **Your own** and under its category, with its picture,
   within a couple of seconds, while the game runs.

Any `.glb` file can also be added from inside the game: in build mode, **Add your own…** under the categories asks
for the file, copies it in and puts the thing in your hand. **Items folder** opens the folder they are kept in.

Friends in your room get your things automatically, in pieces, the first time one is placed; until it arrives they
see a plain crate of its size. Limits: 24 MB a file, 150 000 triangles, 32 pictures of at most 4096 pixels a side.
