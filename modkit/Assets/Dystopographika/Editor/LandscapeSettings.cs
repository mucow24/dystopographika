using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Dystopographika
{
    /// <summary>
    /// The water a landscape has. A map with water gets the custom kind. On request the
    /// mod holds the same map a second time with the normal kind, and the player picks.
    /// </summary>
    public enum WaterKind
    {
        /// <summary>A flat, still surface drawn with Unity's own shader. Also stands for a dry map's one landscape.</summary>
        Normal,

        /// <summary>A rippling, reflective surface drawn with our shader.</summary>
        Custom,
    }

    /// <summary>
    /// Everything the landscape editor asks for. A copy is saved with each mod as
    /// its preset, so the window can pick up where it left off.
    /// </summary>
    [Serializable]
    public class LandscapeSettings
    {
        /// <summary>The three cursors on the levels bar, lowest first.</summary>
        public const int Water = 0, PlaneStart = 1, PlaneEnd = 2;

        /// <summary>The width of the game's build area at the 100% map size, in units.</summary>
        public const float BuildAreaSize = 50f;

        /// <summary>
        /// How many metres a unit is taken to be, which makes the 400% build area 20 km
        /// wide. The game states no scale. The Hamster Megacity mod models real towers
        /// at 200 m to a unit, and the game's own traffic cars are car-sized at it; the
        /// painted windows of its towers suggest less, 100 to 150.
        /// </summary>
        public const float MetresPerUnit = 200f;

        public static float Metres(float units) => units * MetresPerUnit;

        public static float Units(float metres) => metres / MetresPerUnit;

        /// <summary>A height as whole metres, written the same on every computer: "4,000 m".</summary>
        public static string MetresText(float metres) =>
            // Adding zero turns the "-0" that a small depth rounds to into "0".
            (Mathf.Round(metres) + 0f).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " m";

        /// <summary>The map sizes the game offers, as percentages.</summary>
        public static readonly int[] MapSizes = { 100, 200, 400 };

        public string heightmapPath = "";

        // The cursors, each from 0 (the heightmap's lowest point) to 1 (its highest).
        // The water starts at the plane start: everything lower than the city is water.
        public float water = 0.4f;
        public float planeStart = 0.4f;
        public float planeEnd = 0.6f;

        // On: the water cursor is the plane start, and moves only with it. Off: it is a
        // cursor of its own, somewhere below the plane start.
        public bool lockWaterToPlane;

        // The map size the landscape is made for, and how much of the map's width that
        // size's build area covers. The game never scales a landscape, it only widens
        // the build area, so the map is sized to suit one map size: by default the
        // largest, which also works at the smaller ones, on the middle of the map.
        public int mapSize = 400;
        public float buildAreaShare = 1f;

        // Metres, measured up and down from the city plane. The lowest depth shapes a
        // dry map only: with water, the sea bed lies at a fixed level. See BedDrop.
        public float peakHeightMetres = 4000f;
        public float lowestDepthMetres = 400f;

        public float smoothing = 1f;
        public int speckSize;
        public float knee = 0.01f;
        public bool waterPlane = true;

        // On: the shore is a short slope, and the coast runs smoothly between the
        // terrain's samples. Off: it is a cliff, and the coast follows the samples in
        // steps, which keeps features one sample wide. See Shore.
        public bool smoothShore = true;

        // Off: buildings may stand anywhere on the map. On: only on the city plane, on
        // everything above it, and on ground no more than the buildable depth below
        // it, in metres. That keeps the game's own small buildings from standing in
        // the air over a valley. See BuildableGround.
        public bool limitBuilding;
        public float buildableDepthMetres = 40f;

        // A map with water is one landscape, with our own rippling, mirroring water.
        // On: the mod also holds the same map with flat, still water, and the player picks.
        public bool normalWater;

        public string modName = "";
        public string author = "";
        public int version = 1;
        public int minorVersion;

        public string landscapeName = "";
        public string thumbnailPath = "";

        /// <summary>
        /// Where the Night City mod draws its roads and its water, and where its terrain
        /// lies under that water, in units above the level the game stands buildings on
        /// (y = 0). Measured from its meshes.
        /// </summary>
        public const float NightCityGround = 0.18f, NightCityWater = 0.118f, NightCitySeaBed = -0.08f;

        /// <summary>
        /// How far above the level buildings stand on the city plane is drawn. The game
        /// lets a building stand wherever a landscape's colliders are at that level, and
        /// ours has one flat sheet there under the whole map, as Night City has. So
        /// some buildings stand over the water, and with the land drawn at their level
        /// and the water below it those hover. The land is drawn a little higher, as
        /// Night City draws it, and the water between the two: every building is then
        /// sunk a little into what is drawn, and one over the water stands in it. A dry
        /// map has no water to stand in and is left alone.
        /// </summary>
        public float GroundLift => waterPlane ? NightCityGround : 0f;

        /// <summary>How far below the drawn city plane the water lies: the little that Night City's levels leave.</summary>
        public float WaterDrop => NightCityGround - NightCityWater;

        /// <summary>
        /// How far below the drawn city plane the sea bed lies: the little that Night
        /// City's levels leave. Nothing is built on the terrain, so the bed has no need
        /// to be deep, and a deep one made the water look like a canyon from above. On
        /// a dry map this is the heightmap's lowest point, at the lowest depth.
        /// </summary>
        public float BedDrop => waterPlane ? NightCityGround - NightCitySeaBed : Units(lowestDepthMetres);

        /// <summary>How far above the city plane the heightmap's highest point stands, in units.</summary>
        public float PeakRise => Units(peakHeightMetres);

        public string Folder => "Assets/" + modName;

        /// <summary>
        /// The name of the folder in a mod that holds its preset, and the name it had
        /// when the project was first spelt "Dystopographica".
        /// </summary>
        public const string PresetFolderName = "Dystopographika~", OldPresetFolderName = "Dystopographica~";

        string NewPresetFolder => Folder + "/" + PresetFolderName;

        /// <summary>Mods made under the old spelling keep their preset here until they are next made.</summary>
        string OldPresetFolder => Folder + "/" + OldPresetFolderName;

        /// <summary>Unity ignores folders ending in a tilde, so this one is never imported or bundled.</summary>
        public string PresetFolder =>
            Directory.Exists(OldPresetFolder) && !Directory.Exists(NewPresetFolder) ? OldPresetFolder : NewPresetFolder;

        public string PresetPath => PresetFolder + "/preset.json";

        public string DisplayName => string.IsNullOrWhiteSpace(landscapeName) ? modName : landscapeName;

        /// <summary>
        /// How much wider the build area is at a map size than at 100%. The percentage is
        /// its area, so the width grows by the square root: seen in the game, 200% is about
        /// 1.4 times as wide and 400% twice.
        /// </summary>
        public static float BuildAreaScale(int percent) => Mathf.Sqrt(percent / 100f);

        /// <summary>The width of the build area the map is made for, in units.</summary>
        public float BuildArea => BuildAreaSize * BuildAreaScale(mapSize);

        /// <summary>The build area's share of the map's width, kept to what a map can have: from 1% to all of it.</summary>
        public float BuildAreaFraction => Mathf.Clamp(buildAreaShare, 0.01f, 1f);

        /// <summary>
        /// The width of the whole map in the game, in units: wide enough that the build
        /// area is its share of it.
        /// </summary>
        public float WorldSize => BuildArea / BuildAreaFraction;

        /// <summary>
        /// What the landscapes tell the game. The flag is all or nothing: a map made for
        /// 200% has to allow 400% as well, and will show bare ground at its edges there.
        /// </summary>
        public bool AllowsLargerMapSizes => mapSize > 100;

        /// <summary>Every kind of water, in the order the game lists a mod's landscapes: ours first.</summary>
        public static readonly WaterKind[] WaterKinds = { WaterKind.Custom, WaterKind.Normal };

        /// <summary>
        /// The landscapes the mod holds, in the order the game lists them: the map with
        /// our own water, then with normal water if that is asked for. Or a single dry one.
        /// </summary>
        public List<WaterKind> Landscapes() =>
            !waterPlane ? new List<WaterKind> { WaterKind.Normal }
            : normalWater ? new List<WaterKind> { WaterKind.Custom, WaterKind.Normal }
            : new List<WaterKind> { WaterKind.Custom };

        /// <summary>The name the game lists a landscape under. Only the extra one with normal water says which it is.</summary>
        public string DisplayNameFor(WaterKind kind) =>
            waterPlane && kind == WaterKind.Normal ? DisplayName + " (normal water)" : DisplayName;

        /// <summary>What sets a landscape's asset files apart: "Landscape.prefab", "Landscape Custom Water.prefab".</summary>
        public static string FileSuffix(WaterKind kind) => kind == WaterKind.Custom ? " Custom Water" : "";

        public string PrefabPath(WaterKind kind) => $"{Folder}/Landscape{FileSuffix(kind)}.prefab";

        public string DefinitionPath(WaterKind kind) => $"{Folder}/Landscape Definition{FileSuffix(kind)}.asset";

        public void Write(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllText(path, ToJson());
        }

        /// <summary>The settings in a file, or null when there is no such file or it cannot be read.</summary>
        public static LandscapeSettings Read(string path)
        {
            try
            {
                return File.Exists(path) ? FromJson(File.ReadAllText(path)) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The value below which the map is under water. Nothing is, on a dry map.</summary>
        public float Waterline => waterPlane ? water : 0f;

        public HeightCurve Curve() =>
            new HeightCurve(planeStart, planeEnd, PeakRise, BedDrop, knee, water, waterPlane ? WaterDrop : 0f);

        /// <summary>
        /// The heightmap value from which buildings may stand: ground at or above it is
        /// within the buildable depth of the city plane. Zero when they may stand
        /// anywhere, which is also what a depth as deep as the map comes to.
        /// </summary>
        public float BuildableFrom => limitBuilding ? Curve().LowestValueWithin(Units(buildableDepthMetres)) : 0f;

        /// <summary>The nearest to city level the floor under ground that is off limits comes, in units (10 m).</summary>
        public const float LeastFloorDepth = 0.05f;

        /// <summary>
        /// How far under city level the floor lies that keeps buildings off ground that
        /// is off limits, in units: the buildable depth. A hole in the sheet is not
        /// enough to keep them off. Seen in the game, buildings go up where a landscape
        /// has no collider at all, and do not where the first collider under them is
        /// below city level. The game marks such ground with red crosses at that
        /// collider's height, so with the floor at the buildable depth the crosses show
        /// how far down building goes. The floor cannot be at city level itself, so
        /// with no depth to speak of it stays a little under.
        /// </summary>
        public float OffLimitsFloorDepth => Mathf.Max(Units(buildableDepthMetres), LeastFloorDepth);

        /// <summary>
        /// Moves one cursor to `value`. Cursors never cross, and none stops another: the
        /// one that is moved pushes whatever is in its way along with it. Water locked
        /// to the plane is not a cursor of its own. It goes wherever the plane start
        /// goes, which keeps "everything lower than the city is water", the usual wish.
        /// </summary>
        public void MoveCursor(int cursor, float value)
        {
            value = Mathf.Clamp01(value);
            if (cursor == Water)
            {
                if (lockWaterToPlane) return;
                water = value;
                planeStart = Mathf.Max(planeStart, water);
                planeEnd = Mathf.Max(planeEnd, planeStart);
                return;
            }

            if (cursor == PlaneStart)
            {
                planeStart = value;
                planeEnd = Mathf.Max(planeEnd, planeStart);
            }
            else
            {
                planeEnd = value;
                planeStart = Mathf.Min(planeStart, planeEnd);
            }
            water = lockWaterToPlane ? planeStart : Mathf.Min(water, planeStart);
        }

        /// <summary>Locks the water to the plane start, which brings it there, or lets it go where it is.</summary>
        public void LockWater(bool on)
        {
            lockWaterToPlane = on;
            if (on) water = planeStart;
        }

        /// <summary>The share of the map under water below which there is, in effect, none: a few stray pixels.</summary>
        public const float NoWaterToSpeakOf = 0.0001f;

        /// <summary>
        /// Water switched on with nothing under it gives a map with no water at all, which
        /// nobody wants. Given the share of the map that is under water, this puts a water
        /// cursor that has nothing below it back at the plane start, where everything
        /// lower than the city is water. It says whether it moved the cursor.
        /// </summary>
        public bool RaiseWaterOutOfTheDry(float waterFraction)
        {
            if (!waterPlane || water >= planeStart || waterFraction >= NoWaterToSpeakOf) return false;
            water = planeStart;
            return true;
        }

        /// <summary>
        /// A painted map was smoothed when it was exported. Smoothed again as it is made,
        /// it would come out more blurred than the heightmap it came from, and more so
        /// with every export. So when a painted map is chosen as the heightmap, this
        /// switches smoothing off. It says whether it did.
        /// </summary>
        public bool SmoothingOffForPaintedMap(Heightmap chosen)
        {
            if (chosen == null || !chosen.IsPainted || smoothing == 0f) return false;
            smoothing = 0f;
            return true;
        }

        /// <summary>The cursor a click at `value` should pick up.</summary>
        public int NearestCursor(float value)
        {
            float[] cursors = { water, planeStart, planeEnd };
            int nearest = waterPlane && !lockWaterToPlane ? Water : PlaneStart;
            for (int i = nearest + 1; i < cursors.Length; i++)
            {
                float distance = Mathf.Abs(value - cursors[i]), best = Mathf.Abs(value - cursors[nearest]);
                // Overlapping cursors are equally near. Above them, only the upper one can follow the pointer.
                if (distance < best || (distance == best && value > cursors[i])) nearest = i;
            }
            return nearest;
        }

        /// <summary>Reasons the landscape cannot be made yet, in words for the user. Empty when it can.</summary>
        public List<string> Problems(Heightmap source)
        {
            var problems = new List<string>();

            if (source == null) problems.Add("Choose a heightmap.");
            else if (source.Width != source.Height)
                problems.Add($"The heightmap is {source.Width} x {source.Height}. Only square heightmaps work for now.");

            if (!IsFolderName(modName))
                problems.Add("Enter a mod name. It becomes a folder name, so it cannot contain \\ / : * ? \" < > | [ ], "
                    + "begin or end with a space, begin with a dot, or end in a dot or a tilde.");
            else if (Directory.Exists(Folder) && !Directory.Exists(PresetFolder))
                problems.Add($"{Folder} already exists and was not made by this tool. Choose another mod name.");

            if (Array.IndexOf(MapSizes, mapSize) < 0) problems.Add("Map size must be 100, 200 or 400, the sizes the game offers.");

            if (!string.IsNullOrEmpty(thumbnailPath) && !File.Exists(thumbnailPath))
                problems.Add($"The thumbnail {thumbnailPath} is not there. Choose another, or clear it to use the preview.");

            // The window keeps these two in order. A preset written by hand, or by another
            // program, need not be. Written as "not all right" so that a NaN is caught too.
            if (!(water >= 0f && water <= 1f && planeStart >= 0f && planeStart <= planeEnd && planeEnd <= 1f))
                problems.Add("The water level, plane start and plane end must lie between 0 and 1, with the plane start no higher than the plane end.");
            if (!(peakHeightMetres >= 0f && lowestDepthMetres >= 0f && buildableDepthMetres >= 0f))
                problems.Add("The heights and depths cannot be negative.");
            return problems;
        }

        /// <summary>
        /// Whether a name can be the mod's folder: one that Windows can make, Unity
        /// imports and Addressables can build. Unity leaves out folders that begin with
        /// a dot or end in a tilde, and Addressables reads square brackets as "this
        /// part of that asset".
        /// </summary>
        static bool IsFolderName(string name) =>
            !string.IsNullOrWhiteSpace(name)
            && name == name.Trim()
            && !name.StartsWith(".") && !name.EndsWith(".") && !name.EndsWith("~")
            && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
            && name.IndexOfAny(new[] { '[', ']' }) < 0;

        public string ToJson() => JsonUtility.ToJson(this, true);

        public static LandscapeSettings FromJson(string json)
        {
            LandscapeSettings settings = JsonUtility.FromJson<LandscapeSettings>(json);
            JsonUtility.FromJson<InUnits>(json).MoveTo(settings);
            return settings;
        }

        /// <summary>The heights of a preset from before they were typed in metres: in units.</summary>
        [Serializable]
        class InUnits
        {
            public float peakHeight = -1f, lowestDepth = -1f, buildableDepth = -1f;

            public void MoveTo(LandscapeSettings settings)
            {
                if (peakHeight >= 0f) settings.peakHeightMetres = Metres(peakHeight);
                if (lowestDepth >= 0f) settings.lowestDepthMetres = Metres(lowestDepth);
                if (buildableDepth >= 0f) settings.buildableDepthMetres = Metres(buildableDepth);
            }
        }

        /// <summary>Saves the settings as the mod's preset.</summary>
        public void Save()
        {
            if (PresetFolder == OldPresetFolder) Directory.Move(OldPresetFolder, NewPresetFolder);
            Write(PresetPath);
        }

        /// <summary>The settings a mod was last made with, or null when it has none or they cannot be read.</summary>
        public static LandscapeSettings Load(string modName) => Read(new LandscapeSettings { modName = modName }.PresetPath);
    }
}
