# Dystopographika

Turns a greyscale heightmap into a landscape mod for the city-building game
[Dystopika](https://store.steampowered.com/app/2379910/).

It is a Unity Editor package that adds one window to the Dystopika ModKit project.
You choose a PNG heightmap, say which heights are water and which are the flat ground
the city stands on, and press **Compile and install**. The landscape is then in the
game's list, with rippling water that mirrors the city.

## What you need

- Windows, and Dystopika, run at least once.
- The Dystopika ModKit, set up as the game's modding wiki describes: Unity
  2022.3.62f2 and the ModKit template project, opened once. The package is written
  for ModKit 1.2.2.
- A heightmap: a square PNG, 8-bit or 16-bit. Use 16-bit if you can. Flat land has
  few height levels to spare, and 8 bits leave it terraced.

## Install

There is no packaged release yet, so the package is copied in by hand.

1. Close Unity.
2. Copy the folder `modkit/Assets/Dystopographika` from this repository, with the
   `.meta` files in it, into the `Assets` folder of your ModKit project.
3. Open the project. **Dystopographika** is now in the menu bar.

To update, delete `Assets/Dystopographika` and copy the new one in. Your mods are in
folders of their own and are not touched.

## Make a landscape

1. Open **Dystopographika > New landscape** and **Browse** for the heightmap.
2. Look at the preview. Blue is under water, green is the city plane: the flat
   ground at the level buildings stand on. Everything else keeps its shape.
3. Drag the lines on the bar beside the preview until the picture is right. The bar
   shows how much of the map lies at each height, lowest at the bottom.
   - **plane start** and **plane end**: every height between them is flattened into
     the city plane.
   - **water**: everything lower is under water. Tick **Lock water to plane** to
     keep it at the plane start, so that everything lower than the city is water.

   A line that is moved pushes the others out of its way.
4. Set **Max height above plane** to how high the highest point should stand in the
   game, in metres. A map with no water also takes a depth for its lowest point.
5. Choose the **Map size** the landscape is for. The yellow square in the preview is
   the area the game lets you build on at that size. A 400% map also works at 100%
   and 200%, with the city on the middle of it.
6. Enter a **Mod name**. **Make preview** shows the landscape in the editor, with a
   few towers the sizes of the game's own to judge its heights by. Then press
   **Compile and install**.
7. Start Dystopika and create a city. The landscape is in the list under its name.

Every field has a tooltip that says what it does. The window keeps its settings, and
each mod keeps the ones it was last made with: **Dystopographika > Load existing
landscape mod** lists the mods made in the project, and a click on one opens it in
the editor as it was. Making a mod again replaces it in place and keeps its ids, so the
game takes it for the same landscape.

### When heights alone are not enough

The cursors divide the map by height, which cannot say "this low ground is city and
that low ground is river". For that, press **Export as a painted map**. It saves the
map as a picture: the heightmap in grey, tinted blue where it is under water and
green where it is city plane. Open it in any image editor and paint:

- **blue** over anything makes it water, and **green** makes it city plane,
  whatever its height;
- **grey** over a tint takes the mark away, and the grey is the height: black is
  the lowest point of the map and white the highest, as on the heightmap.

Save it as a 16-bit PNG and choose it with **Browse** in place of the heightmap.
The cursors still divide everything that has no tint, so they can be moved
afterwards without painting again.

A painted map exported before grey meant height everywhere (flat blue and green,
with mid-grey level with the city) is no longer read as it was painted. Export it
again from its heightmap.

### Where buildings can stand

By default buildings can stand anywhere on the map, over the water too, and the
game's own small buildings will. The game's Density Brush clears them. Tick
**Limit build area to terrain** to keep buildings to the city plane, everything
above it, and ground no deeper below it than the margin you set.

### Checking the scale before starting the game

**Dystopographika > Open test scene (for scale)** opens the landscape last made for
the mod named in the window, with a row of lit towers on it. The towers are the sizes
of the game's own, 260 to 1,040 m tall, so the hills can be judged against them. A
map with water is shown at night, with the towers on its largest coast. A dry map is
shown by day and in grey, so that its shape shows. Fly about in the Scene view: hold
the right mouse button and use W, A, S and D. **Make preview** in the window makes
the landscape and opens the same scene.

## Limits

- Square PNG heightmaps only.
- The custom water is a shader of our own, which the game's modding documentation
  does not cover. If it misbehaves, tick **Also make a version with normal water**:
  the mod then offers the same map with flat, still water as well.
- Publishing to the Steam Workshop is not part of the tool. Use the Mod Manager that
  comes with the ModKit.

## Develop

`CLAUDE.md` has the rules, the layout, the commands and the first-time setup. In
short: the Unity project lives in `modkit/`, which git ignores but for the package,
and `pwsh tools/dev.ps1 test` runs the tests in a headless Unity.

Unity lets one instance open a project, so the two ways of working take turns. With
the editor closed, `tools/dev.ps1` compiles and tests. With `modkit/` open in the
editor (Unity Hub > Add > Add project from disk), a changed script is compiled as
soon as the Unity window is clicked into, and errors show in its Console.

- [docs/design.md](docs/design.md): how the tool works, and why it is the way it is.
- [docs/dystopika-notes.md](docs/dystopika-notes.md): what we have found out about
  the game and its ModKit, with sources.

The ModKit itself is not in this repository, and must never be: its licence forbids
redistributing it.

## Licence

[MIT](LICENSE). It covers this package only. Dystopika and its ModKit are Voids
Within's and are no part of it.
