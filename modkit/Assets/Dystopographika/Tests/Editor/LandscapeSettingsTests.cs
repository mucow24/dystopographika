using NUnit.Framework;

namespace Dystopographika.Tests
{
    public class LandscapeSettingsTests
    {
        static readonly Heightmap Square = new Heightmap(2, 2, new float[4]);

        static LandscapeSettings Settings() => new LandscapeSettings
        {
            water = 0.2f, planeStart = 0.4f, planeEnd = 0.6f, modName = "Dystopographika Test Settings",
        };

        [TestCase(LandscapeSettings.Water, -1f, 0f, TestName = "MoveCursor_Water_StopsAtTheBottom")]
        [TestCase(LandscapeSettings.PlaneEnd, 5f, 1f, TestName = "MoveCursor_PlaneEnd_StopsAtTheTop")]
        [TestCase(LandscapeSettings.PlaneEnd, 0.7f, 0.7f, TestName = "MoveCursor_MovesFreelyBetweenItsNeighbours")]
        public void MoveCursor(int cursor, float to, float expected)
        {
            LandscapeSettings settings = Settings();

            settings.MoveCursor(cursor, to);

            float actual = cursor == LandscapeSettings.Water ? settings.water : cursor == LandscapeSettings.PlaneStart ? settings.planeStart : settings.planeEnd;
            Assert.AreEqual(expected, actual);
        }

        // Cursors never cross, and none ever stops another: a cursor that is moved
        // pushes whatever is in its way along with it. The water cursor used to stop
        // dead at the plane start, with nothing to say why.
        [TestCase(LandscapeSettings.Water, 0.5f, 0.5f, 0.5f, 0.6f, TestName = "MoveCursor_WaterRaisedPastThePlaneStart_PushesItUp")]
        [TestCase(LandscapeSettings.Water, 0.9f, 0.9f, 0.9f, 0.9f, TestName = "MoveCursor_WaterRaisedPastThePlaneEnd_PushesBothUp")]
        [TestCase(LandscapeSettings.PlaneStart, 0.1f, 0.1f, 0.1f, 0.6f, TestName = "MoveCursor_PlaneStartLoweredPastTheWater_PushesItDown")]
        [TestCase(LandscapeSettings.PlaneStart, 0.8f, 0.2f, 0.8f, 0.8f, TestName = "MoveCursor_PlaneStartRaisedPastThePlaneEnd_PushesItUp")]
        [TestCase(LandscapeSettings.PlaneEnd, 0.1f, 0.1f, 0.1f, 0.1f, TestName = "MoveCursor_PlaneEndLoweredPastTheOthers_PushesBothDown")]
        [TestCase(LandscapeSettings.PlaneStart, 0.5f, 0.2f, 0.5f, 0.6f, TestName = "MoveCursor_PlaneStartRaised_LeavesTheWaterBelowWhereItIs")]
        public void MoveCursor_PushesTheOthersOutOfItsWay(int cursor, float to, float water, float planeStart, float planeEnd)
        {
            LandscapeSettings settings = Settings();

            settings.MoveCursor(cursor, to);

            Assert.AreEqual((water, planeStart, planeEnd), (settings.water, settings.planeStart, settings.planeEnd));
        }

        // Unlocked, water that happens to sit at the plane start is still its own
        // cursor. It used to stick to the plane start without saying so.
        [Test]
        public void MoveCursor_UnlockedWaterAtThePlaneStart_DoesNotFollowItUp()
        {
            var settings = new LandscapeSettings { water = 0.4f, planeStart = 0.4f, planeEnd = 0.6f };

            settings.MoveCursor(LandscapeSettings.PlaneStart, 0.5f);

            Assert.AreEqual(0.4f, settings.water);
        }

