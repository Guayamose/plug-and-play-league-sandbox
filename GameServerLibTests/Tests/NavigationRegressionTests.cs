using System;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using GameServerCore.Enums;
using LeagueSandbox.GameServer.Content.Navigation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LeagueSandbox.GameServerTests.Tests
{
    [TestClass]
    public class NavigationRegressionTests
    {
        private static NavigationGrid LoadMap()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                var file = Path.Combine(dir.FullName, "Content", "LeagueSandbox-Default", "AIMesh", "Map11", "AIPath.aimesh_ngrid");
                if (File.Exists(file)) return new NavigationGrid(file);
            }
            throw new FileNotFoundException("Map 11 navigation fixture not found.");
        }

        private static NavigationGrid CreateRouteGrid()
        {
            // Small, deterministic version-3 grid with a wall and one gap.
            // Its first-step neighborhood is open, but the final route bends.
            using var buffer = new MemoryStream();
            using var writer = new BinaryWriter(buffer);
            writer.Write((byte)3);
            writer.Write((ushort)0);
            for (int i = 0; i < 3; i++) writer.Write(0f);
            writer.Write(1200f); writer.Write(0f); writer.Write(1200f);
            writer.Write(50f);
            writer.Write(24u); writer.Write(24u);
            for (short y = 0; y < 24; y++)
            for (short x = 0; x < 24; x++)
            {
                writer.Write(0f); // Height.
                writer.Write(0); writer.Write(0f); // Session and arrival cost.
                writer.Write(1u); writer.Write(0f); writer.Write(0u); // Open, heuristic, actors.
                writer.Write(x); writer.Write(y);
                writer.Write(0f); writer.Write(0f); writer.Write(0u); // Additional cost and hints.
                writer.Write(0); writer.Write(0f); writer.Write((short)9);
                writer.Write((ushort)(x == 12 && y >= 2 && y <= 20 && y != 14
                    ? NavigationGridCellFlags.NOT_PASSABLE : 0));
                writer.Write(short.MinValue); writer.Write(short.MinValue);
            }
            writer.Write(0u); writer.Write(0u); // No sampled heights.
            writer.Write(0f); writer.Write(0f);
            writer.Write(new byte[900 * (900 * sizeof(float) + 2 * sizeof(short))]);
            writer.Flush();
            return new NavigationGrid(buffer.ToArray());
        }

        private static object[] RouteRemainders(NavigationGrid grid) => (object[])typeof(NavigationGrid)
            .GetField("_routeRemainderCache", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(grid);

        private static void AssertPathBits(System.Collections.Generic.List<Vector2> expected,
            System.Collections.Generic.List<Vector2> actual)
        {
            if (expected == null)
            {
                Assert.IsNull(actual);
                return;
            }
            Assert.IsNotNull(actual);
            Assert.AreEqual(expected.Count, actual.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.AreEqual(BitConverter.SingleToInt32Bits(expected[i].X), BitConverter.SingleToInt32Bits(actual[i].X));
                Assert.AreEqual(BitConverter.SingleToInt32Bits(expected[i].Y), BitConverter.SingleToInt32Bits(actual[i].Y));
            }
        }

        [TestMethod]
        public void MovingOriginsReuseExactRemaindersWithIndependentWaypoints()
        {
            var grid = CreateRouteGrid();
            var reference = CreateRouteGrid();
            var to = new Vector2(18.25f, 17.75f) * 50;
            var first = grid.GetPath(new Vector2(6.5f, 6.5f) * 50, to, 10);
            Assert.IsNotNull(first);
            Assert.IsTrue(first.Count > 2);
            var entries = (object[])RouteRemainders(grid).Clone();
            Assert.IsTrue(Array.Exists(entries, entry => entry != null));
            first.Clear();

            var offsets = new[] { new Vector2(6.2f, 6.3f), new Vector2(6.8f, 6.7f), new Vector2(6.25f, 6.75f) };
            foreach (var offset in offsets)
            {
                var from = offset * 50;
                // Force the control to perform the remainder for every new
                // origin, while leaving its exact sweep/edge caches intact.
                Array.Clear(RouteRemainders(reference));
                var expected = reference.GetPath(from, to, 10);
                var actual = grid.GetPath(from, to, 10);
                AssertPathBits(expected, actual);
                CollectionAssert.AreEqual(entries, RouteRemainders(grid)); // A hit did not publish a replacement.
                actual[0] = Vector2.Zero;
                actual.Clear();
                AssertPathBits(expected, grid.GetPath(from, to, 10));
            }
        }

        [TestMethod]
        public void RouteRemaindersKeepFirstSweepMasksAndExactFloatBits()
        {
            var grid = CreateRouteGrid();
            var reference = CreateRouteGrid();
            grid.GetCell(7, 6).SetFlags(NavigationGridCellFlags.NOT_PASSABLE);
            reference.GetCell(7, 6).SetFlags(NavigationGridCellFlags.NOT_PASSABLE);
            var to = new Vector2(18.25f, 17.75f) * 50;
            var nearWall = new Vector2(6.95f, 6.5f) * 50;
            // The origin circle overlaps the east wall: all first sweeps fail.
            Assert.IsNull(grid.GetPath(nearWall, to, 12.5f));
            var entries = (object[])RouteRemainders(grid).Clone();
            Assert.IsTrue(Array.Exists(entries, entry => entry != null));
            Assert.IsNull(grid.GetPath(new Vector2(6.9f, 6.4f) * 50, to, 12.5f));
            CollectionAssert.AreEqual(entries, RouteRemainders(grid));

            var from = new Vector2(6.5f, 6.5f) * 50;
            var expected = reference.GetPath(from, to, 12.5f);
            Assert.IsNotNull(expected);
            AssertPathBits(expected, grid.GetPath(from, to, 12.5f));

            grid.GetPath(from, to, 0f);
            entries = (object[])RouteRemainders(grid).Clone();
            float negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
            AssertPathBits(reference.GetPath(from, to, negativeZero), grid.GetPath(from, to, negativeZero));
            CollectionAssert.AreNotEqual(entries, RouteRemainders(grid));

            entries = (object[])RouteRemainders(grid).Clone();
            var exactTo = new Vector2(MathF.BitIncrement(to.X), to.Y);
            AssertPathBits(reference.GetPath(from, exactTo, negativeZero), grid.GetPath(from, exactTo, negativeZero));
            CollectionAssert.AreNotEqual(entries, RouteRemainders(grid));
            Assert.AreEqual(BitConverter.SingleToInt32Bits(exactTo.X),
                BitConverter.SingleToInt32Bits(grid.GetPath(from, exactTo, negativeZero)[^1].X));
        }

        [TestMethod]
        public void MovingOriginRemaindersInvalidateOnTerrainChangesIncludingNullPaths()
        {
            var grid = CreateRouteGrid();
            var reference = CreateRouteGrid();
            var to = new Vector2(18.25f, 17.75f) * 50;
            Assert.IsNotNull(grid.GetPath(new Vector2(6.5f, 6.5f) * 50, to, 10));
            // Close the distant gap without changing the first frontier. The
            // new route must go around an end of the wall, not reuse its gap.
            grid.GetCell(12, 14).SetFlags(NavigationGridCellFlags.NOT_PASSABLE);
            reference.GetCell(12, 14).SetFlags(NavigationGridCellFlags.NOT_PASSABLE);
            var moved = new Vector2(6.45f, 6.55f) * 50;
            AssertPathBits(reference.GetPath(moved, to, 10), grid.GetPath(moved, to, 10));
            for (short dy = -1; dy <= 1; dy++)
            for (short dx = -1; dx <= 1; dx++)
                if (dx != 0 || dy != 0)
                    grid.GetCell((short)(6 + dx), (short)(6 + dy)).SetFlags(NavigationGridCellFlags.NOT_PASSABLE);
            Assert.IsNull(grid.GetPath(new Vector2(6.4f, 6.4f) * 50, to, 10));
            var entries = (object[])RouteRemainders(grid).Clone();
            Assert.IsNull(grid.GetPath(new Vector2(6.6f, 6.6f) * 50, to, 10));
            CollectionAssert.AreEqual(entries, RouteRemainders(grid));
            var sameCell = new Vector2(6.7f, 6.7f) * 50;
            Assert.IsNull(grid.GetPath(sameCell, sameCell, 10));
            CollectionAssert.AreEqual(new[] { sameCell, new Vector2(6.3f, 6.3f) * 50 },
                grid.GetPath(sameCell, new Vector2(6.3f, 6.3f) * 50, 10));
        }

        [TestMethod]
        public void ConcurrentMovingOriginsKeepExactRemainderEndpoints()
        {
            var grid = CreateRouteGrid();
            var reference = CreateRouteGrid();
            var to = new Vector2(18.25f, 17.75f) * 50;
            var origins = new[] { new Vector2(6.2f, 6.3f) * 50, new Vector2(6.8f, 6.7f) * 50,
                new Vector2(6.25f, 6.75f) * 50 };
            var expected = new System.Collections.Generic.List<Vector2>[origins.Length];
            for (int i = 0; i < origins.Length; i++)
            {
                Array.Clear(RouteRemainders(reference));
                expected[i] = reference.GetPath(origins[i], to, 10);
                Assert.IsNotNull(expected[i]);
            }
            grid.GetPath(new Vector2(6.5f, 6.5f) * 50, to, 10);
            Parallel.For(0, 48, iteration =>
            {
                int index = iteration % origins.Length;
                var actual = grid.GetPath(origins[index], to, 10);
                AssertPathBits(expected[index], actual);
                actual.Clear();
            });
        }

        [TestMethod]
        public void Map11SweepsAndWaypointsMatchReferenceBits()
        {
            // Recorded against the pre-optimization 85f19f9c build on .NET 6.
            // Hash collision decisions, null paths, lengths and both floats of
            // every waypoint. This also pins the original priority tie order.
            var grid = LoadMap();
            int width = (int)grid.CellCountX, height = (int)grid.CellCountY;
            var random = new Random(420);
            float[] radii = { 0, 0.1f, 20, 25, 30, 35, 40, 45, 50, 65, 80, 100, 110 };
            using var buffer = new MemoryStream();
            using var writer = new BinaryWriter(buffer);
            for (int i = 0; i < 100000; i++)
            {
                var a = new Vector2(random.Next(1, width - 1) + 0.5f, random.Next(1, height - 1) + 0.5f);
                var b = a + new Vector2(random.Next(-1, 2), random.Next(-1, 2));
                if (i % 2 == 0) b = a + Vector2.One;
                if (i % 3 == 0)
                    a += new Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f);
                if (a == b) b.X += 1;
                float radius = i % 4 == 0 ? 0 : radii[random.Next(radii.Length)];
                writer.Write(grid.CastCircle(a, b, radius, false));
            }
            for (int i = 0; i < 500; i++)
            {
                var a = new Vector2(random.Next(600, 14000), random.Next(600, 14000));
                var b = a + new Vector2(random.Next(-450, 451), random.Next(-450, 451));
                if (i % 50 == 0) b = new Vector2(random.Next(600, 14000), random.Next(600, 14000));
                if (i % 99 == 0) b = a;
                var path = grid.GetPath(a, b, radii[random.Next(10)]);
                writer.Write(path?.Count ?? -1);
                if (path == null) continue;
                foreach (var point in path)
                {
                    writer.Write(point.X);
                    writer.Write(point.Y);
                }
            }
            writer.Flush();
            Assert.AreEqual("EF9EA864A5DAA9BB5BF3E3812E389144400E9648804F703ED0F8DAA65587ADA7",
                Convert.ToHexString(SHA256.HashData(buffer.ToArray())));
        }

        [TestMethod]
        public void DiagonalSweepChecksFinalCornerAndReadsCurrentTerrain()
        {
            var grid = LoadMap();
            // The original line iterator visits two side cells at the final
            // diagonal crossing. A clear endpoint alone is insufficient.
            for (short y = 4; y < grid.CellCountY - 4; y++)
            for (short x = 4; x < grid.CellCountX - 4; x++)
            {
                var a = new Vector2(x + 0.5f, y + 0.5f);
                var b = a + Vector2.One;
                if (grid.CastCircle(a, b, 0, false)) continue;
                grid.GetCell((short)(x + 2), (short)(y + 1)).SetFlags(NavigationGridCellFlags.NOT_PASSABLE);
                Assert.IsTrue(grid.CastCircle(a, b, 0, false));
                return;
            }
            Assert.Fail("No clear diagonal in the fixture.");
        }

        [TestMethod]
        public void RouteScratchIsIndependentAcrossSearchesAndMaps()
        {
            var grid = LoadMap();
            var other = LoadMap();
            var from = new Vector2(2800, 2800);
            var to = new Vector2(7800, 7600);
            var first = grid.GetPath(from, to, 30);
            Assert.IsNotNull(first);
            Assert.IsTrue(first.Count >= 2);
            var expected = first.ToArray();
            Assert.AreEqual(from, expected[0]);
            Assert.IsNull(grid.GetPath(from, from, 30));
            other.GetPath(to, from, 20);
            grid.GetPath(new Vector2(1300, 4500), new Vector2(2200, 8000), 35);
            CollectionAssert.AreEqual(expected, grid.GetPath(from, to, 30));
            CollectionAssert.AreEqual(expected, other.GetPath(from, to, 30));
            CollectionAssert.AreEqual(expected, first);
        }

        [TestMethod]
        public void CachedRoutesHaveIndependentResultsAndReadChangedTerrain()
        {
            var grid = LoadMap();
            var from = new Vector2(2800, 2800);
            var to = new Vector2(7800, 7600);
            var first = grid.GetPath(from, to, 30);
            Assert.IsNotNull(first);
            var expected = first.ToArray();
            first.Clear();
            var second = grid.GetPath(from, to, 30);
            CollectionAssert.AreEqual(expected, second);
            second[0] = Vector2.Zero;
            CollectionAssert.AreEqual(expected, grid.GetPath(from, to, 30));

            var start = grid.GetCell(from).Locator;
            // Block every possible first step after warming both query caches.
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (dx != 0 || dy != 0)
                    grid.GetCell((short)(start.X + dx), (short)(start.Y + dy))
                        .SetFlags(NavigationGridCellFlags.NOT_PASSABLE);
            Assert.IsNull(grid.GetPath(from, to, 30));
        }

        [TestMethod]
        public void InteriorEdgesRespectRadiusDirectionAndTerrainChanges()
        {
            var grid = LoadMap();
            var control = LoadMap();
            var a = new Vector2(2800, 2800);
            var b = new Vector2(7800, 7600);
            // More radii than direct slots. The control queries each set in
            // reverse order, exercising direct hits versus the fallback.
            int[] radii = { 0, 5, 15, 20, 25, 30, 35, 40, 45, 50, 55 };
            foreach (int radius in radii) grid.GetPath(a, b, radius);
            for (int i = radii.Length - 1; i >= 0; i--)
                control.GetPath(b, a, radii[i]);
            var wall = grid.GetCell(new Vector2(5300, 5300)).Locator;
            for (short dy = -4; dy <= 4; dy++)
            {
                grid.GetCell(wall.X, (short)(wall.Y + dy)).SetFlags(NavigationGridCellFlags.NOT_PASSABLE);
                control.GetCell(wall.X, (short)(wall.Y + dy)).SetFlags(NavigationGridCellFlags.NOT_PASSABLE);
            }
            for (int i = radii.Length - 1; i >= 0; i--)
                control.GetPath(b, a, radii[i]);
            foreach (int radius in radii)
            {
                CollectionAssert.AreEqual(control.GetPath(a, b, radius), grid.GetPath(a, b, radius));
                CollectionAssert.AreEqual(control.GetPath(b, a, radius), grid.GetPath(b, a, radius));
            }
        }

        [TestMethod]
        public void ConcurrentRoutesAndSweepsKeepTheirOwnResults()
        {
            var grid = LoadMap();
            var from = new Vector2(2800, 2800);
            var to = new Vector2(7800, 7600);
            var reference = LoadMap();
            var expected = reference.GetPath(from, to, 30).ToArray();
            var origins = new[] { new Vector2(20.5f, 20.5f), new Vector2(55.25f, 70.75f), new Vector2(0.5f, 0.5f) };
            var results = new bool[origins.Length];
            for (int i = 0; i < origins.Length; i++)
                results[i] = reference.CastCircle(origins[i], origins[i] + Vector2.One, 30, false);

            Parallel.For(0, 24, iteration =>
            {
                var path = grid.GetPath(from, to, 30);
                CollectionAssert.AreEqual(expected, path);
                path.Clear();
                int index = iteration % origins.Length;
                Assert.AreEqual(results[index],
                    grid.CastCircle(origins[index], origins[index] + Vector2.One, 30, false));
            });
            CollectionAssert.AreEqual(expected, grid.GetPath(from, to, 30));
        }

        [TestMethod]
        public void BrushComponentsReadGrassAddedAfterTheirFirstQuery()
        {
            var grid = LoadMap();
            for (short y = 2; y < grid.CellCountY - 2; y++)
            for (short x = 2; x < grid.CellCountX - 4; x++)
            {
                bool clear = true;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 3; dx++)
                {
                    var point = new Vector2(x + dx + 0.5f, y + dy + 0.5f);
                    if (!grid.IsWalkable(point, translate: false) ||
                        grid.HasFlag(point, NavigationGridCellFlags.HAS_GRASS, false))
                        clear = false;
                }
                if (!clear) continue;

                var from = new Vector2(x + 0.5f, y + 0.5f);
                var to = from + new Vector2(2, 0);
                grid.GetCell(x, y).SetFlags(NavigationGridCellFlags.HAS_GRASS);
                grid.GetCell((short)(x + 2), y).SetFlags(NavigationGridCellFlags.HAS_GRASS);
                Assert.IsTrue(grid.CastRay(from, to, checkVisible: true, translate: false));
                grid.GetCell((short)(x + 1), y).SetFlags(NavigationGridCellFlags.HAS_GRASS);
                Assert.IsFalse(grid.CastRay(from, to, checkVisible: true, translate: false));
                return;
            }
            Assert.Fail("No open brush-free area in the fixture.");
        }
    }
}
