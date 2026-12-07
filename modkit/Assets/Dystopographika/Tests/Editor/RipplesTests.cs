using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Dystopographika.Tests
{
    public class RipplesTests
    {
        // A normal map stores a direction in each pixel: 128 is zero, 255 is one.
        static Vector3 Direction(Color32 pixel) => new Vector3(pixel.r, pixel.g, pixel.b) / 127.5f - Vector3.one;

        [Test]
        public void NormalMap_HasOnePixelPerTexel()
        {
            Assert.AreEqual(64 * 64, Ripples.NormalMap(64).Length);
        }

        [Test]
        public void NormalMap_EveryPixelIsAUnitDirectionLeaningUpward()
        {
            foreach (Color32 pixel in Ripples.NormalMap(64))
            {
                Vector3 direction = Direction(pixel);
                Assert.AreEqual(1f, direction.magnitude, 0.03f);
                Assert.Greater(direction.z, 0.6f, "a ripple, not a breaking wave");
                Assert.AreEqual(255, pixel.a, "opaque, so every way of unpacking a normal map reads it the same");
            }
        }

        [Test]
        public void NormalMap_HasRipplesInIt_LeaningEvenlyAllWays()
        {
            Vector3[] directions = Ripples.NormalMap(64).Select(Direction).ToArray();

            Assert.Greater(directions.Max(d => Mathf.Abs(d.x)), 0.15f);
            Assert.Greater(directions.Max(d => Mathf.Abs(d.y)), 0.15f);
            Assert.AreEqual(0f, directions.Average(d => d.x), 0.01f);
            Assert.AreEqual(0f, directions.Average(d => d.y), 0.01f);
        }

        // The texture is laid edge to edge across the water, so it has to repeat without a
        // seam: from its last column round to its first, and from its last row to its
        // first, the surface turns no more than it does between neighbours inside.
        [Test]
        public void NormalMap_RepeatsFromOneTileToTheNext()
        {
            const int size = 64;
            Vector3[] directions = Ripples.NormalMap(size).Select(Direction).ToArray();
            float inside = 0f, acrossTheSeam = 0f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector3 here = directions[y * size + x];
                    float right = (directions[y * size + (x + 1) % size] - here).magnitude;
                    float down = (directions[(y + 1) % size * size + x] - here).magnitude;
                    if (x == size - 1) acrossTheSeam = Mathf.Max(acrossTheSeam, right); else inside = Mathf.Max(inside, right);
                    if (y == size - 1) acrossTheSeam = Mathf.Max(acrossTheSeam, down); else inside = Mathf.Max(inside, down);
                }
            }

            Assert.LessOrEqual(acrossTheSeam, inside * 1.05f);
        }

        [Test]
        public void NormalMap_IsTheSameEveryTime()
        {
            Assert.AreEqual(Ripples.NormalMap(16), Ripples.NormalMap(16));
        }
    }
}