        // Locked, the water is wherever the plane start is: "everything lower than the
        // city is water", which is what a map usually wants.
        [Test]
        public void MoveCursor_WaterLockedToThePlane_FollowsThePlaneStartBothWays()
        {
            var settings = new LandscapeSettings { water = 0.4f, planeStart = 0.4f, planeEnd = 0.6f, lockWaterToPlane = true };

            settings.MoveCursor(LandscapeSettings.PlaneStart, 0.5f);
            Assert.AreEqual(0.5f, settings.water);

            settings.MoveCursor(LandscapeSettings.PlaneStart, 0.3f);
            Assert.AreEqual(0.3f, settings.water);

            settings.MoveCursor(LandscapeSettings.PlaneEnd, 0.1f);
            Assert.AreEqual((0.1f, 0.1f), (settings.water, settings.planeStart), "pushed down by the plane end, they stay together");
        }

        [Test]
        public void MoveCursor_WaterLockedToThePlane_CannotBeMovedByItself()
        {
            var settings = new LandscapeSettings { water = 0.4f, planeStart = 0.4f, planeEnd = 0.6f, lockWaterToPlane = true };

            settings.MoveCursor(LandscapeSettings.Water, 0.1f);

            Assert.AreEqual((0.4f, 0.4f), (settings.water, settings.planeStart));
            Assert.AreEqual(LandscapeSettings.PlaneStart, settings.NearestCursor(0.05f), "and a click on the bar never picks it up");
        }

        [Test]
        public void LockWater_BringsTheWaterToThePlaneStart_AndUnlockingLeavesItThere()
        {
            LandscapeSettings settings = Settings();

            settings.LockWater(true);
            Assert.IsTrue(settings.lockWaterToPlane);
            Assert.AreEqual(0.4f, settings.water);

            settings.LockWater(false);
            Assert.IsFalse(settings.lockWaterToPlane);
            Assert.AreEqual(0.4f, settings.water);
        }

        // The lock is asked for. A preset from before it existed says nothing about
        // it, and is not locked either.
        [Test]
        public void TheWaterIsNotLockedToThePlane_UnlessThatIsAskedFor()
        {
            Assert.IsFalse(new LandscapeSettings().lockWaterToPlane);
            Assert.IsFalse(LandscapeSettings.FromJson("{\"water\": 0.3, \"planeStart\": 0.3}").lockWaterToPlane, "a preset from before the lock");

            var locked = new LandscapeSettings { lockWaterToPlane = true };
            Assert.IsTrue(LandscapeSettings.FromJson(locked.ToJson()).lockWaterToPlane);
        }

        // Water switched on with nothing under it gives a map with no water at all, which
        // nobody wants. The window calls this when the cursors are at rest, and the
        // water cursor goes back to the plane start by itself.
        [Test]
        public void RaiseWaterOutOfTheDry_WhenNothingIsUnderWater_PutsTheWaterAtThePlaneStart()
        {
            LandscapeSettings settings = Settings();

            Assert.IsTrue(settings.RaiseWaterOutOfTheDry(waterFraction: 0f));

            Assert.AreEqual(settings.planeStart, settings.water);
        }

        [Test]
        public void RaiseWaterOutOfTheDry_TreatsAFewStrayPixelsAsNothing()
        {
            Assert.IsTrue(Settings().RaiseWaterOutOfTheDry(waterFraction: 0.00003f), "29 pixels in a million is not a body of water");
            Assert.IsFalse(Settings().RaiseWaterOutOfTheDry(waterFraction: 0.001f), "a small pond is");
        }

        [Test]
        public void RaiseWaterOutOfTheDry_LeavesAloneWhatIsFine()
        {
            LandscapeSettings wet = Settings();
            Assert.IsFalse(wet.RaiseWaterOutOfTheDry(waterFraction: 0.2f));
            Assert.AreEqual(0.2f, wet.water);

            LandscapeSettings dry = Settings();
            dry.waterPlane = false;
            Assert.IsFalse(dry.RaiseWaterOutOfTheDry(waterFraction: 0f), "a dry map has no water to show");
            Assert.AreEqual(0.2f, dry.water);

            var alreadyThere = new LandscapeSettings { water = 0.4f, planeStart = 0.4f };
            Assert.IsFalse(alreadyThere.RaiseWaterOutOfTheDry(waterFraction: 0f), "nothing is lower than the city, so there is nowhere better to put it");
        }

