using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Dystopographika
{
    /// <summary>
    /// A scene for looking at a made landscape in the editor, and for working on the
    /// custom water: the landscape at night, with a few lit towers on a coast for the
    /// water to mirror. A dry map is shown by day and painted grey, with the towers
    /// on its city plane, for checking its heights against them. The Scene view
    /// is the camera to move about with. Saving the shader redraws it, and making the
    /// landscape again updates it, because the landscape in the scene is still the
    /// mod's prefab. Cli.RenderLandscape photographs a scene made of the same parts.
    ///
    /// The scene is never saved, and compiling a mod closes it: Unity's bundle build
    /// drops scenes that have no file. The menu item opens it again.
    /// </summary>
    public static class WaterTestScene
    {
        [MenuItem("Dystopographika/Open test scene (for scale)")]
        static void OpenFromMenu()
        {
            string mod = MakeLandscapeWindow.ModName();
            try
            {
                MadeLandscape(mod);
            }
            catch (FileNotFoundException problem)
            {
                EditorUtility.DisplayDialog("Test scene", problem.Message, "OK");
                return;
            }
            if (MayReplaceTheOpenScene()) Show(mod);
        }

        /// <summary>
        /// Whether the open scene may go: asks to save it if it has changes. The test
        /// scene itself is never saved, so with that one open there is nothing to ask.
        /// </summary>
        public static bool MayReplaceTheOpenScene() =>
            SceneManager.GetActiveScene().handle == SessionState.GetInt(OpenScene, 0) || EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();

        /// <summary>Opens the test scene for a mod, as Open does, and points the Scene view at its towers.</summary>
        public static void Show(string mod)
        {
            Vector3 towers = Open(mod);

            SceneView view = SceneView.lastActiveSceneView;
            if (view == null) return;
            view.sceneLighting = true;
            // Always Refresh, or the ripples only move while the camera does.
            view.sceneViewState.fxEnabled = true;
            view.sceneViewState.showImageEffects = true;
            view.sceneViewState.alwaysRefresh = true;
            // From the south, looking a little down at the towers across the water.
            view.LookAt(towers + Vector3.up * 1.5f, Quaternion.Euler(12f, 0f, 0f), 6f);
        }

        /// <summary>
        /// Replaces the open scene with the test scene for a mod's landscape, the one
        /// with the custom water or else its dry one, and returns where the towers
        /// stand. Throws FileNotFoundException, with a message fit to show, when the
        /// mod has no made landscape.
        /// </summary>
        public static Vector3 Open(string mod)
        {
            GameObject prefab = MadeLandscape(mod);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var landscape = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (landscape.transform.Find("Water") != null)
            {
                AddLight(night: true);
                AddGlow();
            }
            else
            {
                // Black terrain at night shows nothing of its shape, and a dry map has no water to light.
                PaintGrey(landscape.GetComponentInChildren<Terrain>());
                AddLight(night: false);
            }
            Vector3 towers = StandTowers(landscape);
            AddCamera(towers, distance: 17f, height: 4.5f);
            SessionState.SetInt(OpenScene, SceneManager.GetActiveScene().handle);
            return towers;
        }

        public static string PrefabPath(string mod, WaterKind kind) => new LandscapeSettings { modName = mod }.PrefabPath(kind);

        /// <summary>The landscape to show for a mod: the one with the custom water, or a dry map's only one.</summary>
        static GameObject MadeLandscape(string mod)
        {
            if (!string.IsNullOrWhiteSpace(mod))
            {
                var custom = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(mod, WaterKind.Custom));
                if (custom != null) return custom;
            }
            return Prefab(mod, WaterKind.Normal);
        }

        /// <summary>
        /// Paints a terrain in the scene light grey in place of its black material, so
        /// that light shows its shape. The mod's own files are not touched.
        /// </summary>
        public static void PaintGrey(Terrain terrain)
        {
            var grey = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            grey.SetColor("_BaseColor", new Color(0.7f, 0.7f, 0.7f));
            terrain.materialTemplate = grey;
            // Instanced terrain is drawn by Unity's terrain shader only.
            terrain.drawInstanced = false;
        }

        /// <summary>A mod's made landscape with the given water.</summary>
        public static GameObject Prefab(string mod, WaterKind kind)
        {
            if (string.IsNullOrWhiteSpace(mod)) throw new FileNotFoundException("There is no mod name. Enter one in the landscape editor and make the landscape first.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(mod, kind));
            if (prefab != null) return prefab;
            throw new FileNotFoundException(kind == WaterKind.Custom
                ? $"The mod \"{mod}\" has no made landscape with the custom water. Make the landscape first, with Water switched on."
                : $"The mod \"{mod}\" has no made landscape at {PrefabPath(mod, kind)}. Make the landscape first.");
        }

        /// <summary>One light from above and to one side. At night it is faint, the light from all round is dim and even, and there is no sky to reflect: closer to the game than a sunny day.</summary>
        public static void AddLight(bool night)
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = night ? 0.05f : 1.3f;
            if (night)
            {
                var ambient = new SphericalHarmonicsL2();
                ambient.AddAmbientLight(new Color(0.06f, 0.06f, 0.08f));
                RenderSettings.ambientMode = AmbientMode.Custom;
                RenderSettings.ambientProbe = ambient;
                RenderSettings.reflectionIntensity = 0f;
                RenderSettings.skybox = null;
            }
            sun.shadows = LightShadows.Soft;
            // By day from the side, so that the shape of the land shows. At night from
            // nearly overhead: seen from above in the game, the water glints all over,
            // which only light coming down steeply does.
            sun.transform.rotation = Quaternion.Euler(night ? 78f : 35f, 40f, 0f);
        }

        /// <summary>
        /// Has bright things glow (bloom), as the game does: there, each glint on the
        /// water has a halo. The game's own settings are not in the ModKit, so these
        /// are set by eye against pictures of the game.
        /// </summary>
        public static void AddGlow()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            Bloom bloom = profile.Add<Bloom>();
            bloom.threshold.Override(0.8f);
            bloom.intensity.Override(2.5f);
            bloom.scatter.Override(0.75f);
            var glow = new GameObject("Glow").AddComponent<Volume>();
            glow.isGlobal = true;
            glow.sharedProfile = profile;
        }

        /// <summary>
        /// A camera to the south of a place, looking at it, under a dark sky. It keeps the
        /// pictures of the scene that the custom water looks things up in.
        /// </summary>
        public static Camera AddCamera(Vector3 subject, float distance, float height)
        {
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.position = subject + new Vector3(0f, height, -distance);
            camera.transform.LookAt(subject);
            UniversalAdditionalCameraData pictures = camera.GetUniversalAdditionalCameraData();
            pictures.requiresColorOption = CameraOverrideOption.On;
            pictures.requiresDepthOption = CameraOverrideOption.On;
            // For the glow, where the scene has one.
            pictures.renderPostProcessing = true;
            camera.fieldOfView = 40f;
            camera.farClipPlane = 5000f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.06f, 0.08f);
            return camera;
        }

        // The Scene view's camera is not ours to configure. It keeps a picture of the
        // scene's colours only if the project's render settings say so, and the ModKit's
        // do not, so the water would mirror nothing there. Those settings are the
        // ModKit's and are left alone. A render pass may ask for the picture, though,
        // and URP then keeps one for the camera that the pass is drawn with. So a pass
        // that does nothing but ask is added to the drawing of each Scene view, the way
        // URP's manual describes ("Inject a render pass via scripting"), for as long as
        // the test scene is the one that is open.
        class AsksForAPictureOfTheScene : ScriptableRenderPass
        {
            public AsksForAPictureOfTheScene()
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
                ConfigureInput(ScriptableRenderPassInput.Color);
            }

            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData) { }
        }

        static readonly ScriptableRenderPass AsksForThePicture = new AsksForAPictureOfTheScene();

        // Which scene is the test scene: its handle, which Unity keeps for as long as
        // the editor is open, through the reloads of the scripts that forget the rest.
        const string OpenScene = "Dystopographika.WaterTestScene.OpenScene";

        // Unity forgets who was listening whenever it reloads the scripts.
        [InitializeOnLoadMethod]
        static void Listen() => RenderPipelineManager.beginCameraRendering += KeepAPictureOfTheScene;

        static void KeepAPictureOfTheScene(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.SceneView || UniversalRenderPipeline.asset == null) return;
            if (SceneManager.GetActiveScene().handle != SessionState.GetInt(OpenScene, 0)) return;
            // URP draws a Scene view with the project's own renderer.
            UniversalRenderPipeline.asset.scriptableRenderer.EnqueuePass(AsksForThePicture);
        }

        // The coast is looked for on a grid of cells this many units wide.
        const float Cell = 1f;
        // The towers need level land this many cells to either side of their middle.
        const int HalfWidth = 4;
        // Open water counts up to this many cells out. Past that one coast is as large as another.
        const int FarEnough = 30;
        // The shore between the city plane and the water may be this many cells wide.
        const int WidestBeach = 2;

        /// <summary>
        /// The place for a row of towers that has the most open water in front of it:
        /// a cell of city plane, with plane to either side as wide as the row, and water
        /// to the south of all of it. Of places with as much water, the one with the
        /// narrowest beach, and then the one nearest the middle of the map. Cells are
        /// [x, z], with z growing to the north. Null when there is no such place.
        /// </summary>
        public static Vector2Int? LargestCoast(bool[,] plane, bool[,] water)
        {
            int width = plane.GetLength(0), depth = plane.GetLength(1);
            Vector2Int? best = null;
            (int water, int beach, float fromTheMiddle) bestIs = default;
            for (int z = 0; z < depth; z++)
            {
                for (int x = HalfWidth; x < width - HalfWidth; x++)
                {
                    int open = FarEnough, beach = 0;
                    for (int column = x - HalfWidth; column <= x + HalfWidth && open > 0; column++)
                    {
                        if (!plane[column, z])
                        {
                            open = 0;
                            break;
                        }
                        int south = z - 1, sand = 0;
                        while (south >= 0 && sand < WidestBeach && !water[column, south])
                        {
                            south--;
                            sand++;
                        }
                        int run = 0;
                        while (south >= 0 && run < FarEnough && water[column, south])
                        {
                            south--;
                            run++;
                        }
                        open = Mathf.Min(open, run);
                        beach = Mathf.Max(beach, sand);
                    }
                    if (open < 2) continue;
                    float dx = x - (width - 1) / 2f, dz = z - (depth - 1) / 2f;
                    float fromTheMiddle = dx * dx + dz * dz;
                    bool better = best == null || open > bestIs.water
                        || (open == bestIs.water && (beach < bestIs.beach || (beach == bestIs.beach && fromTheMiddle < bestIs.fromTheMiddle)));
                    if (!better) continue;
                    best = new Vector2Int(x, z);
                    bestIs = (open, beach, fromTheMiddle);
                }
            }
            return best;
        }

        /// <summary>The cell of city plane nearest the middle of the map, as [x, z]. Null when there is none.</summary>
        public static Vector2Int? NearestPlane(bool[,] plane)
        {
            int width = plane.GetLength(0), depth = plane.GetLength(1);
            Vector2Int? best = null;
            float bestDistance = float.PositiveInfinity;
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = x - (width - 1) / 2f, dz = z - (depth - 1) / 2f;
                    if (!plane[x, z] || dx * dx + dz * dz >= bestDistance) continue;
                    best = new Vector2Int(x, z);
                    bestDistance = dx * dx + dz * dz;
                }
            }
            return best;
        }

        /// <summary>
        /// Where on a landscape the towers go: its largest coast, or with no coast the
        /// city plane nearest the middle of the map, or with no plane the middle.
        /// </summary>
        static Vector3 Coast(GameObject landscape)
        {
            var terrain = landscape.GetComponentInChildren<Terrain>();
            Transform sheet = landscape.transform.Find("Water");
            if (terrain == null) return Vector3.zero;
            // On a map with water the city plane is drawn at Night City's level, and on a dry one where buildings stand.
            float planeLevel = sheet != null ? LandscapeSettings.NightCityGround : 0f;
            TerrainData data = terrain.terrainData;
            Vector3 corner = terrain.transform.position;
            int cells = Mathf.FloorToInt(data.size.x / Cell);
            bool[,] plane = new bool[cells, cells], water = new bool[cells, cells];
            for (int z = 0; z < cells; z++)
            {
                for (int x = 0; x < cells; x++)
                {
                    float height = corner.y + data.GetInterpolatedHeight((x + 0.5f) * Cell / data.size.x, (z + 0.5f) * Cell / data.size.z);
                    water[x, z] = sheet != null && height < sheet.position.y;
                    plane[x, z] = Mathf.Abs(height - planeLevel) < 0.01f;
                }
            }
            Vector2Int? coast = LargestCoast(plane, water) ?? NearestPlane(plane);
            if (coast == null) return Vector3.zero;
            return new Vector3(corner.x + (coast.Value.x + 0.5f) * Cell, 0f, corner.z + (coast.Value.y + 0.5f) * Cell);
        }

        // The towers are the sizes of the game's own, so that a landscape's heights can
        // be judged against them. Measured in the game's files, over its 140 stock
        // towers: a tenth are under 1.3 units tall, a quarter under 1.5, half under 2.6,
        // three quarters under 3.9 and nine tenths under 5.2. The middle one is 0.9
        // wide, and their rows of painted windows are about 0.03 apart.
        static readonly float[] TowerHeights = { 2.6f, 3.9f, 1.5f, 5.2f, 1.3f };
        const float TowerWidth = 0.9f;
        const float Storey = 0.03f;

        /// <summary>
        /// Stands a row of dark towers with lit windows where the game would stand them,
        /// at y = 0, on the landscape's largest coast, facing south over the water.
        /// Returns that place. Stand-ins for the player's buildings, and the sizes of
        /// the game's own. A few small ones are stood over the water as well, as the
        /// game's own small buildings will be, each only if the landscape lets a
        /// building stand there.
        /// </summary>
        public static Vector3 StandTowers(GameObject landscape)
        {
            Vector3 shore = Coast(landscape);

            // Windows: a small picture of lit and unlit squares, glowing, 8 windows across
            // and 16 storeys up, repeated over each tower. It has no smaller copies of
            // itself: from far off those blur the windows into a dim wash that neither
            // glows nor shows in the water, where the game's towers are dots of light.
            var windows = new Texture2D(16, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var random = new System.Random(7);
            for (int y = 0; y < windows.height; y++)
                for (int x = 0; x < windows.width; x++)
                    windows.SetPixel(x, y, x % 2 == 1 && y % 2 == 1 && random.Next(3) > 0
                        ? (random.Next(4) == 0 ? new Color(1f, 0.25f, 0.6f) : new Color(1f, 0.85f, 0.5f)) : Color.black);
            windows.Apply();
            var wall = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            wall.SetTexture("_BaseMap", windows);

            for (int i = 0; i < TowerHeights.Length; i++)
                Tower(wall, new Vector3(shore.x + (i - 2) * 1.2f, 0f, shore.z + 0.6f + (i % 2) * 0.9f), TowerWidth, TowerHeights[i]);
            for (int i = 0; i < 4; i++)
            {
                var foot = new Vector3(shore.x + (i - 1.5f) * 1.3f, 0f, shore.z - 2.5f - (i % 2) * 1.2f);
                if (CanStand(landscape, foot)) Tower(wall, foot, 0.7f, 0.5f + 0.2f * (i % 3));
            }
            return shore;
        }

        /// <summary>
        /// Whether the game would stand a building at a place: whether something of the
        /// landscape's is in the way of a ray dropped there, at city level. The flat
        /// sheet is, wherever it has no hole (see BuildableGround).
        /// </summary>
        static bool CanStand(GameObject landscape, Vector3 foot)
        {
            Physics.SyncTransforms();
            foreach (RaycastHit hit in Physics.RaycastAll(foot + Vector3.up * 100f, Vector3.down, 200f))
                if (hit.transform.IsChildOf(landscape.transform) && Mathf.Abs(hit.point.y) < 0.01f) return true;
            return false;
        }

        static void Tower(Material wall, Vector3 foot, float width, float height)
        {
            GameObject tower = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tower.name = "Tower";
            tower.transform.position = foot + Vector3.up * (height / 2);
            tower.transform.localScale = new Vector3(width, height, width);
            // Its own copy of the wall, with as many windows as it has room for.
            var itsWall = new Material(wall);
            itsWall.SetTextureScale("_BaseMap", new Vector2(width / (8 * Storey), height / (16 * Storey)));
            tower.GetComponent<MeshRenderer>().sharedMaterial = itsWall;
        }
    }
}
