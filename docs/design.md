# Dystopographika: design

How the tool works, and why it is the way it is.

- To use the tool, read the [README](../README.md).
- What is known about the game and its ModKit, with sources, is in
  [dystopika-notes.md](dystopika-notes.md). "Notes §n" below points there.
- The development rules, commands and first-time setup are in `CLAUDE.md`.

Lengths are in the game's units unless metres are named. A unit is taken to be
200 m (notes §3). "Seen in the game" marks what has been looked at in Dystopika
itself, and not only in the editor.

## 1. Summary

- The tool is a **Unity Editor package** that lives in the user's own copy of the
  Dystopika ModKit project. It adds one window, the landscape editor,
  which loads a heightmap, previews it, writes the landscape's assets into a mod,
  and compiles and installs the mod through the ModKit's own public compile call.
- A landscape mod is one prefab and three small ScriptableObjects, compiled into an
  Addressables bundle with a `manifest.json` (notes §1, §7). The game stands every
  building at world y = 0, on a build area 50 units wide at the 100% map size.
- **Heights are remapped by a levels curve.** Three cursors on a histogram of the
  heightmap pick the shoreline and a band of heights that becomes the flat city
  plane. Two numbers in metres say how high the highest point stands and, on a map
  with no water, how deep the lowest lies. The curve is monotone and applied to each
  pixel by itself, so the terrain keeps its shape and no masks are needed. This is
  what makes real elevation data of mostly flat places usable as it comes.
- **The shore is then made a slope**, so that a coast is drawn between terrain
  samples and not along them in steps (§4.6).
- One map per mod, made for one of the game's map sizes. The game widens the build
  area at 200% and 400% and never scales the landscape (notes §4).
- The city plane is drawn at the level buildings stand on. A map with water has
  its water just under that, with a water shader of our own that ripples and
  mirrors the city (§5.2, §5.6).
- Buildings can stand anywhere on the map by default. On request they are kept to
  ground within a set depth of the city plane (§5.3, §5.4).
- Ids are made once and kept in the mod's assets, so making a mod again replaces it
  in place (§6.3).

## 2. Decisions

| Decision | Choice | Why |
|---|---|---|
| Where the tool lives | Editor-only C# inside the user's ModKit project | Their ModKit does the compile, nothing of Voids Within's ships with us, and the editor gives a preview for free. Driving a headless Unity from Python was dropped as unnecessary once the tool was inside the editor. Patching a pre-built bundle without Unity was dropped because it rests on undeclared properties of the ModKit's output. |
| Heights | One monotone levels curve with a plateau, set by three cursors. Smoothing and a speck filter before it, a sloped shore after it | Works on raw real-world data without an image editor and keeps the terrain's shape. Flattening the build area by region was rejected: what is not flat inside it is the point of a custom landscape. |
| Vertical scale | Two numbers in metres, one for each side of the plane. With water, the lower side has fixed levels | Ground above the city usually wants different scaling from ground below it. One scale of real elevations for the whole map was built and dropped, because it gave that up. |
| Water level | Fixed, 0.062 under the drawn land. The water cursor only picks the shoreline | In real coastal data the sea is barely lower than the land, so a level read off the curve put the water level with the city. With buildings able to stand anywhere, the level also has to suit a building standing in the water. |
| Landscapes per mod | One map at one map size, 400% by default. On request, a second landscape on the same terrain with normal water | A landscape per size was tried and dropped: too many to choose from, and one 400% map already works at every size, with the city on its middle. |
| Where buildings may stand | Anywhere, by default: one flat collider under the whole map. On request, only on ground within a set depth of the city plane | Chosen over letting the ground itself decide, under which a large building cannot overlap a shore. The limit is for dry maps with a valley, where the game's small buildings would otherwise hang in the air. |
| Terrain | Unity Terrain, not a mesh | The documented path, compact 16-bit heights, and level of detail for free. |
| Ids | Made once, kept in the assets, read back on every run | Saved cities refer to them. |
| ModKit access | Its public API only, all of it in `ModKitBridge` | A ModKit update that breaks us breaks one file, at compile time, where it shows. |

## 3. The window

```
┌ Landscape editor ────────────────────────────────────────────────────┐
│ Heightmap                                                            │
│ [ C:/maps/miami.png                                     ] [Browse]   │
│ 2000 x 2000 pixels, 16-bit. The terrain will be resampled to 2049.   │
│ ■ Water  ■ City plane  □ Build area                                  │
│ ┌400%────────────────────────┐   ┃▁▂▃▂▁          Top (4,000 m)       │
│ │                            │   ┃▂▃▅▇█▇▅▃    ━━ plane end (0 m)     │
│ │  preview, with the build   │   ┃▃▅▇████▇▅   ━━ plane start (0 m)   │
│ │  area outlined in yellow   │   ┃▂▃▅▇▇▅▃▂    ━━ water (-12 m)       │
│ │                            │   ┃▁▂▃▂▁                              │
│ │                            │                  Sea bed (-52 m)     │
│ └────────────────────────────┘   histogram, lowest values at bottom  │
│ Water covers 31% of the map. The city plane covers 67% of the 400%   │
│ build area. Drag the lines on the bar to set the levels.             │
│ [ Export as a painted map ]                                          │
│ Mapping                                                              │
│   Max height above plane (m) [4000]                                  │
│   Plane start, Plane end        sliders with a number box, 0 to 1    │
│   [x] Water                                                          │
│       [ ] Lock water to plane                                        │
│       Water level (slider)   [x] Smooth shores                       │
│   Max depth below plane (m) [400]   (a dry map only)                 │
│ Buildable area                                                       │
│   Map size [400% ▾]   Build area (% of map) [100]                    │
│   [ ] Limit build area to terrain                                    │
│       Buildable depth margin (m) [40]                                │
│ Preprocessing                                                        │
│   Smoothing [1]   Edge softness [0.01]   Fill specks under (px) [0]  │
│ Mod                                                                  │
│   Mod name [ ]   Author [ ]   Version [1]   Minor version [0]        │
│ Landscape                                                            │
│   Display name [ ]   Thumbnail [made from the preview] [Browse][Clear]│
│   [ ] Also make a version with normal water                          │
│ ⚠ anything that stops the landscape being made, one line each        │
│ [ Make landscape ]  [ Make preview ]  [ Compile and install ]        │
│ [ Open Mods folder ]                                                 │
└──────────────────────────────────────────────────────────────────────┘
```