        // A painted map was smoothed when it was exported, so choosing one switches
        // smoothing off. The window calls this when a file is chosen with Browse.
        [Test]
        public void SmoothingOffForPaintedMap_WhenAPaintedMapIsChosen_SwitchesSmoothingOff()
        {
            LandscapeSettings settings = Settings();
            settings.smoothing = 1f;
            var painted = new Heightmap(2, 2, new float[4], new Mark[4]);

            Assert.IsTrue(settings.SmoothingOffForPaintedMap(painted));

            Assert.AreEqual(0f, settings.smoothing);
        }

        [Test]
        public void SmoothingOffForPaintedMap_LeavesAloneWhatIsFine()
        {
            LandscapeSettings plain = Settings();
            plain.smoothing = 1f;
            Assert.IsFalse(plain.SmoothingOffForPaintedMap(Square), "a heightmap has not been smoothed yet");
            Assert.AreEqual(1f, plain.smoothing);

            LandscapeSettings unread = Settings();
            unread.smoothing = 1f;
            Assert.IsFalse(unread.SmoothingOffForPaintedMap(null), "a file that could not be read");
            Assert.AreEqual(1f, unread.smoothing);

            LandscapeSettings off = Settings();
            off.smoothing = 0f;
            Assert.IsFalse(off.SmoothingOffForPaintedMap(new Heightmap(2, 2, new float[4], new Mark[4])), "smoothing was off already");
        }

        [Test]
        public void Defaults_PutTheWaterCursorAtThePlaneStart()
        {
            var settings = new LandscapeSettings();

            Assert.AreEqual(settings.planeStart, settings.water);
        }

        [TestCase(0.05f, LandscapeSettings.Water)]
        [TestCase(0.29f, LandscapeSettings.Water)]
        [TestCase(0.38f, LandscapeSettings.PlaneStart)]
        [TestCase(0.9f, LandscapeSettings.PlaneEnd)]
        public void NearestCursor_IsTheClosestOne(float value, int expected)
        {
            Assert.AreEqual(expected, Settings().NearestCursor(value));
        }

        [TestCase(0.3f, LandscapeSettings.Water)]
        [TestCase(0.8f, LandscapeSettings.PlaneEnd)]
        public void NearestCursor_WhenCursorsOverlap_PicksOneThatCanMoveThatWay(float value, int expected)
        {
            var settings = new LandscapeSettings { water = 0.5f, planeStart = 0.5f, planeEnd = 0.5f };

            Assert.AreEqual(expected, settings.NearestCursor(value));
        }

        // Presets saved by earlier versions of the tool carry settings that are no
        // longer choices: whether buildings may stand anywhere, how deep the water
        // lies, whether the game's own grid and mountains are hidden. What a preset
        // says about those is ignored, and dropped the next time it is saved.
        [Test]
        public void APresetFromAnEarlierTool_StillLoads_AndWhatItSaysAboutSettingsThatAreGoneIsIgnored()
        {
            LandscapeSettings settings = LandscapeSettings.FromJson(
                "{\"water\": 0.2, \"peakHeight\": 33.0, \"buildAnywhere\": false, \"waterDepth\": 0.7, \"hideDefaultGrid\": false, \"hideDefaultLandscape\": false}");

            Assert.AreEqual(33f, settings.PeakRise, 1e-4f, "the peak stands as high above the city as it did");
            Assert.AreEqual(0.18f, settings.GroundLift, 1e-6f, "buildings stand anywhere, at Night City's levels");
            Assert.AreEqual(0.118f, settings.GroundLift - settings.WaterDrop, 1e-6f);
            Assert.AreEqual(new[] { WaterKind.Custom }, settings.Landscapes(), "and the map gets our own water, like any other");
            foreach (string gone in new[] { "buildAnywhere", "waterDepth", "hideDefaultGrid", "hideDefaultLandscape" })
                StringAssert.DoesNotContain(gone, settings.ToJson());
        }

