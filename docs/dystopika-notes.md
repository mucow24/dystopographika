# Notes on Dystopika and its ModKit

What we have found out about the game, for anyone changing the tool. The tool's own
design is in [design.md](design.md).

Where a fact comes from is marked:

- **[docs]**: the ModKit's documentation, or the developer's video (see Sources).
- **[DLL]**: read from the ModKit's two compiled assemblies, template v1.2.2.
- **[WS]**: read from the files of landscape mods on the Steam Workshop.
- **[seen]**: seen in the game, with the date.
- **[code]**: read from the game's own build with Cpp2IL, with the build's date.

Everything here was true of the game at v1.7.11 and ModKit 1.2.2 (August 2026). A
game update can change any of it.

## 1. What a landscape mod is

From the docs page "Creating New Landscapes" and the DLL's field lists:

| Asset | Type | Fields **[DLL]** |
|---|---|---|
| Landscape prefab | Prefab | Root GameObject at (0,0,0). A child with `Terrain` and `TerrainCollider` (the TerrainData asset must be in the mod folder), or a mesh with `MeshCollider`. Anything else: a water plane, props. |
| Landscape Definition | `ModLandscapeDefinition` | `id`, `name`, `thumbnail` (Texture2D; the docs say a 1024 × 512 PNG), `landscapeResource` (an Addressables `AssetReference` to the prefab), `disableDefaultGridMesh`, `disableDefaultLandscape`, `allowLargerMapSizes` |
| Landscape Collection | `ModLandscapeCollection` | `landscapes[]` |
| Content Manifest | `ModContentManifest` | `Id` (a GUID string), `ModKitVersion`, `Name`, `Author`, `Version`, `MinorVersion`, `PreviewImage`, the collections, `includes[]` (must contain `Dystopika.BaseContent`) |

`disableDefaultGridMesh` hides the game's flat grid plane, and
`disableDefaultLandscape` its procedural mountains. The example landscape sets both.
A mod cannot carry scripts.

The game spawns the prefab at the centre of the city grid. It never scales it.

## 2. The grid, and where buildings may stand

- The build area is **50 × 50 units** at the 100% map size, centred on the origin
  **[docs]**. Buildings stand at **world y = 0**: "the buildable space always has to
  be right at world 0" **[docs]**.
- **Colliders decide where a building may stand, not what is drawn [seen
  2026-11-24]**. A building goes wherever a ray dropped on the landscape lands on a
  collider at y = 0. The same rule holds for the large buildings the player places
  and for the small ones the game fills in by itself (its "ground tiles").
- The game refuses a building whose footprint reaches past the edge of where it may
  stand **[seen]**. On a landscape whose terrain carries the collider, that makes a
  shore awkward to build against.
- **Below zero by any amount is refused for the small buildings [seen
  2026-11-25]**. A probe map with strips of different colliders: Unity's Plane
  mesh at y = 0 took small buildings on its southern half only, and on its
  northern half only when turned round. A ray dropped on that mesh lands at −5e-17
  north of its middle and +5e-17 south of it. A sheet at −0.007 took none, one at
  +0.007 was full, and a box collider with its top at exactly zero was full. Night
  City at 400% shows the same bare northern half.
- **No collider at all is not refused [seen 2026-12-02]**. On a map whose collider
  sheet had holes over 87% of it, buildings went up everywhere. What keeps them
  off is a collider below city level: the first one the ray meets.
- **Red crosses**. The game marks ground it refuses with a lattice of blinking red
  crosses, drawn at the height of the collider that refused it: over a flat one a
  unit down they were a unit down **[seen 2026-12-02]**. On a terrain collider that
  followed a sea bed, ground down to about 0.45 below the plane got crosses and
  ground from about 0.47 down got none **[seen, Miami]**; over the flat collider a
  unit down they showed all the same. The two observations are not reconciled.