**Opening it.** Two menu items open the window, and say which landscape it is
for. `Dystopographika > New landscape` opens it with no heightmap and a mod name
no folder has yet ("New landscape", "New landscape 2"). `Dystopographika > Load
existing landscape mod` lists every mod the tool has made in the project, which
is every folder under `Assets` with a preset (§6.2 step 8), in alphabetical order
with its thumbnail and whether it is installed in the game. A click opens the mod
with the settings it was last made with. A button in the window that loaded "this
mod's saved settings" came first: it replaced everything in the window on the
strength of a name typed into one of its boxes, and a mod could only be opened by
someone who remembered what it was called. The list is of the project's mods and
not of the Mods folder's, because only the project holds a mod's settings and
its ids.

The window holds layout and input only. Everything it shows or does is a call into
the classes of §4 to §6, which is what lets them be tested without it.

**Preview.** A copy of the heightmap shrunk to at most 512 pixels, smoothed, with
specks filled, and coloured: grey that lightens with height, blue below the water
cursor, green inside the band, a brighter and yellower green for what the speck
filter filled, and a red tint where the limit of §5.4 lets nothing be built. The
build area of the chosen map size is a yellow square, with those of any smaller
sizes fainter inside it, each with its size written on its top edge. A row of
swatches above the picture says what the colours mean. It is repainted on every
change. The full-resolution work
runs only on Make.

**The levels bar.** A vertical bar spans the heightmap's values, lowest at the
bottom, with the histogram drawn inside it so that a mass of flat land shows as a
spike. The three cursors slide along it and cannot cross, and none stops another:
a cursor that is moved pushes whatever is in its way along with it. "Lock water
to plane", off to begin with, makes the water cursor the plane start: it moves
only with it, which means "everything lower than the city is water", and its own
slider is disabled. Before the lock, a water cursor that happened to sit at the
plane start stuck to it, and one below it stopped dead on reaching it, with
nothing in the window to say why. The bar labels each cursor with its
height in the game: 0 m for both edges of the band, and for the water the fixed
depth of §4.4, wherever its cursor is. The sliders under the
preview move the same cursors. Their number boxes take effect when the number is
entered and not at each digit: 0.35 typed digit by digit passes through 0, and a
plane start at 0 took the water cursor down with it.

**No water.** Only what lies below the water cursor is under water. A river that
lies between the water cursor and the plane start comes out dry, and the landscape
then shows no water at all. So when water is switched on and nothing is under it,
and no cursor is being moved, the window puts the water cursor back at the plane
start and says so.

**Problems.** Listed above the buttons, which stay disabled until the list is
empty (`LandscapeSettings.Problems`):

- no heightmap, or one that is not square;
- a mod name that cannot be the mod's folder: one Windows cannot make, Unity does
  not import (a leading dot, a trailing tilde) or Addressables misreads (square
  brackets);
- a mod folder that this tool did not make;
- a map size the game does not offer;
- a chosen thumbnail that is no longer there;
- levels or heights that only a preset written by hand can hold: cursors outside
  0 to 1 or out of order, and negative heights.

**Remembered settings.** Unity keeps a window's fields only while the window is
open, so the window also writes its settings to `UserSettings/Dystopographika.json`
in the project and reads them back when it opens. Each mod also keeps the settings
it was last made with (§6.2, step 8).

## 4. From picture to heights

In order: read the file, stretch its values to 0…1 (or, for a painted map, lay
its marks over it, §4.2), resample to the terrain's
resolution, smooth, fill specks, apply the curve, slope the shore, and fit the
result to Unity's terrain. `LandscapeBuilder.TerrainMap` and `WithoutSpecks` do
the middle steps and `TerrainHeights.Build` the last three.

### 4.1 Reading the heightmap

An 8-bit or 16-bit PNG, read straight from disk by a decoder of our own
(`HeightmapFile`). Unity's texture importer would resize, compress and
gamma-correct it, and Unity's `Texture2D.LoadImage` cuts 16-bit PNGs down to 8
bits. 256 levels are too few for flat land: in a Miami sample the whole city spans
about 6% of the value range.

Greyscale is expected, with or without an alpha channel, which is left out. A
colour picture is a painted map if it has any blue or green in it (§4.2) and
otherwise contributes its red channel. Interlaced, indexed and lower-bit-depth
PNGs are refused with a message that says how to save them again, and a file that
is cut short or broken is reported as damaged. Square pictures only.

### 4.2 Painted maps