        // The game stands every building at y = 0, and lets it stand anywhere. Some will
        // stand over the water, and with the land drawn at 0 and the water below it they
        // hover. The Night City mod draws its ground a little above 0 and its water
        // between the two, so a building over the water stands in it. These are its
        // levels, measured from its meshes: roads at 0.18, water at 0.118.
        [Test]
        public void AMapWithWater_DrawsTheLandAndTheWaterJustAboveTheLevelBuildingsStandOn()
        {
            var settings = new LandscapeSettings { water = 0.2f, knee = 0f };

            Assert.AreEqual(0.18f, settings.GroundLift, 1e-6f);
            Assert.AreEqual(0.118f, settings.GroundLift - settings.WaterDrop, 1e-6f, "the water");
            Assert.AreEqual(-settings.WaterDrop, settings.Curve().Evaluate(0.2f), 1e-5f, "the shore comes down to the water");

            // The sea bed lies just under the water, as Night City's does. Two units
            // down, seen from above, the water looked like a canyon.
            settings.lowestDepthMetres = 400f;
            Assert.AreEqual(-0.08f, settings.GroundLift - settings.BedDrop, 1e-6f, "the sea bed, whatever the lowest depth says: that is for dry maps");
            Assert.AreEqual(-settings.BedDrop, settings.Curve().Evaluate(0.1f), 1e-5f);
        }

        [Test]
        public void ADryMap_LeavesTheLandWhereBuildingsStand()
        {
            var settings = new LandscapeSettings { waterPlane = false };

            Assert.AreEqual(0f, settings.GroundLift, "with no water to stand in, sinking the buildings gains nothing");
        }

        // The two heights are typed in metres, each measured from the city plane, and
        // each side of the plane is scaled to its own. A unit is 200 m.
        [Test]
        public void ThePeakHeightAndTheLowestDepth_AreMetresAboveAndBelowTheCity()
        {
            var settings = new LandscapeSettings
            {
                waterPlane = false, planeStart = 0.4f, planeEnd = 0.6f, knee = 0f, peakHeightMetres = 4000f, lowestDepthMetres = 600f,
            };

            Assert.AreEqual(20f, settings.PeakRise, 1e-4f);
            Assert.AreEqual(3f, settings.BedDrop, 1e-4f, "a dry map's valleys are as deep as the lowest depth says");
            Assert.AreEqual(20f, settings.Curve().Evaluate(1f), 1e-4f);
            Assert.AreEqual(10f, settings.Curve().Evaluate(0.8f), 1e-4f);
            Assert.AreEqual(0f, settings.Curve().Evaluate(0.5f));
            Assert.AreEqual(-3f, settings.Curve().Evaluate(0f), 1e-4f);

            // Moving a cursor changes the slopes, never where the extremes land.
            settings.planeEnd = 0.9f;
            Assert.AreEqual(20f, settings.Curve().Evaluate(1f), 1e-4f);
        }

        [Test]
        public void Defaults_AreTheHeightsTheToolAlwaysStartedWith()
        {
            var settings = new LandscapeSettings();

            Assert.AreEqual(4000f, settings.peakHeightMetres, "20 units");
            Assert.AreEqual(400f, settings.lowestDepthMetres, "2 units");
            Assert.AreEqual(40f, settings.buildableDepthMetres, "0.2 units");
        }

        // A metre is a metre at every map size: only the width of the map changes.
        [TestCase(100)]
        [TestCase(200)]
        [TestCase(400)]
        public void Heights_AreTheSameAtEveryMapSize(int mapSize)
        {
            var settings = new LandscapeSettings { waterPlane = false, peakHeightMetres = 2000f, lowestDepthMetres = 400f, mapSize = mapSize };

            Assert.AreEqual(10f, settings.PeakRise, 1e-4f);
            Assert.AreEqual(2f, settings.BedDrop, 1e-4f);
        }

