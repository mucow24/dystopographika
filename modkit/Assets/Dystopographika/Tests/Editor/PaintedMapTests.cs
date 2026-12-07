using NUnit.Framework;

namespace Dystopographika.Tests
{
    public class PaintedMapTests
    {
        const float Water = 0.3f, PlaneStart = 0.5f, PlaneEnd = 0.7f;

        static Heightmap Row(params float[] values) => new Heightmap(values.Length, 1, values);

        static ushort[] Paint(Heightmap map, float water = Water) => PaintedMap.Paint(map, map, water, PlaneStart, PlaneEnd);

        static float Channel(ushort[] picture, int pixel, int channel) => picture[pixel * 3 + channel] / 65535f;

        static bool IsGrey(ushort[] picture, int pixel) =>
            picture[pixel * 3] == picture[pixel * 3 + 1] && picture[pixel * 3] == picture[pixel * 3 + 2];

        /// <summary>A picture one row high, read the way a file is: each pixel is three numbers, red, green and blue.</summary>
        static Heightmap Read(params float[] rgb)
        {
            int width = rgb.Length / 3;
            float[] red = new float[width], green = new float[width], blue = new float[width];
            for (int i = 0; i < width; i++)
            {
                red[i] = rgb[i * 3];
                green[i] = rgb[i * 3 + 1];
                blue[i] = rgb[i * 3 + 2];
            }
            return PaintedMap.Read(width, 1, red, green, blue);
        }

        static Heightmap Read(ushort[] picture, int width)
        {
            var rgb = new float[picture.Length];
            for (int i = 0; i < rgb.Length; i++) rgb[i] = picture[i] / 65535f;
            Assert.AreEqual(width * 3, rgb.Length);
            return Read(rgb);
        }

        [Test]
        public void Paint_WithNoTint_GreyIsTheHeight()
        {
            ushort[] picture = Paint(Row(0.3f, 0.4f, 0.85f, 1f));

            for (int pixel = 0; pixel < 4; pixel++) Assert.IsTrue(IsGrey(picture, pixel), $"pixel {pixel}");
            Assert.AreEqual(0.3f, Channel(picture, 0, 0), 1e-4f, "at the waterline: land");
            Assert.AreEqual(0.4f, Channel(picture, 1, 0), 1e-4f);
            Assert.AreEqual(0.85f, Channel(picture, 2, 0), 1e-4f);
            Assert.AreEqual(1f, Channel(picture, 3, 0), "the peak is white");
        }

        [Test]
        public void Paint_WaterIsTintedBlueAndThePlaneGreen()
        {
            ushort[] picture = Paint(Row(0.1f, 0.5f, 0.6f, 0.7f));

            Assert.Greater(Channel(picture, 0, 2), Channel(picture, 0, 0) + 0.2f, "under water: far more blue than red");
            Assert.Greater(Channel(picture, 0, 2), Channel(picture, 0, 1) + 0.2f, "under water: far more blue than green");
            for (int pixel = 1; pixel <= 3; pixel++)
            {
                Assert.Greater(Channel(picture, pixel, 1), Channel(picture, pixel, 0) + 0.2f, $"pixel {pixel}, on the plane: far more green than red");
                Assert.Greater(Channel(picture, pixel, 1), Channel(picture, pixel, 2) + 0.2f, $"pixel {pixel}, on the plane: far more green than blue");
            }
        }

        // The darkest water and the lightest plane are still plainly tinted.
        [Test]
        public void Paint_ATintShowsOverAnyHeight()
        {
            ushort[] picture = PaintedMap.Paint(Row(0f, 1f, 1f, 0f), Row(0.1f, 0.1f, 0.6f, 0.6f), Water, PlaneStart, PlaneEnd);
            Heightmap read = Read(picture, 4);

            Assert.AreEqual(new[] { Mark.Water, Mark.Water, Mark.Plane, Mark.Plane }, read.Marks);
        }

        [Test]
        public void Paint_OnADryMap_NothingIsBlue()
        {
            ushort[] picture = Paint(Row(0f, 0.25f), water: 0f);

            Assert.IsTrue(IsGrey(picture, 0));
            Assert.AreEqual(0f, Channel(picture, 0, 0));
            Assert.AreEqual(0.25f, Channel(picture, 1, 0), 1e-4f);
        }

        [Test]
        public void Read_APictureWithNothingBlueOrGreen_IsNotAPaintedMap()
        {
            // Grey, and a faint colour cast such as a scan or a JPEG leaves.
            Assert.IsNull(Read(0.2f, 0.2f, 0.2f, 0.8f, 0.8f, 0.8f, 0.5f, 0.53f, 0.56f));
        }

        [Test]
        public void Read_BlueAndGreenAreMarks_AndGreyIsHeight()
        {
            Heightmap map = Read(0.1f, 0.35f, 0.85f, 0.15f, 0.75f, 0.25f, 0f, 0f, 1f, 0.3f, 1f, 0.3f, 0.25f, 0.25f, 0.25f, 1f, 1f, 1f);

            Assert.IsTrue(map.IsPainted);
            Assert.AreEqual(new[] { Mark.Water, Mark.Plane, Mark.Water, Mark.Plane, Mark.None, Mark.None }, map.Marks, "any blue and any green will do");
            Assert.AreEqual(0.25f, map.Values[4], 1e-6f);
            Assert.AreEqual(1f, map.Values[5]);
        }

