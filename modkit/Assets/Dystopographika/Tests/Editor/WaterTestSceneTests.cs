using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Dystopographika.Tests
{
    /// <summary>The scene for working on the water's shader in the editor, built from a real mod.</summary>
    public class WaterTestSceneTests
    {
        const string ModName = "Dystopographika Test Water Scene";
        const int Size = 160;

        // Land in the north and sea in the south, 50 units across: one straight coast
        // facing south. Along the middle of the map, unless the land is given fewer of
        // the heightmap's 65 rows.
        static void MakeACoast(bool water = true, bool limitBuilding = false, int landRows = 32)
        {
            const int size = 65;
            var values = new float[size * size];
            for (int i = 0; i < values.Length; i++) values[i] = i / size < landRows ? 0.5f : 0f;
            // One high point in the north-west corner, or the land would be the map's highest and so a hill.
            values[0] = 1f;
            LandscapeBuilder.Make(new LandscapeSettings
            {
                modName = ModName, author = "Tester", landscapeName = "Test Coast", waterPlane = water,
                water = 0.1f, planeStart = 0.4f, planeEnd = 0.6f,
                mapSize = 100, buildAreaShare = 1f, peakHeightMetres = 2000f, smoothing = 0f, knee = 0f,
                limitBuilding = limitBuilding,
            }, new Heightmap(size, size, values));
        }

        // Cells are [x, z], and z grows to the north. Everything is city plane but the water given.
        static (bool[,] plane, bool[,] water) Map(int size, params RectInt[] waters)
        {
            var plane = new bool[size, size];
            var water = new bool[size, size];
            for (int z = 0; z < size; z++)
                for (int x = 0; x < size; x++)
                {
                    water[x, z] = waters.Any(w => w.Contains(new Vector2Int(x, z)));
                    plane[x, z] = !water[x, z];
                }
            return (plane, water);
        }

        [TearDown]
        public void LeaveTheSceneAndDeleteTheMod()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset("Assets/" + ModName);
        }

        [Test]
        public void LargestCoast_PrefersOpenSeaToAPondNearTheMiddle()
        {
            // A pond four cells from north to south just below the middle, and a sea along the southern edge.
            var (plane, water) = Map(80, new RectInt(30, 34, 20, 4), new RectInt(0, 0, 80, 20));

            Vector2Int? coast = WaterTestScene.LargestCoast(plane, water);

            Assert.AreEqual(20, coast.Value.y, "the first row of land north of the sea");
            Assert.That(coast.Value.x, Is.InRange(39, 40), "and as near the middle as that row gets");
        }

        [Test]
        public void LargestCoast_OfTwoAsLarge_IsTheOneNearerTheMiddle()
        {
            // Two lakes, both deeper than counts, one in the south-west corner and one in the east.
            var (plane, water) = Map(120, new RectInt(0, 0, 30, 40), new RectInt(70, 15, 30, 40));

            Vector2Int? coast = WaterTestScene.LargestCoast(plane, water);

            Assert.AreEqual(55, coast.Value.y);
            Assert.That(coast.Value.x, Is.InRange(74, 95));
        }

        [Test]
        public void LargestCoast_NeedsLandAsWideAsTheTowers()
        {
            // A sea with a pier three cells wide standing out into it. The sea is deeper
            // than counts on both sides of the pier's end, which is nearer the middle of
            // the map than the mainland: only its width rules the pier out.
            var (plane, water) = Map(80, new RectInt(0, 0, 80, 50));
            for (int z = 40; z < 50; z++)
                for (int x = 39; x < 42; x++)
                {
                    water[x, z] = false;
                    plane[x, z] = true;
                }

            Vector2Int? coast = WaterTestScene.LargestCoast(plane, water);

            Assert.AreEqual(50, coast.Value.y, "on the mainland, not on the end of the pier");
        }

        [Test]
        public void LargestCoast_ReachesAcrossANarrowBeach()
        {
            // Two rows between the plane and the sea that are neither: a beach.
            var (plane, water) = Map(60, new RectInt(0, 0, 60, 20));
            for (int x = 0; x < 60; x++) plane[x, 20] = plane[x, 21] = false;

            Assert.AreEqual(22, WaterTestScene.LargestCoast(plane, water).Value.y);
        }

        [Test]
        public void LargestCoast_IsNowhere_WithoutWaterToTheSouthOfLand()
        {
            var (dryPlane, noWater) = Map(40);
            var (plane, water) = Map(40, new RectInt(0, 20, 40, 20));

            Assert.IsNull(WaterTestScene.LargestCoast(dryPlane, noWater));
            Assert.IsNull(WaterTestScene.LargestCoast(plane, water), "the sea is north of the land, behind the towers");
        }

        [Test]
        public void Open_ShowsTheMadeLandscapeWithItsOwnWater_AtNight_WithTowersOnTheCoast()
        {
            // The coast lies well north of the middle, where the towers go when no coast is found.
            MakeACoast(landRows: 16);

            Vector3 towers = WaterTestScene.Open(ModName);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/{ModName}/Landscape Custom Water.prefab");
            Terrain terrain = Object.FindObjectOfType<Terrain>();
            GameObject landscape = terrain.transform.parent.gameObject;
            Assert.AreSame(prefab, PrefabUtility.GetCorrespondingObjectFromSource(landscape), "still the mod's prefab, so making the landscape again shows here");
            Assert.AreEqual("Dystopographika/Water", landscape.transform.Find("Water").GetComponent<MeshRenderer>().sharedMaterial.shader.name);
            Assert.AreEqual("Universal Render Pipeline/Terrain/Lit", terrain.materialTemplate.shader.name, "the terrain as the game shows it");

            Assert.That(towers.z, Is.InRange(12.5f, 16f), "on the land, at the coast: the waterline is at 12.9");
            Assert.That(towers.x, Is.InRange(-2f, 2f), "at the middle of it");
            GameObject[] stood = Object.FindObjectsOfType<MeshRenderer>().Select(r => r.gameObject).Where(o => o.name == "Tower").ToArray();
            Assert.GreaterOrEqual(stood.Length, 5);
            Assert.IsTrue(stood.Any(tower => tower.transform.position.z > towers.z), "towers on the land");
            Assert.IsTrue(stood.All(tower => Mathf.Abs(tower.transform.position.y - tower.transform.localScale.y / 2) < 1e-4f), "each standing at city level, where the game stands them");

            Assert.AreEqual(AmbientMode.Custom, RenderSettings.ambientMode);
            Assert.Less(Object.FindObjectOfType<Light>().intensity, 0.2f, "night");
            Camera camera = Object.FindObjectOfType<Camera>();
            Assert.AreEqual(CameraOverrideOption.On, camera.GetUniversalAdditionalCameraData().requiresColorOption, "the Game view mirrors too");
            Assert.Less(Vector3.Angle(camera.transform.forward, towers + Vector3.up * 3f - camera.transform.position), 15f, "looking at the towers");
        }

        // The scene is where a landscape's heights are checked against buildings, so the
        // towers are the sizes of the game's own. Measured in its files, over its 140
        // stock towers: a tenth are under 1.3 units tall, a quarter under 1.5, half
        // under 2.6, three quarters under 3.9 and nine tenths under 5.2; the middle
        // one is 0.9 wide; and their rows of windows are about 0.03 apart.
        [Test]
        public void TheTowersOnTheLand_AreTheSizesOfTheGamesOwn_WithWindowsToMatch()
        {
            MakeACoast();

            Vector3 towers = WaterTestScene.Open(ModName);

            Transform[] onLand = Object.FindObjectsOfType<MeshRenderer>().Select(r => r.transform)
                .Where(t => t.name == "Tower" && t.position.z > towers.z).OrderBy(t => t.localScale.y).ToArray();
            Assert.That(onLand.Select(t => t.localScale.y), Is.EqualTo(new[] { 1.3f, 1.5f, 2.6f, 3.9f, 5.2f }).Within(1e-4f));
            foreach (Transform tower in onLand)
            {
                Assert.AreEqual(0.9f, tower.localScale.x, 1e-4f);
                Assert.AreEqual(0.9f, tower.localScale.z, 1e-4f);
                // The picture of windows is 16 storeys tall, and is repeated up the tower.
                float picturesUp = tower.GetComponent<MeshRenderer>().sharedMaterial.GetTextureScale("_BaseMap").y;
                Assert.AreEqual(0.03f, tower.localScale.y / (picturesUp * 16), 1e-4f, "a storey");
            }
        }

        // A few small buildings stand over the water, as the game's own will wherever
        // the landscape lets them. With building kept off the water, the game has
        // nothing there to stand them on, and the scene leaves them out.
        [Test]
        public void TheSmallBuildingsOverTheWater_StandOnlyWhereTheLandscapeLetsThem()
        {
            int OverTheWater(Vector3 towers) =>
                Object.FindObjectsOfType<MeshRenderer>().Count(r => r.name == "Tower" && r.transform.position.z < towers.z);
            int OnTheLand(Vector3 towers) =>
                Object.FindObjectsOfType<MeshRenderer>().Count(r => r.name == "Tower" && r.transform.position.z > towers.z);

            MakeACoast();
            Vector3 anywhere = WaterTestScene.Open(ModName);
            Assert.AreEqual(4, OverTheWater(anywhere));
            Assert.AreEqual(5, OnTheLand(anywhere));

            MakeACoast(limitBuilding: true);
            Vector3 offTheWater = WaterTestScene.Open(ModName);
            Assert.AreEqual(0, OverTheWater(offTheWater));
            Assert.AreEqual(5, OnTheLand(offTheWater), "the towers on the land stand as before");
        }

        // A dry map has no water to look at, but its heights want checking against
        // buildings as much as any. Its terrain is black, as the game shows it, and
        // at night nothing of its shape would be seen. So it is shown by day and
        // painted grey, with the towers on the city plane nearest the middle.
        [Test]
        public void Open_ShowsADryMapByDay_PaintedGrey_WithTheTowersOnTheCityPlane()
        {
            // The plane is the northern quarter only: the middle of the map is a valley.
            MakeACoast(water: false, landRows: 16);

            Vector3 towers = WaterTestScene.Open(ModName);

            Terrain terrain = Object.FindObjectOfType<Terrain>();
            GameObject landscape = terrain.transform.parent.gameObject;
            Assert.IsNull(landscape.transform.Find("Water"));
            Assert.AreEqual("Universal Render Pipeline/Lit", terrain.materialTemplate.shader.name, "grey, so that its shape shows");
            Assert.Greater(Object.FindObjectOfType<Light>().intensity, 1f, "day");
            Assert.IsNull(Object.FindObjectOfType<Volume>(), "and nothing glows by day");

            Assert.AreEqual(0f, terrain.SampleHeight(towers) + terrain.transform.position.y, 0.01f, "the towers stand on the city plane");
            Assert.That(towers.z, Is.InRange(12.5f, 16f), "the nearest of it to the middle");
            Assert.AreEqual(5, Object.FindObjectsOfType<MeshRenderer>().Count(r => r.name == "Tower" && r.transform.position.z > towers.z));
        }

        [Test]
        public void NearestPlane_IsTheCellOfCityPlaneNearestTheMiddle()
        {
            var plane = new bool[9, 9];
            Assert.IsNull(WaterTestScene.NearestPlane(plane), "a map with no plane at all");

            plane[0, 0] = true;
            plane[6, 5] = true;
            Assert.AreEqual(new Vector2Int(6, 5), WaterTestScene.NearestPlane(plane));

            plane[4, 4] = true;
            Assert.AreEqual(new Vector2Int(4, 4), WaterTestScene.NearestPlane(plane));
        }

        [Test]
        public void Open_SaysSo_WhenThereIsNoMadeLandscape()
        {
            var noMod = Assert.Throws<FileNotFoundException>(() => WaterTestScene.Open("Dystopographika Test No Such Mod"));
            var noName = Assert.Throws<FileNotFoundException>(() => WaterTestScene.Open(""));

            StringAssert.Contains("Dystopographika Test No Such Mod", noMod.Message);
            StringAssert.Contains("mod name", noName.Message);
        }

        // The Scene view has no camera of ours to tell to keep a picture of the scene:
        // it does what the project's render settings say, and the ModKit's say no.
        // Those settings are the ModKit's and stay as they are. The scene once switched
        // one of them on while it was open, and twice that ended up saved in the
        // ModKit's file. Now it asks for the picture in the Scene view's own drawing,
        // and only while the test scene is the one that is open.
        [Test]
        public void TheSceneView_ShowsTheTowersMirroredInTheWater_AndTheModKitsSettingsAreLeftAlone()
        {
            UniversalRenderPipelineAsset pipeline = UniversalRenderPipeline.asset;
            Assert.IsFalse(pipeline.supportsCameraOpaqueTexture, "the ModKit's own setting");
            MakeACoast();

            Vector3 towers = WaterTestScene.Open(ModName);
            int mirrored = LitWindowsOnTheWater(towers);
            Assert.IsFalse(pipeline.supportsCameraOpaqueTexture, "left as the ModKit has it");

            // The same things put into another scene by hand, with plain grey where the
            // picture kept for the camera before might still be lying about.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var landscape = (GameObject)PrefabUtility.InstantiatePrefab(WaterTestScene.Prefab(ModName, WaterKind.Custom));
            WaterTestScene.AddLight(night: true);
            WaterTestScene.AddGlow();
            Vector3 sameTowers = WaterTestScene.StandTowers(landscape);
            Shader.SetGlobalTexture("_CameraOpaqueTexture", Texture2D.grayTexture);
            int inAnotherScene = LitWindowsOnTheWater(sameTowers);

            Assert.AreEqual(towers, sameTowers);
            Assert.Greater(mirrored, inAnotherScene + 60, "the towers' lit windows show on the water in front of them, in the test scene and nowhere else");
        }

        // The game's own lights are not in the ModKit. Seen in the game from above, the
        // water glints all over, in dots with a glow round them: light from nearly
        // overhead, and bloom.
        [Test]
        public void Open_LightsTheWaterFromNearlyOverhead_AndHasBrightThingsGlow()
        {
            MakeACoast();

            WaterTestScene.Open(ModName);

            Assert.Less(Vector3.Angle(Object.FindObjectOfType<Light>().transform.forward, Vector3.down), 20f, "the light comes down steeply");
            Volume glow = Object.FindObjectOfType<Volume>();
            Assert.IsNotNull(glow);
            Assert.IsTrue(glow.isGlobal);
            Assert.IsTrue(glow.sharedProfile.TryGet(out Bloom bloom));
            Assert.IsTrue(bloom.active && bloom.intensity.overrideState);
            Assert.Greater(bloom.intensity.value, 0f);
            Assert.IsTrue(Object.FindObjectOfType<Camera>().GetUniversalAdditionalCameraData().renderPostProcessing, "the Game view shows the glow");
        }

        [Test]
        public void TheLitWindows_GlowBeyondTheirOwnEdges()
        {
            MakeACoast();
            WaterTestScene.Open(ModName);
            Camera camera = Object.FindObjectOfType<Camera>();
            Volume glow = Object.FindObjectOfType<Volume>();

            int glowing = WarmPixels(camera);
            glow.enabled = false;
            int plain = WarmPixels(camera);

            Assert.Greater(plain, 200, "the towers are in the picture");
            Assert.Greater(glowing, plain * 1.08f, "the windows' light spills over the dark around them");
        }

        /// <summary>How many pixels of the camera's picture are the warm colours of the towers' windows, however faintly.</summary>
        static int WarmPixels(Camera camera)
        {
            var target = new RenderTexture(320, 180, 24);
            var picture = new Texture2D(320, 180, TextureFormat.RGBA32, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0, 0, 320, 180), 0, 0);
                return picture.GetPixels32().Count(pixel => pixel.r > 40 && pixel.r > pixel.b + 15);
            }
            finally
            {
                RenderTexture.active = null;
                camera.targetTexture = null;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(picture);
            }
        }

        /// <summary>
        /// How many pixels in front of the towers are the warm colours of their windows,
        /// in a picture taken the way the Scene view takes its own: from the south, level,
        /// three units up. The small buildings standing in the water count too, with or
        /// without a mirror image.
        /// </summary>
        static int LitWindowsOnTheWater(Vector3 towers)
        {
            var camera = new GameObject("Scene view stand-in").AddComponent<Camera>();
            camera.cameraType = CameraType.SceneView;
            camera.transform.position = towers + new Vector3(0f, 3f, -15f);
            camera.transform.rotation = Quaternion.identity;
            camera.fieldOfView = 40f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            var target = new RenderTexture(Size, Size, 24);
            var picture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                Color32[] pixels = picture.GetPixels32();
                // The towers' feet are 11 degrees under the middle of a view that reaches 20: row 36.
                // The water starts about a unit nearer the camera, a row or two lower.
                return Enumerable.Range(0, pixels.Length).Where(i => i / Size < 32)
                    .Count(i => pixels[i].r > 90 && pixels[i].r > pixels[i].b + 30);
            }
            finally
            {
                RenderTexture.active = null;
                camera.targetTexture = null;
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(picture);
            }
        }
    }
}