        // Presets from before the heights were typed in metres gave them in units.
        // They make the same map as they did.
        [Test]
        public void APresetInUnits_IsReadInMetres()
        {
            LandscapeSettings settings = LandscapeSettings.FromJson(
                "{\"waterPlane\": false, \"peakHeight\": 20.0, \"lowestDepth\": 2.5, \"buildableDepth\": 0.7}");

            Assert.AreEqual(4000f, settings.peakHeightMetres, 1e-2f);
            Assert.AreEqual(500f, settings.lowestDepthMetres, 1e-3f);
            Assert.AreEqual(140f, settings.buildableDepthMetres, 1e-3f);
            Assert.AreEqual(20f, settings.PeakRise, 1e-4f);
            Assert.AreEqual(2.5f, settings.BedDrop, 1e-4f);
            foreach (string gone in new[] { "\"peakHeight\"", "\"lowestDepth\"", "\"buildableDepth\"" })
                StringAssert.DoesNotContain(gone, settings.ToJson());

            LandscapeSettings again = LandscapeSettings.FromJson(settings.ToJson());
            Assert.AreEqual(4000f, again.peakHeightMetres, 1e-2f, "and a preset in metres is read as it stands");
            Assert.AreEqual(500f, again.lowestDepthMetres, 1e-3f);
        }

        // The game never scales a landscape, it only widens the build area. So the mod
        // holds one map, sized against the build area of the map size it is made for.
        // By default that is 400%, the way the Workshop landscapes are built: at
        // smaller sizes the player builds on the middle of it.
        [Test]
        public void Defaults_MakeTheMapFillThe400PercentBuildArea()
        {
            var settings = new LandscapeSettings();

            Assert.AreEqual(400, settings.mapSize);
            Assert.AreEqual(1f, settings.buildAreaShare);
            Assert.AreEqual(100f, settings.WorldSize);
        }

        [TestCase(400, 1f, 100f)]
        [TestCase(400, 0.5f, 200f)]
        [TestCase(200, 1f, 70.7107f)]
        [TestCase(100, 1f, 50f)]
        [TestCase(100, 0.25f, 200f)]
        [TestCase(400, 3f, 100f, Description = "the build area cannot cover more than the whole map")]
        public void WorldSize_FitsTheBuildAreaOfTheChosenMapSizeIntoItsShareOfTheMap(int mapSize, float share, float expected)
        {
            Assert.AreEqual(expected, new LandscapeSettings { mapSize = mapSize, buildAreaShare = share }.WorldSize, 1e-3f);
        }

        [Test]
        public void WorldSize_WithAShareOfNothing_IsStillFinite()
        {
            Assert.That(new LandscapeSettings { buildAreaShare = 0f }.WorldSize, Is.InRange(100f, 100000f));
        }

        // The game's flag is all or nothing: a map made for 200% cannot refuse 400%.
        [TestCase(100, false)]
        [TestCase(200, true)]
        [TestCase(400, true)]
        public void AllowsLargerMapSizes_UnlessTheMapOnlyFillsThe100PercentArea(int mapSize, bool expected)
        {
            Assert.AreEqual(expected, new LandscapeSettings { mapSize = mapSize }.AllowsLargerMapSizes);
        }

        [Test]
        public void Problems_MapSizeTheGameDoesNotOffer()
        {
            LandscapeSettings settings = Settings();
            settings.mapSize = 300;

            StringAssert.Contains("Map size", string.Join(" ", settings.Problems(Square)));
        }

        // The percentage is the build area's area: seen in game, 200% is about 1.4 times as wide and 400% twice.
        [TestCase(100, 1f)]
        [TestCase(200, 1.41421f)]
        [TestCase(400, 2f)]
        public void BuildAreaScale_IsHowMuchWiderTheBuildAreaGets(int percent, float expected)
        {
            Assert.AreEqual(expected, LandscapeSettings.BuildAreaScale(percent), 1e-4f);
        }

        // A unit is taken to be 200 m, which makes the 400% build area 20 km wide. It
        // comes from the game's files: a mod of real towers and the game's own cars.
        [TestCase(100, 10000f)]
        [TestCase(400, 20000f)]
        public void Metres_MakeThe400PercentBuildAreaTwentyKilometresWide(int mapSize, float expected)
        {
            Assert.AreEqual(expected, LandscapeSettings.Metres(new LandscapeSettings { mapSize = mapSize }.BuildArea), 0.01f);
        }

