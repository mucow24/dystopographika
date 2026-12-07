using System;
using System.Globalization;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dystopographika
{
    /// <summary>
    /// Entry points for headless runs, for example:
    /// pwsh tools/dev.ps1 run Dystopographika.Cli.Make preset=C:\maps\preset.json
    /// Arguments are name=value pairs. A preset is the settings file the window saves
    /// with each mod, in [mod folder]/Dystopographika~/preset.json. A relative path is
    /// taken from the Unity project's folder.
    ///
    /// These are thin wrappers for use while developing, and no test runs them.
    /// </summary>
    public static class Cli
    {
        /// <summary>Logs what the tool sees of the ModKit. A quick check that an install is wired up.</summary>
        public static void Info()
        {
            Debug.Log("[Dystopographika] Mods folder: " + ModKitBridge.ModsFolder);
        }

        /// <summary>Makes the landscape a preset describes. Arguments: preset.</summary>
        public static void Make()
        {
            LandscapeSettings settings = Preset();

            LandscapeBuilder.Make(settings, HeightmapFile.Load(settings.heightmapPath));

            Debug.Log("[Dystopographika] Made the landscape in " + settings.Folder);
        }

        /// <summary>
        /// Makes, compiles and installs the mod a preset describes. Arguments: preset, and
        /// optionally install, a folder to use in place of the game's Mods folder. The mod
        /// goes into a folder of its own name inside it.
        /// </summary>
        public static void CompileAndInstall()
        {
            LandscapeSettings settings = Preset();
            string installFolder = Path.Combine(Argument("install", ModKitBridge.ModsFolder), settings.modName);

            LandscapeBuilder.CompileAndInstall(settings, HeightmapFile.Load(settings.heightmapPath), installFolder);

            Debug.Log("[Dystopographika] Installed the mod in " + installFolder);
        }

        /// <summary>Writes the window's preview of a preset to a PNG file. Arguments: preset, out.</summary>
        public static void RenderPreview()
        {
            LandscapeSettings settings = Preset();
            Heightmap source = LandscapeBuilder.Marked(HeightmapFile.Load(settings.heightmapPath).Normalized(), settings);
            Heightmap unfilled = LandscapeBuilder.PreviewMap(source, settings.smoothing, Preview.MaxSize);
            Heightmap map = LandscapeBuilder.WithoutSpecks(unfilled, source.Width, settings);

            var picture = new Texture2D(map.Width, map.Height, TextureFormat.RGBA32, false);
            picture.SetPixels32(Preview.Paint(map, settings.Waterline, settings.planeStart, settings.planeEnd, unfilled, settings.BuildableFrom));
            File.WriteAllBytes(Argument("out"), picture.EncodeToPNG());

            float onPlane = Preview.PlaneFraction(map, settings.planeStart, settings.planeEnd, settings.BuildAreaFraction);
            Debug.Log($"[Dystopographika] Wrote the preview. The city plane covers {onPlane:P0} of the {settings.mapSize}% build area.");
        }

        /// <summary>
        /// Photographs a made landscape from above and to the south, so its shape can be
        /// checked without starting the game. The terrain is painted light grey in place
        /// of its black material; the water keeps its own. Arguments: mod, out, and
        /// optionally water, "normal" to show the version with normal water, where the
        /// mod has one; terrain, "own" to keep the terrain black as the game shows it;
        /// light, "night" for dim,
        /// even light with nothing to reflect, closer to the game than a sunny day;
        /// distance, how far back the camera stands in units (default 120); height, how
        /// high it stands (default 0.6 of the distance; much more looks down from above); and city,
        /// "yes" to stand a few lit towers on the map's largest coast and point the camera
        /// at them, to see what the water makes of a city. WaterTestScene opens much the
        /// same scene in the editor, to move about in.
        /// </summary>
        public static void RenderLandscape()
        {
            LandscapeSettings made = LandscapeSettings.Load(Argument("mod")) ?? new LandscapeSettings();
            float buildArea = made.BuildArea;
            // The map with our own water, unless the other is asked for or the map is dry.
            // A dry map has no such file. The saved settings cannot say: on a painted
            // map the picture decides whether there is water.
            bool custom = Argument("water", "custom") != "normal" && File.Exists(WaterTestScene.PrefabPath(Argument("mod"), WaterKind.Custom));
            WaterKind kind = custom ? WaterKind.Custom : WaterKind.Normal;
            string path = WaterTestScene.PrefabPath(Argument("mod"), kind);
            GameObject prefab = WaterTestScene.Prefab(Argument("mod"), kind);
            float distance = float.Parse(Argument("distance", "120"), CultureInfo.InvariantCulture);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject landscape = UnityEngine.Object.Instantiate(prefab);
            var grey = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            grey.SetColor("_BaseColor", new Color(0.7f, 0.7f, 0.7f));
            var terrain = landscape.GetComponentInChildren<Terrain>();
            if (Argument("terrain", "grey") != "own")
            {
                terrain.materialTemplate = grey;
                // Instanced terrain is drawn by Unity's terrain shader only.
                terrain.drawInstanced = false;
            }

            // The build area the map was made for, around the origin, for scale.
            var yellow = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            yellow.SetColor("_BaseColor", Color.yellow);
            for (int side = 0; side < 4; side++)
            {
                GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bool alongX = side < 2;
                float offset = side % 2 == 0 ? -buildArea / 2 : buildArea / 2;
                bar.transform.position = alongX ? new Vector3(0f, 0.2f, offset) : new Vector3(offset, 0.2f, 0f);
                bar.transform.localScale = alongX ? new Vector3(buildArea, 0.4f, 0.4f) : new Vector3(0.4f, 0.4f, buildArea);
                bar.GetComponent<MeshRenderer>().sharedMaterial = yellow;
            }

            bool night = Argument("light", "day") == "night";
            WaterTestScene.AddLight(night);
            if (night) WaterTestScene.AddGlow();
            Vector3 subject = Argument("city", "no") == "yes" ? WaterTestScene.StandTowers(landscape) : Vector3.zero;
            float height = float.Parse(Argument("height", (distance * 0.6f).ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
            Camera camera = WaterTestScene.AddCamera(subject, distance, height);

            var target = new RenderTexture(1280, 720, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            File.WriteAllBytes(Argument("out"), picture.EncodeToPNG());
            RenderTexture.active = null;

            TerrainData data = terrain.terrainData;
            Debug.Log($"[Dystopographika] Rendered {path}. Terrain size {data.size}, resolution {data.heightmapResolution}, "
                + $"corner at {terrain.transform.position}, bounds {data.bounds.size}.");
        }

        static LandscapeSettings Preset()
        {
            string path = Argument("preset");
            return LandscapeSettings.Read(path) ?? throw new ArgumentException($"There is no preset at {path}, or it cannot be read.");
        }

        static string Argument(string name, string fallback = null)
        {
            foreach (string argument in Environment.GetCommandLineArgs())
                if (argument.StartsWith(name + "=")) return argument.Substring(name.Length + 1);
            return fallback ?? throw new ArgumentException($"Missing command line argument {name}=<value>.");
        }
    }
}