The cursors divide the map by height alone, which cannot say "this low ground is
city and that low ground is river". For that, "Export as a painted map" saves the
map the preview shows (smoothed, specks filled, at the heightmap's full size) as a
16-bit colour PNG to paint on in an image editor.

**How light a pixel is always means its height**, as in the heightmap: black is
the lowest point and white the highest. A tint is a mark laid over that:

- a blue tint marks a pixel as under water;
- a green tint marks it as city plane;
- a pixel with no tint is divided by the cursors, like any pixel of a heightmap.

A mark only overrides. The cursors, the Water switch and everything else in the
window work on a painted map as on a heightmap, and moving a cursor afterwards
needs no repainting. On export, what the cursors put under water is tinted blue
and what they put in the band green, so the picture opens looking like the
preview.

A tint as the tool paints it is the mark's colour mixed half and half with the
grey under it (`PaintedMap.Paint`). The shape of the land shows through, and the
height under the mark is still in the file: painting grey back over a mark is
not needed to recover it, and a speck the filter pulled into the plane keeps the
height it had. Reading (`PaintedMap.Read`), a pixel counts as blue or green when
that channel leads the other two by 0.1, so the soft edge of a brush stroke
counts and the faint colour cast of a grey picture does not. The height under a
tint is worked back from its red, which both mark colours have least of. That is
exact for a tint the tool painted. Under blue or green painted by hand it is a
guess, and it only matters if the mark is later painted away.

The result is a `Heightmap` with a `Mark` for each pixel. `PaintedMap.Apply`
(through `LandscapeBuilder.Marked`) turns it into an ordinary map of values for
the cursors as they stand: a pixel marked as plane goes to the middle of the
band, and one marked as water to 0, under the water cursor. From there nothing
downstream knows the difference. Three things about that step:

- It comes before smoothing. The grey under a hand-painted mark may be anything,
  and must not be blurred into the land beside it.
- A painted map is not stretched to 0…1 (§4.1). It was exported already
  stretched, and the grey under a mark must not decide where everything else
  lands.
- On a map with no water (the switch off, or the water cursor at 0) nothing can
  be under water, and a water mark does nothing.

Exported and made again untouched, a map gives the same terrain at any Edge
softness, which a test checks: the greys are the heightmap's own values and the
cursors stay where they were.

**Smoothing.** The export is already smoothed. Smoothed again as it is made, it
would come out about √2 more blurred than the heightmap gives, and more with
every export. So when a painted map is chosen with Browse, the window sets
Smoothing to 0 and says so (`LandscapeSettings.SmoothingOffForPaintedMap`), and
a second test checks the round trip from a smoothing of 1. Only choosing does
this, and only choosing another file: picking the file already chosen changes
nothing. Afterwards the slider is the user's: turned up, it softens the edges of
marks painted by hand, and blurs the hills a second time with them. The command
line and presets written by hand smooth by whatever they say.

The picture should stay 16-bit: in 8 bits a tinted pixel holds its height
in 128 steps and the whole map in 256, which terraces flat land (§4.1). The
window reads the file again whenever it is saved, so painting and looking can
alternate.

**Painted maps of the old kind.** Until this design, blue and green were flat
colours and grey was measured from the city plane: black at the waterline,
mid-grey at the plane, white at the peak. Such a picture was read with the
cursors fixed at 0.2, 0.4 and 0.6, whatever the window's stood at. That made the
knee of §4.5, a fixed slice of the value range, cover a different share of each
slope after a round trip, and it hid the cursors from the user. Those pictures
are no longer read as they were painted, and there is no converter: the tool is
young enough that exporting again from the heightmap is the answer. Mods that
were already made are not affected, since a mod holds finished terrain and not
the picture.

### 4.3 Resampling, smoothing and specks

**Resolution.** Unity Terrain takes resolutions of 2ⁿ + 1, from 33 to 4097. The
terrain gets the one nearest the picture's size, and the window says which.
`Resample.ToSize` first averages whole blocks of pixels when the picture is more
than twice the size wanted, so that every pixel counts, and then interpolates
bilinearly.

**Smoothing.** Real-world data is noisy, and pixels just outside the band become
bumps and pits in the city. A Gaussian blur runs on the values before the curve.
Its width is in pixels of the heightmap file, whatever resolution the terrain or
the preview has. Gaussian and not median, because elevation noise is broadband
and a separable Gaussian is cheap even at 4097². Zero switches it off. Smoothing
lowers the highest point a little, so with it on the peak lands just under the
height entered.

**Speck filter.** Smoothing strong enough to clear every speck off the plane also
rounds off the coast. The speck filter fills holes in the plane and touches
nothing else. A speck is a connected group of pixels outside the band, whether
water, shore or hill. One that is smaller than the limit and has plane all the way
round it is pulled into the band. A speck that reaches the edge of the map is not
surrounded and stays. Pixels that touch only at a corner count as one speck, or a
river one pixel wide running diagonally would be a row of specks and vanish. The
limit is an area in pixels of the heightmap file. The preview applies the filter
to its own smaller picture with the limit converted, so for limits under about 30
pixels it is only a rough guide. The filter works one way: small patches of plane
inside water are left alone.

### 4.4 The levels curve

Three numbers set the vertical scale. The formulas use units:

- **Peak height** `P`, "Max height above plane": how high the heightmap's highest
  point stands above the city plane.
- **Water depth** `W`: how far the water surface lies below the city plane. Fixed
  at 0.062 (§5.2).
- **Lowest depth** `D`, "Max depth below plane": on a dry map, how far the
  heightmap's lowest point lies below the plane. With water it is the depth of the
  sea bed, fixed at 0.26 (§5.2).

With the cursors `w ≤ a ≤ b` and `t` a pixel's value, heights `y` are measured
from the city plane (`HeightCurve`):

```
t in [a, b]   →  y = 0                          the city plane
t > b         →  y = +P · (t − b) / (1 − b)     hills; the highest point lands on +P
w ≤ t < a     →  y = −W · (a − t) / (a − w)     the shore, from the plane down to the water
t < w         →  y = −D                         the bed: everything under water, flat
```

With "Water" switched off the map is dry: the water cursor is ignored, and
everything below the band is one slope, `y = −D · (a − t) / a`.

The two sides scale separately because real data usually wants that: hills
compressed until they are scenery, a shallow valley deepened until it shows.
Moving a cursor changes the slopes, never where the extremes land. Contour lines
stay where they are, and the band becomes a plateau wherever it occurs on the map.
Cursors together give a quay wall, apart a beach.

The bed is flat because nothing shows through the water, and it lies just under
the surface because of what the game draws from the scene's depths (§5.2).

### 4.5 The knee ("Edge softness")

A width `k`, as a share of the value range. Over the first `k` past a band edge
the height follows a quadratic that leaves the band with no slope, and beyond that
it is a straight line, scaled so that the extremes still land on `+P` and `−D`.
With `k = 0` the curve is exactly the formulas above, and terrain meets the
plateau in a crease.

### 4.6 The shore

The curve drops from the water's level to the bed in one step at `w`, so each
terrain sample is either land or bed, and a coast drawn from that follows the grid
of samples: a staircase with steps one sample wide. A painted map is the same,
since blue against green is already yes or no. Twice the resolution only halves
the steps. But the terrain between two samples is a straight line, and it meets
the water wherever that line crosses the water's level. So `Shore` gives the
samples beside a coast heights that say how far from the waterline they are, and
the waterline then runs between samples:

1. Mark every sample under water, blur the marks by one sample, and call the
   half-way contour the waterline. The blur is what turns a staircase into a line.
   It also rounds things off: water or land a single sample wide is lost, and
   anything two wide survives.
2. Measure each sample's distance to that line, in samples, from where the line
   cuts its row and its column (`1/d² = 1/dx² + 1/dy²`, exact for a straight
   line).
3. Within 1.5 samples of the line the height is one straight slope through the
   water's level, reaching the city plane at its upper end. Over the next sample
   the slope gives way to the land's own height on one side and to the bed on the
   other.

Letting the curve simply run on below `w`, with no cliff, would be a few lines and
would stay per pixel. But that coast is only as smooth as the heightmap is
blurred: at a smoothing of half a pixel it wanders 0.31 of a sample where this
wanders 0.06, hardly better than the cliff's 0.34. A painted map has a hard edge
whatever the smoothing, and more smoothing blurs the hills as well.

The price is a beach about two samples wide around every coast (0.2 units at 1025
samples over 100 units), and on land that lies below the plane a rise of at most
`W` along the waterline. Dry maps are untouched. "Smooth shores", on by default,
switches it off for a map that wants its features one sample wide. Seen in the
game on a painted New York map: the coast is smooth.

### 4.7 Terrain heights, and the plane exactly on its level

The terrain's `size.y` is `P + D`, and at least 1. Unity stores terrain heights as
16-bit steps, `h = k / 32766`, and draws them at `y0 + h · size.y`. The plane's
step is rounded to a whole number, `k_p = round(D / size.y · 32766)`, and the
terrain is then placed at `y0 = −(k_p / 32766) · size.y`. So every sample in the
band lands on the plane's level to float precision, and every other sample moves
by at most half a step. A test reads the heights back from a real `TerrainData`
to confirm it. Image rows run north to south and terrain rows south to north, so
the top of the picture is +z.

## 5. The landscape in the game

### 5.1 Map size and build area

"Map size" is the game's map size the landscape is made for: 100%, 200% or 400%.
The percentage is the build area's area, so it is 50, about 70.7 and 100 units
wide (notes §4). "Build area (% of map)" says how much of the map's width that
build area covers, and the map's width follows from the two:

```
S = 50 · √(size / 100) / share
```

That is 100 units by default. Lower shares leave scenery around the city. A map
made for 400% also works at 100% and 200%, where the city sits on the middle of
it. A map made for 100% does not offer the larger sizes (`allowLargerMapSizes`),
and a 200% map cannot refuse 400%, where it shows bare ground at its edges. The
map is centred on the origin.

### 5.2 Levels on a map with water

The game stands every building at y = 0, and the city plane is drawn there, on a
map with water as on a dry one:

| | y | |
|---|---|---|
| City plane | 0 | the level buildings stand on: the collider of §5.3 |
| Water | −0.062 | as far under the plane as Night City's water is under its roads |
| Sea bed | −0.26 | as far under the plane as Night City's terrain is under its roads |

**Nothing may be drawn above the city plane's level where buildings stand.** The
game draws its snapping guides 0.02 above the level a building stands on, and
whatever nearer the camera writes depth hides them (notes §2). The terrain does,
and so does our water (§5.6), so both have to stay under the guides. Until
December 2026 a
map with water was drawn 0.18 higher, at the levels measured in the Night City
mod (notes §6): plane +0.18, water +0.118, sea bed −0.08. Every building was then
sunk into the land, and one over the water stood in it. The guides lay 0.16 under
the land and 0.098 under the water, and showed nowhere. Night City has the same
fault. With the plane at zero the guides show: seen in the game on 2026-12-12.
Mods made before the change need making again to get them.

The price of the plane at zero: a building over the water stands 0.062 units
(12 m) above it. How that looks in the game is unseen.

The sea bed lies just under the surface for the sake of the game's fog. Our water
is drawn after the camera's pictures of the scene are taken (§5.6), so the picture
of the scene's depths holds the bed and not the water, and whatever the game draws
from it is shaped like the bed. With the bed two units down, the water seen from
above looked like a canyon.

`LandscapeSettings.WaterDrop` and `BedDrop` hold the two depths. They are fixed,
not fields in the window.

### 5.3 Where buildings may stand

Colliders decide where the game lets a building stand, not what is drawn (notes
§2). Ours is the Night City layout: the terrain and the water carry no collider,
and a child of the prefab named `Buildable Plane`, a box collider whose top is at
y = 0, lies under the whole map. Large buildings can then stand over the water,
hard against a shore and inside a hill.

It is a box and not a flat mesh because the game refuses its small fill-in
buildings ground that is below zero by any amount. A ray dropped on Unity's Plane
mesh lands at −5e-17 on one half of it, and with that mesh as the collider the
small buildings stayed off half of every map. The box lands on zero exactly, which
a test holds it to.

The price, seen in the game: the game has one rule for large buildings and for
the small ones it fills in by itself, so the small ones spill off the land and
stand over the water. The game's Density Brush clears them. The tool's first layout,
with the collider on the terrain itself, kept them on land, but the game refuses a
building whose footprint reaches past the edge of where it may stand, so no
building could overlap a shore.

### 5.4 Limiting the buildable area

On a dry map whose city stands above a valley, the small buildings hang in the
air. With "Limit build area to terrain" ticked, buildings may stand only on the
city plane, on everything above it, and on ground no deeper below the plane than
"Buildable depth margin". It is a depth and not a distance from the city because
of slopes: a gentle one leaves a wide margin to build out over, and a cliff none.

The curve never falls as values rise, so the depth is one value of the heightmap
(`HeightCurve.LowestValueWithin`), and ground is buildable from that value up. The
preview tints everything below it red.

**The sheet has holes.** The collider is then a second terrain, `Buildable
Ground.asset`: flat, as wide as the map, at the resolution of the drawn one, with
one of Unity's terrain holes for every cell that is off limits. `Buildable Plane`
carries a `TerrainCollider` on it in place of the box, and no `Terrain`, so
nothing of it is drawn. A cell is the square between four samples, and it is solid
only if all four are at or above the lowest buildable value. The values are the
ones the terrain is made from, smoothed and with specks filled. The two samples of
slope that the shore adds are not counted. A terrain was chosen over a mesh
because a mesh at zero is what kept the small buildings off half the map, and
over a patchwork of boxes because it is a few lines. Tests drop rays all over it:
they land on zero exactly, or pass through a hole. When nothing is off limits the
box is used as before and the file is deleted.

**Under the holes there is a floor.** Holes alone did nothing: seen in the game,
buildings go up where a landscape has no collider at all. What the game refuses is
ground whose first collider is below city level, and it marks such ground with
red crosses at that collider's height. So a child `Off Limits Floor`, a box as
wide as the map, lies under the sheet whenever it has holes. Its top is as far
under y = 0 as the buildable depth (`LandscapeSettings.OffLimitsFloorDepth`), so
that the crosses show how far down building goes, and never nearer than 0.05
units, since at city level a building would stand on it. A floor with the shape of
the ground was tried and dropped: the crosses are wanted on one level.

Seen in the game on a dry map with a depth of one unit: it looks right. Not seen:
a depth near nothing, and any map with water.

**On a map with water** the ground does not go down evenly. The land lies within
0.062 of the plane and the sea bed 0.26 under it, with nothing in between. So a
depth under 0.062 (12 m) cuts into the shore, any depth from there to 0.26 (52 m)
means all of the land and none of the water, and more is the whole map. The 40 m
the field starts at is in the middle range. The depth and the floor are both
measured from the plane, at y = 0. The floor is under the water's surface for any
depth over 12 m, and never under the sea bed: a depth that deep is the whole map,
which has no floor. So in the middle range the crosses are drawn between the
water and the bed, where the water should hide them. With a depth under 12 m the
floor is above the water, and the crosses may show over it. There is no margin
out over the water: a buildable strip along the shore would need the sheet grown
outwards by a distance, which is not built.

### 5.5 Drawing the terrain

The terrain is black: the look of a Dystopika landscape is near-black geometry
under fog (notes §5).

**Drawn instanced.** Unity draws a terrain in patches, coarser where that costs
under `heightmapPixelError` pixels. Drawn the ordinary way each patch is a draw
call of its own: 2,179 calls for a 2049 map seen from above, 23,755 for a 4097
one. With `drawInstanced` the same triangles go out in about 25 calls, and the
frame took a quarter and a ninth of the time. Instancing needs Unity's terrain
shader (URP Terrain/Lit), which takes its colour from terrain layers and not from
the material. Hence one layer with a black picture, and maps of where the layer
goes that are 16 × 16, the smallest Unity allows. The material has instancing
switched on too, so that the compiled mod keeps the instanced half of the shader.
A `Terrain.mat` left by an early version of the tool is moved to the terrain
shader on the next Make. Seen in the game: it looks as before.

**Pixel error 1 on a map with water.** At Unity's default of 5, distant terrain
loses detail as long as nothing moves by more than 5 pixels. The step from land to
water is 0.062, which is under 5 pixels from quite near, and blurring it moves the
waterline a long way sideways: the coast went blocky from above. A dry map keeps
the default.

### 5.6 The custom water

A mod cannot carry scripts, so everything is in one shader, `Dystopographika/Water`.
It ships in the package and the compile pulls it into the mod because the water's
material uses it.

**The surface.** Two copies of one ripple texture slide across each other in
different directions and tilt the surface that the light bounces off. Each copy is
turned by a different odd angle, so the 2-unit tile does not show as a repeating
grid. The side of each ripple that faces one fixed direction is tinted lighter and
the other darker, so the ripples show even in flat light. `Ripples` generates the
texture from a sum of sine waves that each fit the tile a whole number of times,
so it repeats without a seam and the package holds no image files. The lighting is
URP's own, with the keywords of Unity's Lit shader, so the water is lit, shadowed
and fogged like everything else.

**The mirror image** is found on the screen. By the time the water is drawn, the
camera has a picture of every solid thing in view and of how far away each is.
For each point of the water the shader follows the mirrored line of sight across
those pictures, in 28 strides that start at 0.08 units and grow by 22% each (about
100 units in all), until the line passes behind something. Six halvings home in on
the place, and the colour drawn there is the mirror image. The line leans with the
ripples, a little, so the image wobbles. A line that meets nothing ends on the sky
or something far off, which is mirrored too, but only where the camera is looking
along the line. Where the line leaves the view the water shows its own colour, its
sheen and the scene's surroundings.

What this cannot do is mirror anything that is off the screen or hidden behind
something else. A tower whose top is out of view is mirrored only as far up as
the view goes, and the image fades out towards the screen's edges.

Three things follow from reading the camera's pictures:

- The water is drawn among the see-through things (queue 2900), after the pictures
  are taken, though nothing shows through it. It writes no depths of its own, so
  depth-based effects see the sea bed (§5.2).
- The game has to keep both pictures (URP's "Opaque Texture" and "Depth Texture").
  Night City's water needs them too, so it very likely does (notes §6). If it
  keeps only the depths, Unity hands the shader plain grey for the colours, which
  would paint a grey ghost of every building. So the shader checks that both
  pictures are of a real size, and otherwise mirrors nothing.
- A reflection is only as good as what the game draws as solid. Lights and signs
  that the game draws see-through are not mirrored.

**What the look must not do**, each learned in the game and now held by a test:

- Rely on reflections to be seen. With nothing to reflect, the first version was
  all but black. The water is held to about the normal water's brightness in a
  scene with no reflections.
- Glint. Hard bright highlights on the ripples were blobs all over the water. The
  water is held to having no bright patches in a dark scene, and the prefab to
  holding no reflection probe, which showed nothing.
- Add the mirror image to its own colour. Adding something dark changes nothing,
  so only the brightest things showed. The image takes the place of part of the
  colour: 40%, and more towards the horizon. Mirroring nearly everything was too
  much.
- Be turquoise and light. The colour is a greyish navy, held to the middle fifth
  of the way between a dark navy and the normal water's teal.

Other tests compile the shader, draw it at two moments and check that the picture
changed, check the mirror image of a block and its absence to one side, and check
that the shader arrives in the bundle. The current look was tuned by eye in the
water test scene (§7.2) and has not been seen in the game since.

The water's material is put back to the shader's own settings on every Make. Its
look belongs to the tool, and a material keeps its own copy of every setting, so
one left alone would keep the look of whichever version of the tool first made it.

## 6. The mod

### 6.1 Files

Everything goes into one flat folder with fixed file names:

```
Assets/<ModName>/
  Manifest.asset                # ModContentManifest
  Landscape Collection.asset    # ModLandscapeCollection, one definition per landscape
  Landscape Definition Custom Water.asset, Landscape Custom Water.prefab
                                # a map with water
  Landscape Definition.asset, Landscape.prefab
                                # a dry map; or the same map with normal water, if asked for
  Terrain Data.asset            # one terrain, shared by both prefabs
  Buildable Ground.asset        # only with the buildable area limited (§5.4)
  Terrain.mat                   # Unity's terrain shader, instancing on
  Terrain Layer.terrainlayer, Terrain Layer.png
                                # the terrain's look: one layer with a black picture
  Custom Water.mat, Ripples.png # only on a map with water
  Water.mat                     # the normal water's material, if asked for
  Thumbnail.png
  Dystopographika~/preset.json  # the settings the mod was last made with
```

Everything in the folder is bundled into the mod, so a file that is no longer
wanted is deleted: a prefab and definition that are not asked for any more,
`Buildable Ground.asset`, and the custom water's material and ripples on a dry
map. `Water.mat` is the exception. It may hold the user's edits, so it stays.

### 6.2 What "Make landscape" does

`LandscapeBuilder.Make`, in order:

1. **Mod folder.** Created if missing, with `Dystopographika~` inside it first.
   Unity ignores folders that end in a tilde, so the preset is neither imported
   nor bundled, and the folder doubles as the mark that this tool owns the mod. A
   folder without it is someone else's and is never written to. A mod made while
   the project was spelt "Dystopographica" has a `Dystopographica~` folder, which
   counts just the same and is renamed on the next Make.
2. **Heights**, as in §4.
3. **TerrainData**: the resolution, `size = (S, size.y, S)`, and the heights.
   Written in place if it exists, so its GUID is kept.
4. **Materials.** The terrain's material and layer, and the normal water's
   material (an opaque teal URP/Lit with the ModKit example's values), are made
   once and then left alone, so edits to them survive. The custom water's material
   is reset on every run (§5.6), and `Ripples.png` is written again whenever the
   generated picture differs from the file.
5. **Prefabs.** A root at the origin. Child `Terrain` at `(−S/2, y0, −S/2)`, which
   puts the city plane at y = 0, with two-sided shadows and no collider. Child
   `Water`, Unity's built-in Plane scaled `S/10`, at the water's level. Child
   `Buildable Plane`, and `Off Limits Floor` when the
   sheet has holes (§5.3, §5.4). A map with water gets a prefab with the custom
   water and, if asked for, a second that differs only in the water's material.
   A dry map gets one with no water.
6. **Thumbnail.** The chosen PNG, copied into the mod, or else the preview cropped
   to 1024 × 512. Choosing the mod's own `Thumbnail.png` keeps it. It is imported
   readable, uncompressed and without mipmaps, because the ModKit reads it back at
   compile time. It serves as the landscape's thumbnail and the mod's preview
   image.
7. **ModKit assets** (`ModKitBridge.WriteMod`). The manifest gets name, author,
   version numbers, preview image, the landscape collection, and the BaseContent
   include from the project's ModKit Author Config. Each definition gets its id
   (§6.3), name, thumbnail, prefab, and three flags. The two that hide the game's
   own grid and mountains are always on. `allowLargerMapSizes` is off for a 100%
   map and on for the others. A map with water is listed under its plain name, and
   the version with normal water after it as "Name (normal water)". Private fields
   are set through `SerializedObject`, the way the Inspector sets them. Each
   object is filled in completely before its file is written: creating the file
   first leaves a moment when it holds default values, and a test caught Unity
   reloading it in that moment and losing the real ones.
8. **Preset.** The settings are saved to `Dystopographika~/preset.json`. "Load
   existing landscape mod" (§3) opens the mod with them. A preset that cannot be
   read is reported, and is written afresh by the next Make.

Assets the user adds to the folder are bundled and survive. The prefabs are made
again each time.

### 6.3 Ids

Saved cities refer to a mod by its manifest id and to a landscape by its id (notes
§7), so neither may change when a mod is made again.

- The manifest's `Id` is a GUID, made once.
- A landscape's base id is the display name's slug plus the first eight characters
  of the manifest id. A new definition otherwise carries the ModKit's placeholder,
  which is the same in every mod. Once a definition exists, the base id is read
  back from it, so renaming the landscape never changes it.
- The custom water's id is the base id plus `-custom-water`, and the plain
  definition's is the base id itself. The base id is read back from whichever
  definition is there, so ticking and unticking the normal water, or switching
  water off and on, never changes an id either.

The mod name is the folder name, in `Assets` and in the game's Mods folder, so a
new mod name is a new mod.

### 6.4 Compile and install

"Compile and install" always runs Make first: skipping it when the settings looked
unchanged let a newer version of the tool go uncompiled. Then, in `ModKitBridge`:

1. Set up Addressables as the ModKit's wizard does before it compiles
   (`ConfigureAddressables`; the steps are in notes §8).
2. `manifest.PreCompileValidate`. On an error it stops and points at the Console,
   so the ModKit's own modal dialog is never reached.
3. Delete what the last compile left in `Assets/Export~/<Name>`. The ModKit asks
   before it overwrites, unless its author config says not to, and a dialog cannot
   show in a headless run.
4. `ModKitCompiler.Compile`. The manifest is held in a static field meanwhile:
   Unity unloads assets that only a local variable refers to, the Addressables
   build triggers that, and the ModKit then writes a `manifest.json` with no
   landscapes in it. The compile test caught this.
5. Check that the export now holds a `manifest.json` and a bundle.
6. Replace `<Mods>/<Name>` with a copy of it.

The mod is an ordinary mod in the eyes of the ModKit's Creation Wizard, so its own
Compile and Export buttons work on it too.

## 7. Development tools

These ship in the package. `Cli` is for working on it, and no test runs it. The
test scene is for working on the water, and for judging a landscape's scale
against buildings before going into the game.

### 7.1 Headless entry points

`tools/dev.ps1` runs Unity in batch mode on `modkit/`. `test` compiles and runs the
edit-mode tests. `run` calls one static method of `Dystopographika.Cli`, which
calls the same code as the window:

```
pwsh tools/dev.ps1 run Dystopographika.Cli.Info
pwsh tools/dev.ps1 run Dystopographika.Cli.Make preset=<preset.json>
pwsh tools/dev.ps1 run Dystopographika.Cli.CompileAndInstall preset=<preset.json> install=<Mods folder>
pwsh tools/dev.ps1 run Dystopographika.Cli.RenderPreview preset=<preset.json> out=<file.png>
pwsh tools/dev.ps1 run Dystopographika.Cli.RenderLandscape "mod=<mod name>" out=<file.png>
```

Arguments are `name=value` pairs, because PowerShell would take a dash-prefixed
argument as one of the script's own. A relative path is taken from `modkit/`.
`install` is optional and defaults to the game's Mods folder. The mod goes into a
folder of its own name inside it.

`RenderPreview` writes the picture the window would show. `RenderLandscape`
photographs a made landscape in 3D, with the terrain painted grey so that its
shape shows: a look at the result without starting the game. Its optional
arguments are `water=normal`, `terrain=own` (keep the black terrain),
`light=night`, `distance=<units>`, `height=<units>` (how high the camera stands)
and `city=yes`, which stands a few lit towers on the map's largest coast and
points the camera at them.

A dialog cannot show in batch mode, which is why §6.4 validates first and clears
the old export itself. The first run on a fresh ModKit imports everything and
takes several minutes.

### 7.2 The test scene

`Dystopographika > Open test scene (for scale)` opens, in the editor, the landscape
of the mod named in the landscape editor: custom water, black terrain, night,
and a row of lit towers for the water to mirror. It is for working on the shader.
The Scene view is the camera, saving the shader redraws it, and the landscape in
the scene is still the mod's prefab, so making the landscape again updates it.
`RenderLandscape` with `city=yes` photographs a scene made of the same parts.
The window's "Make preview" button makes the landscape and then opens this scene
on it, for a look at a map before it is compiled. A dry map has no custom water,
and its one landscape is opened instead: by day and painted grey, as
`RenderLandscape` paints it, because black terrain at night shows nothing of its
shape, and with the towers on the city plane nearest the middle of the map, for
judging its heights against them.

- **The towers** go on the largest coast: level city plane as wide as the row,
  with the most open water to the south of it, counted up to 30 cells out. Of
  places with as much water, the one with the narrowest beach, and then the one
  nearest the middle of the map. The five on the land are the sizes of the game's
  own (1.3 to 5.2 units tall, 0.9 wide, storeys 0.03 apart; notes §3), so the
  scene doubles as a check of a landscape's heights.
- **The Scene view's camera is not ours to configure.** It keeps a picture of the
  scene's colours, which the mirror image needs, only if the project's render
  settings say so, and the ModKit's say no. Those settings are the ModKit's and
  are left alone. A render pass may ask for the picture instead, and URP then
  keeps one for the camera that the pass is drawn with. So while the test scene
  is the one open, a pass that does nothing but ask is added to the drawing of
  each Scene view, the way URP's manual describes ("Inject a render pass via
  scripting"). The scene once switched the project's setting on in memory
  instead, and twice that ended up saved in the ModKit's file. A file left that
  way is put right by hand, with the editor closed: `m_RequireOpaqueTexture: 0`
  in `modkit/Assets/Settings/URP-Balanced.asset`.
- **The light and the glow are stand-ins**, set by eye against pictures of the
  game, whose own lights and post-processing are not in the ModKit. They are two
  objects in the scene, "Sun" and "Glow", to adjust in the Inspector.
- **Compile and install closes the scene.** Unity's bundle build drops scenes that
  were never saved. Open it again from the menu. Changes made to Sun and Glow are
  lost.

## 8. Code structure and testing

```
Assets/Dystopographika/
  Editor/
    Heightmap.cs            # a grid of heights, and stretching it to 0…1
    HeightmapFile.cs        # §4.1: the PNG decoder, and the encoder for painted maps
    PaintedMap.cs           # §4.2: a map as a picture to paint on, and read back
    Resample.cs             # §4.3: block shrink, bilinear resize, terrain resolutions
    Smoothing.cs            # §4.3: Gaussian blur
    Specks.cs               # §4.3: fills small holes in the city plane
    Histogram.cs            # §3: the levels bar
    HeightCurve.cs          # §4.4, §4.5: band, two sides, knee
    Shore.cs                # §4.6
    TerrainHeights.cs       # §4.7: curve and shore applied, fitted to Unity's terrain
    BuildableGround.cs      # §5.4: which cells buildings may stand on
    Ripples.cs              # §5.6: the ripple texture
    Preview.cs              # §3: preview colours, coverage figures, thumbnail crop
    LandscapeSettings.cs    # the window's fields, what follows from them, cursor rules, problems, preset
    LandscapeBuilder.cs     # §6.2: terrain, materials, prefabs, thumbnail
    AssetFiles.cs           # writing an asset in place, and deleting one
    ModKitBridge.cs         # §6.2 step 7, §6.3, §6.4: everything that touches the ModKit
    ModLibrary.cs           # §3: the mods made in the project, and a name for a new one
    MakeLandscapeWindow.cs  # §3: the landscape editor, layout and input only
    LoadLandscapeWindow.cs  # §3: the list of mods to open
    Cli.cs                  # §7.1
    WaterTestScene.cs       # §7.2
  Shaders/
    Water.shader            # §5.6
  Tests/Editor/
    *Tests.cs
```

Two assembly definitions, both editor-only: the tool and its tests. The ModKit's
DLLs are referenced automatically, and the Addressables assemblies are named in
the asmdef.

The layers, from the bottom: calculation (the files from `Heightmap.cs` to
`Preview.cs` in the list, which write no assets); `LandscapeSettings`, which
turns the window's fields into the numbers those need; `LandscapeBuilder`, which
writes Unity assets; `ModKitBridge`, the only file that names a ModKit type; and
the window, `Cli` and the test scene on top, which only call down.

**Testing** follows `CLAUDE.md`: test first, all nontrivial logic covered. The
tests are Unity edit-mode tests, run headlessly by `pwsh tools/dev.ps1 test`.

- The calculation is unit-tested, down to PNG decoding against small files of
  every bit depth, colour type and row filter the decoder accepts.
- Making a landscape is integration-tested in the editor: a tiny landscape is
  built into a scratch mod folder, its heights, colliders and ModKit assets are
  read back, and it is built again to check that every id survived.
- The bridge is tested by compiling that mod for real and reading the exported
  `manifest.json`. Installing is tested against a temporary folder, never the
  game's Mods folder.
- The shader is tested by drawing it (§5.6).
- **Not tested:** the window, which is checked by eye, and `Cli`.

## 9. Fixed values and defaults

| Value | Is | Where |
|---|---|---|
| Build area at 100% | 50 units wide | `LandscapeSettings.BuildAreaSize` |
| Metres to a unit | 200 | `LandscapeSettings.MetresPerUnit` |
| Levels on a map with water | plane 0, water −0.062, sea bed −0.26 | `LandscapeSettings.WaterDrop`, `BedDrop` |
| Nearest the off-limits floor comes to city level | 0.05 units (10 m) | `LandscapeSettings.LeastFloorDepth` |
| Painted map tint | half the mark's colour, half the grey under it; a channel leading by 0.1 is a mark | `PaintedMap` |
| Preview size | at most 512 pixels | `Preview.MaxSize` |
| Thumbnail | 1024 × 512 | `Preview` |
| Terrain resolution | 33 to 4097, nearest to the picture | `Resample.TerrainResolution` |
| Terrain pixel error | 1 with water, Unity's 5 without | `LandscapeBuilder` |
| Water shader | queue 2900, mirror 0.4, smoothness 0.65 | `Water.shader` |
| Orientation | top of the picture is +z | `TerrainHeights` |

Defaults of the window's fields (`LandscapeSettings`): map size 400%, build area
100% of the map, limit off with a depth of 40 m, peak 4,000 m, lowest depth 400 m,
cursors at 0.4, 0.4 and 0.6, water on, smooth shores on, smoothing 1 pixel, edge
softness 0.01, speck limit 0.

## 10. Risks and open questions

- **The custom water is on undocumented ground.** The modding wiki covers the
  game's own shader and Unity's built-in materials, not custom shaders. Workshop
  mods ship them and they work, but one reports glitches under some weather
  presets (notes §10). Ours is written against the ModKit project's render
  settings, not the game's, which cannot be seen. Its mirror image needs the
  game's camera to keep its pictures of colours and depths. Without them the water
  still draws, and mirrors nothing. The landscape with normal water, one tick in
  the window, is the fallback.
- **Building anywhere has a price.** Small buildings spill onto the water until
  the player brushes them away (§5.3). The limit of §5.4 keeps them off it
  altogether, at the price of no building reaching over a shore.
- **The limit is seen in the game on one dry map only**, at a depth of one unit.
  A smaller depth brings the floor nearer the city. A map with water with the
  limit on is not seen at all. What the second terrain's collider costs the game
  in memory is not measured. On disk it is cheap: 68 KB in a 7 MB bundle.
- **Buildings over the water stand above it**, by 0.062 units (12 m), since the
  land came down to the level buildings stand on (§5.2). Unseen in the game.
- **Whether a saved city picks up a re-made landscape** is assumed from the ids
  (§6.3) and not confirmed in the game.
- **ModKit and game updates.** A ModKit update that changes `Compile` or the asset
  types breaks `ModKitBridge` at compile time. The game has changed how landscapes
  draw before (notes §2, §10). `PreCompileValidate`'s rules live in the DLL: its
  messages can be shown, its rules cannot be read.
- **Installing is delete, then copy.** A failure in between leaves no installed
  mod. Compile and install again puts it back.
- **PNG decoding is our own code.** It is tested against small files of every
  kind it accepts, and not against a wide range of real exports.
- **A deep outlier sets the depth scale.** `D` is where the single lowest pixel
  lands. If a few pits lie far below everything else, the rest of the low ground
  ends up at a small fraction of `D`. The bottom of the bar could be a low
  percentile and not the minimum.
- **The game's unknowns** are listed in notes §11, with a calibration landscape
  that would settle them.

## 11. Not built

- A packaged release. Installing is a folder copy (README).
- The calibration landscape (notes §11).
- Heightmaps that are not square, and Unity's RAW format.
- A buildable strip of water along the shore (§5.4).
- A control to flip or turn the map.
- Advisory checks before Make: plane coverage, asset size, the ModKit's own
  validation messages.
- Hillshading in the preview.
- More than one terrain, for very large maps.
- Publishing to the Steam Workshop, which stays with the ModKit's Mod Manager.
- A heightmap generator. It would hand this tool a 16-bit PNG and, if it likes, a
  `preset.json`.