        [TestCase(4000f, "4,000 m")]
        [TestCase(400f, "400 m")]
        [TestCase(12.4f, "12 m")]
        [TestCase(0f, "0 m")]
        [TestCase(-400f, "-400 m")]
        [TestCase(-0.2f, "0 m", Description = "never minus nothing")]
        public void MetresText_IsTheHeightInWholeMetres(float metres, string expected)
        {
            Assert.AreEqual(expected, LandscapeSettings.MetresText(metres));
        }

        // A computer set to German writes four thousand as "4.000", which reads as four.
        [Test]
        public void MetresText_IsWrittenTheSameWayWhateverTheComputersLanguage()
        {
            var before = System.Globalization.CultureInfo.CurrentCulture;
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            try { Assert.AreEqual("4,000 m", LandscapeSettings.MetresText(4000f)); }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        // A map with water is one landscape, with our own water. The same map with
        // normal water is added only when it is asked for, second and under a longer
        // name. A dry map is a single landscape either way.
        [Test]
        public void Landscapes_AreOneWithOurOwnWater_PlusOneWithNormalWaterOnRequest_OrASingleDryOne()
        {
            var settings = new LandscapeSettings { landscapeName = "Miami" };

            Assert.AreEqual(new[] { WaterKind.Custom }, settings.Landscapes());
            Assert.AreEqual("Miami", settings.DisplayNameFor(WaterKind.Custom));

            settings.normalWater = true;
            Assert.AreEqual(new[] { WaterKind.Custom, WaterKind.Normal }, settings.Landscapes());
            Assert.AreEqual("Miami", settings.DisplayNameFor(WaterKind.Custom));
            Assert.AreEqual("Miami (normal water)", settings.DisplayNameFor(WaterKind.Normal));

            settings.waterPlane = false;
            Assert.AreEqual(new[] { WaterKind.Normal }, settings.Landscapes(), "asked for or not, a dry map has no water of either kind");
            Assert.AreEqual("Miami", settings.DisplayNameFor(WaterKind.Normal));
        }

        [Test]
        public void WriteThenRead_BringsTheSettingsBack()
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dystopographika-settings-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                LandscapeSettings settings = Settings();
                settings.buildAreaShare = 0.3f;

                settings.Write(path);

                Assert.AreEqual(settings.ToJson(), LandscapeSettings.Read(path).ToJson());
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Test]
        public void Read_OfAMissingOrUnreadableFile_IsNothing()
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dystopographika-settings-" + System.Guid.NewGuid().ToString("N") + ".json");
            Assert.IsNull(LandscapeSettings.Read(path));

            try
            {
                System.IO.File.WriteAllText(path, "not json at all");
                Assert.IsNull(LandscapeSettings.Read(path));
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Test]
        public void DryMap_ClicksNeverPickUpTheWaterCursor()
        {
            LandscapeSettings settings = Settings();
            settings.waterPlane = false;

            Assert.AreEqual(LandscapeSettings.PlaneStart, settings.NearestCursor(0.05f));
        }

        [Test]
        public void DryMap_PlaneStartMovesFreely_AndTakesTheUnusedWaterCursorWithIt()
        {
            LandscapeSettings settings = Settings();
            settings.waterPlane = false;

            settings.MoveCursor(LandscapeSettings.PlaneStart, 0.1f);

            Assert.AreEqual(0.1f, settings.planeStart);
            Assert.LessOrEqual(settings.water, settings.planeStart);
        }

        [Test]
        public void Curve_PutsTheWaterCursorAtTheWaterSurface_OnlyWhenTheMapHasWater()
        {
            LandscapeSettings settings = Settings();
            settings.knee = 0f;
            settings.lowestDepthMetres = 400f;

            Assert.AreEqual(-0.062f, settings.Curve().Evaluate(settings.water), 1e-5f, "the water lies 0.062 under the land");

            settings.waterPlane = false;
            Assert.AreEqual(-1f, settings.Curve().Evaluate(settings.water), 1e-5f, "halfway down a dry slope to the lowest depth");
        }

        [Test]
        public void Waterline_IsNowhereOnADryMap()
        {
            LandscapeSettings settings = Settings();
            Assert.AreEqual(0.2f, settings.Waterline);

            settings.waterPlane = false;
            Assert.AreEqual(0f, settings.Waterline);
        }