        // A soft brush leaves pixels that are part paint and part what was under it.
        [Test]
        public void Read_HalfBlueHalfGrey_IsStillWater()
        {
            Assert.AreEqual(Mark.Water, Read(0.3f, 0.42f, 0.67f, 0.15f, 0.75f, 0.25f).Marks[0]);
        }

        // What the cursors divided, the picture marks, and the heights under the marks
        // are still there: the picture holds the whole heightmap.
        [Test]
        public void PaintThenRead_KeepsEveryHeight_AndMarksWhatTheCursorsDivided()
        {
            var map = Row(0f, 0.1f, 0.3f, 0.35f, 0.45f, 0.5f, 0.6f, 0.7f, 0.75f, 0.9f, 1f);

            Heightmap read = Read(Paint(map), map.Width);

            for (int i = 0; i < map.Values.Length; i++) Assert.AreEqual(map.Values[i], read.Values[i], 1e-4f, $"pixel {i}");
            Assert.AreEqual(
                new[] { Mark.Water, Mark.Water, Mark.None, Mark.None, Mark.None, Mark.Plane, Mark.Plane, Mark.Plane, Mark.None, Mark.None, Mark.None },
                read.Marks);
        }

        // A speck filled into the plane is marked as plane, and keeps the height it had.
        [Test]
        public void Paint_TakesTheHeightUnderAMarkFromTheMapBeforeItWasDivided()
        {
            ushort[] picture = PaintedMap.Paint(Row(0.9f), Row(0.6f), Water, PlaneStart, PlaneEnd);
            Heightmap read = Read(picture, 1);

            Assert.AreEqual(Mark.Plane, read.Marks[0]);
            Assert.AreEqual(0.9f, read.Values[0], 1e-4f);
        }

        [Test]
        public void Apply_PutsMarkedPixelsOnThePlaneAndUnderTheWater_WhateverTheirHeight()
        {
            var painted = new Heightmap(4, 1, new[] { 0.9f, 0.9f, 0.9f, 0.1f }, new[] { Mark.Plane, Mark.Water, Mark.None, Mark.None });

            Heightmap map = PaintedMap.Apply(painted, Water, PlaneStart, PlaneEnd);

            Assert.That(map.Values[0], Is.InRange(PlaneStart, PlaneEnd));
            Assert.Less(map.Values[1], Water);
            Assert.AreEqual(0.9f, map.Values[2], "no mark: as the heightmap has it");
            Assert.AreEqual(0.1f, map.Values[3], "no mark: for the cursors to divide");
            Assert.IsFalse(map.IsPainted, "from here on it is a map like any other");
            Assert.AreEqual(0.9f, painted.Values[0], "the painted map itself is untouched");
        }

        [Test]
        public void Apply_OnAMapWithNoWater_LeavesWhatIsMarkedAsWaterWhereItIs()
        {
            var painted = new Heightmap(2, 1, new[] { 0.9f, 0.9f }, new[] { Mark.Water, Mark.Plane });

            Heightmap map = PaintedMap.Apply(painted, 0f, PlaneStart, PlaneEnd);

            Assert.AreEqual(0.9f, map.Values[0], "not the lowest point of a dry map");
            Assert.That(map.Values[1], Is.InRange(PlaneStart, PlaneEnd));
        }

        [Test]
        public void Apply_ToAPlainHeightmap_IsThatHeightmap()
        {
            Heightmap map = Row(0.1f, 0.6f);

            Assert.AreSame(map, PaintedMap.Apply(map, Water, PlaneStart, PlaneEnd));
        }

        // The round trip holds whatever the edge softness, because the picture's greys
        // are the heightmap's own values and the cursors stay where they were.
        [TestCase(true)]
        [TestCase(false)]
        public void PaintThenReadThenApply_GivesTheSameHeights_AtAnyEdgeSoftness(bool water)
        {
            var settings = new LandscapeSettings
            {
                water = Water, planeStart = PlaneStart, planeEnd = PlaneEnd, waterPlane = water,
                peakHeightMetres = 4000f, lowestDepthMetres = 800f, knee = 0.05f,
            };
            // Nothing exactly on the water cursor: sixteen bits would round it to one side or the other.
            var map = Row(0f, 0.1f, 0.31f, 0.35f, 0.45f, 0.5f, 0.6f, 0.7f, 0.75f, 0.9f, 1f);

            Heightmap read = PaintedMap.Apply(Read(Paint(map, settings.Waterline), map.Width), settings.Waterline, PlaneStart, PlaneEnd);

            HeightCurve curve = settings.Curve();
            for (int i = 0; i < map.Values.Length; i++)
                Assert.AreEqual(curve.Evaluate(map.Values[i]), curve.Evaluate(read.Values[i]), 1e-3f, $"pixel {i}, value {map.Values[i]}");
        }
    }
}
