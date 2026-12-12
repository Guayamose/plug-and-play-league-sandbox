using System;
using System.IO;
using System.Numerics;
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
    }
}