        // The water and the sea bed lie at fixed levels, so nothing entered can put the
        // sea bed above the water. The lowest depth only shapes a dry map, and any will do.
        [Test]
        public void Problems_NoLowestDepthIsOne()
        {
            LandscapeSettings settings = Settings();
            settings.lowestDepthMetres = 0f;
            Assert.IsEmpty(settings.Problems(Square));

            settings.waterPlane = false;
            Assert.IsEmpty(settings.Problems(Square));
        }

        [Test]
        public void Problems_AreEmptyWhenTheSettingsAreUsable()
        {
            Assert.IsEmpty(Settings().Problems(Square));
        }

        [Test]
        public void Problems_MissingHeightmap()
        {
            StringAssert.Contains("heightmap", string.Join(" ", Settings().Problems(null)));
        }

        [Test]
        public void Problems_HeightmapThatIsNotSquare()
        {
            StringAssert.Contains("square", string.Join(" ", Settings().Problems(new Heightmap(2, 1, new float[2]))));
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("Up/Down")]
        [TestCase("What?")]
        [TestCase("Trailing dot.")]
        [TestCase(" Leading space")]
        // Unity leaves out folders that start with a dot or end in a tilde.
        [TestCase(".hidden")]
        [TestCase("Backup~")]
        // Addressables reads square brackets as "this part of that asset" and cannot build a folder that has them.
        [TestCase("Crater [moon]")]
        public void Problems_ModNameThatCannotBeAFolder(string name)
        {
            LandscapeSettings settings = Settings();
            settings.modName = name;

            StringAssert.Contains("mod name", string.Join(" ", settings.Problems(Square)));
        }

        [Test]
        public void Problems_FolderThatThisToolDidNotMake()
        {
            // The package's own folder: always there, and never a mod of this tool's making.
            LandscapeSettings settings = Settings();
            settings.modName = "Dystopographika";

            StringAssert.Contains("already exists", string.Join(" ", settings.Problems(Square)));
        }

        [Test]
        public void Problems_ThumbnailThatIsNotThere()
        {
            LandscapeSettings settings = Settings();
            settings.thumbnailPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dystopographika-no-such-thumbnail.png");

            StringAssert.Contains("thumbnail", string.Join(" ", settings.Problems(Square)));
        }

        // The window keeps the cursors in order and on the scale. A preset written by
        // hand, or by another program, need not be.
        [TestCase(0.2f, 0.7f, 0.6f, TestName = "Problems_PlaneStartAboveThePlaneEnd")]
        [TestCase(0.2f, -0.1f, 0.6f, TestName = "Problems_PlaneStartBelowTheScale")]
        [TestCase(0.2f, 0.4f, 1.2f, TestName = "Problems_PlaneEndAboveTheScale")]
        [TestCase(float.NaN, 0.4f, 0.6f, TestName = "Problems_WaterThatIsNotANumber")]
        public void Problems_LevelsOutOfOrder(float water, float planeStart, float planeEnd)
        {
            LandscapeSettings settings = Settings();
            settings.water = water;
            settings.planeStart = planeStart;
            settings.planeEnd = planeEnd;

            StringAssert.Contains("between 0 and 1", string.Join(" ", settings.Problems(Square)));
        }

        [TestCase(-1f, 400f, 40f, TestName = "Problems_NegativePeakHeight")]
        [TestCase(4000f, -1f, 40f, TestName = "Problems_NegativeLowestDepth")]
        [TestCase(4000f, 400f, -1f, TestName = "Problems_NegativeBuildableDepth")]
        [TestCase(float.NaN, 400f, 40f, TestName = "Problems_PeakHeightThatIsNotANumber")]
        public void Problems_HeightsBelowZero(float peak, float lowest, float buildable)
        {
            LandscapeSettings settings = Settings();
            settings.peakHeightMetres = peak;
            settings.lowestDepthMetres = lowest;
            settings.buildableDepthMetres = buildable;

            StringAssert.Contains("negative", string.Join(" ", settings.Problems(Square)));
        }