- **The snapping guides are drawn 0.02 above the level a building stands on, and
  anything nearer the camera that writes depth hides them [code, experimental
  build of 2026-12-11]**. The update that adds snapping draws a grid of guide
  lines on the
  ground while the snapping key is held. `BuildingSnapWidget` draws it with the
  Shapes library: at the y of the building or prop being snapped plus a constant
  `GridLift` of 0.02, after the see-through things, with the depth test "less or
  equal". On the ground that y is the collider's, zero. So whatever a landscape
  draws more than 0.02 above the level buildings stand on buries the guides, if
  it writes depth. Solid ground does, and so does our water (`Water.shader`,
  `ZWrite On`). Reported from the game on 2026-12-12: no guides on our maps with
  water, then drawn 0.18 up (NYC, Miami, O'ahu, Chicago, Gibraltar); no guides on
  Night City's land; guides on our dry Mars Crater map, drawn at zero. Night
  City's author says they show on that mod's water, which we measured at 0.118
  (§6). That fits if its water writes no depth, which is Unity's default for a
  see-through Shader Graph material such as that one (render queue 2950,
  refraction on). The compiled shader was not read to confirm it. With the land
  of a map with water drawn at zero and its water below that, the guides show
  **[seen 2026-12-12]**. The class is not in the build of November 2026.
- The example's plateau is at y = +0.007 and takes buildings. Hills at +2 do not.
  The tolerance in between is not published and not measured.
- v1.7.0 (December 2025) listed a known issue: "Custom Landscapes with valleys
  below y:0 are not displaying correctly and being cut off due to a change in the
  world grid setup." No later note says it was fixed. Ground below zero has drawn
  on our own maps: a sea bed two units down was plain to see from above. Nobody
  has looked for the cut-off the note describes.
- The camera is not fenced in. On a big map you can look under the geometry
  (Pandaemonium's notes).
- The game's Density Brush (v1.7.0) paints the small buildings up or down, and
  clears them off water.

## 3. Scale: a unit is about 200 m

The game states no scale. Measured in its files on 2026-11-29:

- The Hamster Megacity mod models real towers at 200 m to a unit: Burj Khalifa is
  4.116 units tall and Merdeka 118 is 3.394. Its shipping container is a 20-foot
  one at that scale.
- The game's own traffic car is 0.0228 × 0.0094 units: 4.6 × 1.9 m.
- The stock towers are not to that scale. Their painted window rows are about 0.03
  units apart, which is 100 to 150 m to a unit if a row is a storey.
- Of the game's 140 stock towers, a tenth are under 1.3 units tall, a quarter under
  1.5, half under 2.6, three quarters under 3.9 and nine tenths under 5.2. The
  middle one is 0.9 wide (measured 2026-12-01).

The tool takes a unit to be 200 m. The build area is then 10, about 14.1 and 20 km
wide at 100, 200 and 400%.

## 4. Map sizes

- Added 2025-12-24: "select 100%, 200%, and 400% map size to increase the buildable
  area." The player chooses when creating a city. A landscape only says whether it
  allows the larger sizes.
- ModKit 1.1.1 added `Allow Larger Map Sizes`: "ensure your landscape fills the
  entire buildable space at those sizes otherwise it may have adverse effects on
  gameplay."
- **The percentage is the area [seen 2026-11-23]**. A landscape exactly 50 units
  wide fills the 100% build area. At 200% and 400% the build area grows around it
  to about 1.4 times and about 2 times its width: 50, 70.7 and 100 units. These are
  by eye. They agree with the volumetric light budget, which went from 4096 to
  16384 for the large sizes (v1.7.7), and with Night City's terrain, which doubled
  in width for 400%.
- **The flag is all or nothing [seen]**. With it off, the create-city screen does
  not offer 200% or 400%. With it on it offers both, so a map made for 200% cannot
  refuse 400%.
- **[WS]** Landscapes made for 400% are 384 to 550 units across: Night City 384,
  Isla Salvación 450 (3 × 3 tiles of 150), Triple River 500, Post Nuclear 550.

## 5. The example landscape, measured

The template's `ExampleMod/Example Landscape/Example Internal Landscape` ("River
Valley"), parsed with UnityPy:

| Property | Value |
|---|---|
| Terrain footprint | 100 × 100 units, placed at (−50, −1, −50) under a root at the origin |
| Heightmap | 2049 × 2049, 0.0488 units to a cell |
| Height scale (terrain `size.y`) | 600, Unity's default. One int16 step is 600/32766 ≈ 0.018 units |
| Plateau | world y = **+0.0071**, and it works; 71.5% of the 50 × 50 grid |
| River | down to world −1.0; 13% of the grid |
| Hills | up to +6.6 inside the grid, +17.9 on the terrain |
| Water | Unity's built-in Plane scaled × 10 at y = −0.69, URP/Lit, teal (0.23, 0.59, 0.55), smoothness 0.07, opaque |
| Terrain material | `Black.mat`, URP/Lit, black; no terrain layers; not drawn instanced; `heightmapPixelError` 5 |
| Colliders | the terrain's own and the water's own |
| Thumbnail | 800 × 450 PNG (the docs say 1024 × 512), Read/Write enabled |

The look of a Dystopika landscape is near-black geometry under fog. Texture detail
barely reads, as the developer says in the video.

## 6. How the Night City mod does it

From the mod's bundle (Cyberpunk District v1.38), opened with Unity's own tools on
2026-11-23 and 2026-11-24.

**Colliders.** The terrain's collider is switched off, and the water's too. A
separate invisible flat plane at y = 0, 340 units wide and named "Buildable Plane",
takes their place. In the first of the mod's three landscapes it is the only
collider switched on; the other two also switch on the collider of a flat concrete
slab under the city. The mod's change notes on Steam tell how it got there:

- v1.3.2 (2025-07): "Optimized buildable areas using collider zones on concrete
  layers". Land only.
- v1.3.5 (2025-09-21): "Enabled building on both water and land". The flat plane.
- v1.3.6 (2025-09-27): "Disable building on water for NCT3 to prevent ground tiles
  from appearing on water". The plane switched off again in one landscape.
- v1.38 (2026-05): the plane is back in all three, and the notes say "Use Ground
  Building Remover Tool for cleaner water areas".

So the mod has no trick that keeps the small buildings on land. Its author lets
them spawn on the water and tells players to clear them by hand.

**Levels.** Everything the mod draws in the city lies a little above the level
buildings stand on. Measured from its meshes: the collider sheet is at y = 0.000
exactly; the concrete slab under the city runs from 0.000 to 0.100; the roads are
mostly at 0.18 and higher; the water is at 0.118; the terrain under the water lies
at about −0.08, and elsewhere wanders between about −0.1 and +0.15. So every
building is sunk 0.1 to 0.2 into what is drawn, on land and on water alike, and a
small building over the water stands in it. The tool drew its land and water at
these levels until December 2026, when the game's snapping guides turned out to
be buried under anything drawn that high (§2). It now draws its land at zero and
keeps only the distances between these levels.

**Water.** A low-poly mesh about 370 × 319 units, drawn with "UberStylizedWater", a
third-party Shader Graph shader compiled into the mod. So a custom shader in a mod
bundle runs in the game.

- The mirrored buildings come from a script. An object named "PlanarReflection"
  carries `PlanarReflectionVolume`, a class from the same asset pack, which renders
  the scene a second time, mirrored. A mod cannot carry scripts and the reflections
  are real in the game, so the game's own build must contain that class. Nothing
  documents this, and the tool does not rely on it.
- There are no reflection probes in the mod.
- The water's material has the shader's refraction, caustics and depth colouring
  switched on, and sits in render queue 2950. Those features read the camera's
  picture of the scene's colours and of its depths. The author would hardly have
  left them on if the game kept neither picture, so the game very likely keeps
  both. The tool's own mirror image rests on that, and it is seen working in the
  game.

## 7. A compiled mod

**[WS]** Every subscribed mod has this layout:

```
<Mods>/<ModName>/
  manifest.json
  preview.png                          # the mod's thumbnail
  <landscapeId>.png                    # one for each landscape definition
  StandaloneWindows64/
    catalog_1.json, catalog_1.hash     # the Addressables content catalog
    modcontent_.bundle                 # everything labelled mod_content (LZ4)
    shaders_<manifestId>_unitybuiltinshaders.bundle   # only if package or built-in shaders are used
```

`manifest.json` (Triple River, verbatim):

```json
{
 "Id": "ea7c8428-7aed-4fb9-be4e-98058f6d460b",
 "Name": "Triple River",
 "Author": "DF",
 "Version": 1,
 "MinorVersion": 0,
 "Timestamp": "2026-7-17--14-36-08",
 "ModKitVersion": 4,
 "Features": { "Landscapes": [ { "Id": "triple-river", "Name": "Double River", "AllowLargeMapSizes": true } ] },
 "LocalInstallPath": ""
}
```

The catalog's internal ids are `{Dystopika.ModKit.Root}\<ModName>\StandaloneWindows64\...`,
so the installed folder's name has to be the mod's Name at compile time. Saved
cities refer to the manifest's GUID and to landscape ids, so both must stay the
same from one version of a mod to the next. Terrain-only landscape mods are 4 to
17 MB.

## 8. What the ModKit's Compile and Export do **[DLL]**

`Neo3.ModKit.Public.Editor.ModKitCompiler.Compile(ModKitAuthorConfig config, ModContentManifest manifest)`
is `public static`. In order, it:

1. Activates the `Dystopika Modding` Addressables profile and sets its `ModName`
   variable to `manifest.Name`.
2. Shows an overwrite dialog if `Assets/Export~/<Name>` exists and
   `config.IgnoreOverwriteWarnings` is false. The template's
   `Default ModKit Author Config.asset` has it true.
3. Runs `PreCompileValidate` over the manifest tree, and on problems shows
   `EditorUtility.DisplayDialog("Compiler Validation Failed!", ..., "Compile Anyway", "Cancel")`.
   The rules are in the DLL and are not readable.
4. Clears `Assets/Export~/<Name>`.
5. Calls `AddressableAssetSettings.BuildPlayerContent(out result)` and logs
   "Successfully Compiled Mod!" or "Mod Build failed! Error: ...".
6. Writes `manifest.json`: `ModKitVersion` 4, a timestamp, and
   `Features.Landscapes` from the collection. Each landscape's thumbnail is read
   with `Texture2D.EncodeToPNG`, so thumbnails must be imported readable.
7. Writes `preview.png` and a `<landscapeId>.png` for each landscape.
8. Restores the previous profile.

The ModKit's Creation Wizard does this before it calls Compile, so a tool that calls
Compile itself has to as well: set `ShaderBundleNaming = Custom` and
`ShaderBundleCustomNaming = "shaders_" + manifest.Id`; remove every entry from every
Addressables group; make sure `manifest.includes` holds the `Dystopika.BaseContent`
include; and `CreateOrMoveEntry(folderGuid, DefaultGroup)` with
`SetLabel("mod_content", true)` for the manifest's folder and for each include's.

Export is a folder copy: clear `<Mods>/<Name>`, then copy `Assets/Export~/<Name>`
into it. `ModKitPathHelper` has `GetLocalInstallationPath()`,
`GetModCompileLocation(name)` and `GetModInstallLocation(name)`, and
`ModKitEditorHelper.ShowLocalModInstallLocation()` opens the Mods folder.

Addressables in the template: the profile `Dystopika Modding`,
`Local.BuildPath = [Application.dataPath]/Export~/[ModName]/[BuildTarget]`,
`Local.LoadPath = {Dystopika.ModKit.Root}/[ModName]/[BuildTarget]`, remote catalog
on, one group "Mod Content", packed together by label, LZ4, label `mod_content`.

A new `ModLandscapeDefinition` carries the placeholder id
`custom-landscape-definition`, the same in every mod.

## 9. Toolchain and locations

| Item | Value |
|---|---|
| ModKit | v1.2.2 (2026-08-04). The template's `ProjectVersion.txt` names Unity 2022.3.62f2; the game is built with 2022.3.62f3 |
| Packages in the template | Addressables 1.22.3, URP 14.0.12, the Unity Test Framework |
| ModKit code | Two DLLs in `Assets/Plugins`, no sources. The EULA forbids redistributing the ModKit |
| Render settings | The template's URP asset is `URP-Balanced`, which keeps no picture of the scene's colours ("Opaque Texture" off). The game's own settings are not in the ModKit |
| Game | Steam app 2379910: `<Steam library>\steamapps\common\Dystopika` |
| Installed mods | `%USERPROFILE%\AppData\LocalLow\Voids Within\Dystopika\Mods\<Name>` |
| Workshop mods | `<Steam library>\steamapps\workshop\content\2379910\<id>` |
| Workshop upload | The "Dystopika Mod Manager" app that comes with the template. Manual, with Steam running |

## 10. Other things mod authors report

- River Valley's users saw its river go flat after a game update.
- Isla Salvación's notes: custom water shaders misbehave in the "Clear" weather
  preset; placement is touchy on small pads. It uses nine terrains, 3 × 3.
- The Night City author tells subscribers to re-subscribe to receive landscape
  updates. Whether a saved city picks up a rebuilt landscape by its id is not
  confirmed.
- Snow uses a stencil that only the game's own PBR shader writes, so a terrain
  drawn with another shader gets no snow.

## 11. Not known, and a way to find out

- The exact width of the build area at 200% and 400%. It is known by eye only.
- How far above or below y = 0 a collider can be and still take a building, and
  how the game decides where to draw red crosses.
- How far the fog hides the edge of a map.
- How the custom water looks under each weather preset.

A calibration landscape would answer the first three in one game session. It is
not built. The plan: a flat plane 600 units square with a 5-unit checker and
labelled rings at half-widths 25, 35.4, 50, 70.7, 100, 141 and 200, to read where
the out-of-bounds shading starts at each map size; a staircase of terraces at
±0.02, ±0.05, ±0.1, ±0.25, ±0.5, ±1 and ±2, to try a building on each; and distance
markers every 50 units.

## Sources

- ModKit docs (Confluence, space DYSMOD): [Creating New Landscapes](https://voidswithin.atlassian.net/wiki/spaces/DYSMOD/pages/170950658), [ModKit Release Archive](https://voidswithin.atlassian.net/wiki/spaces/DYSMOD/pages/102989870), [Unity Asset Bundles](https://voidswithin.atlassian.net/wiki/spaces/DYSMOD/pages/105381907), [Mod Content Manifest](https://voidswithin.atlassian.net/wiki/spaces/DYSMOD/pages/105250852), [Distributing Your Mod](https://voidswithin.atlassian.net/wiki/spaces/DYSMOD/pages/105218060), [Mod Manager](https://voidswithin.atlassian.net/wiki/spaces/DYSMOD/pages/105054261), [Getting Started](https://voidswithin.atlassian.net/wiki/spaces/DYSMOD/pages/102924696), [Your First Mod](https://voidswithin.atlassian.net/wiki/spaces/DYSMOD/pages/104824845), [Legal](https://voidswithin.atlassian.net/wiki/spaces/DYSMOD/pages/231800833), [Textures and Materials](https://voidswithin.atlassian.net/wiki/spaces/DYSMOD/pages/105545802). A PDF export of the landscapes page may be kept locally in `docs/reference/`, which git ignores because the page is Voids Within's.
- Video tutorial "Adding Custom Landscapes" (Loom, 20 minutes, October 2025): https://www.loom.com/share/ab750e1851d5481c9aa3820e22a80fd0. The source of the 50 × 50 grid and the y = 0 rule.
- Steam news (app 2379910): "v1.5 Meditations" (2025-06-21, landscapes beta), "v1.6 Expanded Mod Support" (2025-10-09), "v1.7.0" (2025-12-03, the sub-zero known issue, the Density Brush), "New! Larger Map Sizes" (2025-12-24), "v1.7.7 ModKit Improvements" (2026-02-24), "v1.7.8" (2026-04-16, Mod Debug Tools), "v1.7.11" (2026-08-03, ModKit 1.2.2).
- Workshop landscape mods inspected on disk: [Cyberpunk District / Night City](https://steamcommunity.com/sharedfiles/filedetails/?id=3481319601), [Triple River](https://steamcommunity.com/sharedfiles/filedetails/?id=3766383201), [Davy Jones](https://steamcommunity.com/sharedfiles/filedetails/?id=3548824423), [Nueva Isla Salvación](https://steamcommunity.com/sharedfiles/filedetails/?id=3670290023), [Post Nuclear](https://steamcommunity.com/sharedfiles/filedetails/?id=3676046488). Descriptions also read for [River Valley](https://steamcommunity.com/workshop/filedetails/?id=3481713968), [Pandaemonium](https://steamcommunity.com/sharedfiles/filedetails/?id=3665751575) and [Hamster Off-Grid](https://steamcommunity.com/sharedfiles/filedetails/?id=3610175803).
- Cyberpunk District's change notes, read 2026-11-24 for the history of its colliders: https://steamcommunity.com/sharedfiles/filedetails/changelog/3481319601
- ModKit template v1.2.2: `Assets/Plugins/Neo3.ModKit.Public*.dll` read with System.Reflection.Metadata; the example landscape parsed with UnityPy.
- The game's own code, Steam branch `experimental`, build 27321910 of 2026-12-11: class layouts and method bodies dumped with Cpp2IL 2022.1 (`--output-as diffable-cs` and `isil`). The game is an IL2CPP build, so this is the only way to read it. Read for the snapping guides: `Neo3.Game.Cursor.Snapping.BuildingSnapWidget` (`GridLift`, `LayoutGrid`, `DrawShapes`).
- Unity: [EditorUtility.DisplayDialog](https://docs.unity3d.com/ScriptReference/EditorUtility.DisplayDialog.html).