        [Test]
        public void Json_RoundTrips()
        {
            LandscapeSettings settings = Settings();
            settings.peakHeightMetres = 3300f;
            settings.heightmapPath = "C:/maps/miami.png";

            LandscapeSettings copy = LandscapeSettings.FromJson(settings.ToJson());

            Assert.AreEqual(3300f, copy.peakHeightMetres);
            Assert.AreEqual("C:/maps/miami.png", copy.heightmapPath);
            Assert.AreEqual(settings.ToJson(), copy.ToJson());
        }

        [Test]
        public void DisplayName_FallsBackToTheModName()
        {
            LandscapeSettings settings = Settings();

            Assert.AreEqual("Dystopographika Test Settings", settings.DisplayName);
            settings.landscapeName = "Valley";
            Assert.AreEqual("Valley", settings.DisplayName);
        }

        // The game stands buildings wherever the landscape lets it, its own small ones
        // included, and over a valley those hang in the air. Building can be kept to
        // ground near city level. Off, and in every preset from before, it is the
        // whole map, as it always was.
        [Test]
        public void BuildingIsAllowedEverywhere_UnlessItIsLimited()
        {
            Assert.IsFalse(new LandscapeSettings().limitBuilding);
            Assert.AreEqual(0f, new LandscapeSettings().BuildableFrom, "the whole map");
            Assert.IsFalse(LandscapeSettings.FromJson("{\"modName\": \"Made before the setting\"}").limitBuilding, "a preset saved before the setting existed");

            var limited = new LandscapeSettings { limitBuilding = true, buildableDepthMetres = 140f };
            LandscapeSettings copy = LandscapeSettings.FromJson(limited.ToJson());
            Assert.IsTrue(copy.limitBuilding);
            Assert.AreEqual(140f, copy.buildableDepthMetres);
        }

        [Test]
        public void BuildableFrom_OnADryMap_IsTheValueOfTheGroundAtTheBuildableDepth()
        {
            var settings = new LandscapeSettings
            {
                waterPlane = false, planeStart = 0.4f, planeEnd = 0.6f, lowestDepthMetres = 400f, knee = 0f,
                limitBuilding = true, buildableDepthMetres = 200f,
            };

            Assert.AreEqual(0.2f, settings.BuildableFrom, 1e-5f, "halfway down to the lowest depth");

            settings.buildableDepthMetres = 400f;
            Assert.AreEqual(0f, settings.BuildableFrom, "as deep as the map goes: the whole map again");

            settings.buildableDepthMetres = 200f;
            settings.limitBuilding = false;
            Assert.AreEqual(0f, settings.BuildableFrom, "and the depth says nothing while the limit is off");
        }

        // On a map with water the land lies within 0.062 units (12 m) of the city plane
        // and the sea bed 0.26 (52 m) under it, with nothing in between. So most depths come to the same
        // thing: all of the land and none of the water.
        [Test]
        public void BuildableFrom_OnAMapWithWater_IsTheShoreline_ForAnyDepthBetweenTheWaterAndTheBed()
        {
            var settings = new LandscapeSettings { water = 0.2f, planeStart = 0.4f, planeEnd = 0.6f, knee = 0f, limitBuilding = true };

            Assert.AreEqual(0.2f, settings.BuildableFrom, "the depth it starts with keeps buildings off the water");

            settings.buildableDepthMetres = 6.2f;
            Assert.AreEqual(0.3f, settings.BuildableFrom, 1e-4f, "less than the water's depth: halfway down the shore");

            settings.buildableDepthMetres = 60f;
            Assert.AreEqual(0f, settings.BuildableFrom, "deeper than the sea bed: the whole map");
        }

        [Test]
        public void SmoothShores_AreOn_UnlessSwitchedOff()
        {
            Assert.IsTrue(new LandscapeSettings().smoothShore);
            Assert.IsTrue(LandscapeSettings.FromJson("{\"modName\": \"Made before the setting\"}").smoothShore, "a preset saved before the setting existed");

            var sharp = new LandscapeSettings { smoothShore = false };
            Assert.IsFalse(LandscapeSettings.FromJson(sharp.ToJson()).smoothShore);
        }
    }
}
