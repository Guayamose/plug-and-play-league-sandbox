using System;
using System.Collections.Generic;
using System.IO;
using GameServerCore;
using Vector2 = System.Numerics.Vector2;
using System.Numerics;
using GameServerLib.Extensions;
using GameServerCore.Enums;
using LeagueSandbox.GameServer.GameObjects;
using System.Linq;
using GameMaths;
using System.Threading;

namespace LeagueSandbox.GameServer.Content.Navigation
{
    public class NavigationGrid
    {
        /// <summary>
        /// The minimum position on the NavigationGrid in normal coordinate space (bottom left in 2D).
        /// NavigationGridCells are undefined below these minimums.
        /// </summary>
        public Vector3 MinGridPosition { get; private set; }
        /// <summary>
        /// The maximum position on the NavigationGrid in normal coordinate space (top right in 2D).
        /// NavigationGridCells are undefined beyond these maximums.
        /// </summary>
        public Vector3 MaxGridPosition { get; private set; }
        /// <summary>
        /// Calculated resolution of the Navigation Grid (percentage of a cell 1 normal unit takes up, not to be confused with 1/CellSize).
        /// Multiple used to convert cell-based coordinates back into normal coordinates (CellCountX/Z / TranslationMaxGridPosition).
        /// </summary>
        public Vector3 TranslationMaxGridPosition { get; private set; }
        /// <summary>
        /// Ideal number of normal units a cell takes up (not fully accurate, but mostly, refer to TranslationMaxGridPosition for true size).
        /// </summary>
        public float CellSize { get; private set; }
        /// <summary>
        /// Width of the Navigation Grid in cells.
        /// </summary>
        public uint CellCountX { get; private set; }
        /// <summary>
        /// Height of the Navigation Grid in cells.
        /// </summary>
        public uint CellCountY { get; private set; }
        /// <summary>
        /// Array of all cells contained in this Navigation Grid.
        /// </summary>
        public NavigationGridCell[] Cells { get; private set; }
        private BrushCacheEntry _brushComponents;
        /// <summary>
        /// Array of region tags where each index represents a cell's index.
        /// </summary>
        public uint[] RegionTags { get; private set; }
        /// <summary>
        /// Table of regions possible in the current Navigation Grid.
        /// Regions are the areas representing key points on a map. In the case of OldSR, this could be lanes top, middle, or bot, and the last region being jungle.
        /// *NOTE*: Regions only exist in Navigation Grids with a version of 5 or higher. OldSR is version 3.
        /// </summary>
        public NavigationRegionTagTable RegionTagTable { get; private set; }
        /// <summary>
        /// Number of sampled heights in the X coordinate plane.
        /// </summary>
        public uint SampledHeightsCountX { get; private set; }
        /// <summary>
        /// Number of sampled heights in the Y coordinate plane (Z coordinate in 3D space).
        /// </summary>
        public uint SampledHeightsCountY { get; private set; }
        /// <summary>
        /// Multiple used to convert from normal coordinates to an index format used to get sampled heights from the Navigation Grid.
        /// </summary>
        /// TODO: Seems to be volatile. If there ever comes a time when Navigation Grid editing becomes easy, that'd be the perfect time to rework the methods for getting sampled heights.
        public Vector2 SampledHeightsDistance { get; private set; }
        /// <summary>
        /// Array of sampled heights where each index represents a cell's index (depends on SampledHeightsCountX/Y).
        /// </summary>
        public float[] SampledHeights { get; private set; }
        /// <summary>
        /// Grid of hints.
        /// Function likely related to pathfinding.
        /// Currently Unused.
        /// </summary>
        public NavigationHintGrid HintGrid { get; private set; }
        /// <summary>
        /// Width of the map in normal coordinate space, where the origin is at (0, 0).
        /// *NOTE*: Not to be confused with MaxGridPosition.X, whos origin is at MinGridPosition.
        /// </summary>
        public float MapWidth { get; private set; }
        /// <summary>
        /// Height of the map in normal coordinate space, where the origin is at (0, 0).
        /// *NOTE*: Not to be confused with MaxGridPosition.Z, whos origin is at MinGridPosition.
        /// </summary>
        public float MapHeight { get; private set; }
        /// <summary>
        /// Center of the map in normal coordinate space.
        /// </summary>
        public Vector2 MiddleOfMap { get; private set; }

        public NavigationGrid(string fileLocation) : this(File.OpenRead(fileLocation)) { }
        public NavigationGrid(byte[] buffer) : this(new MemoryStream(buffer)) { }
        public NavigationGrid(Stream stream)
        {
            using (BinaryReader br = new BinaryReader(stream))
            {
                byte major = br.ReadByte();
                ushort minor = major != 2 ? br.ReadUInt16() : (ushort)0;
                if (major != 2 && major != 3 && major != 5 && major != 7)
                {
                    throw new Exception(string.Format("Unsupported Navigation Grid Version: {0}.{1}", major, minor));
                }

                MinGridPosition = br.ReadVector3();
                MaxGridPosition = br.ReadVector3();

                CellSize = br.ReadSingle();
                CellCountX = br.ReadUInt32();
                CellCountY = br.ReadUInt32();

                Cells = new NavigationGridCell[CellCountX * CellCountY];
                RegionTags = new uint[CellCountX * CellCountY];

                if (major == 2 || major == 3 || major == 5)
                {
                    for (int i = 0; i < Cells.Length; i++)
                    {
                        Cells[i] = NavigationGridCell.ReadVersion5(br, i);
                    }

                    if (major == 5)
                    {
                        for (int i = 0; i < RegionTags.Length; i++)
                        {
                            RegionTags[i] = br.ReadUInt16();
                        }
                    }
                }
                else if (major == 7)
                {
                    for (int i = 0; i < Cells.Length; i++)
                    {
                        Cells[i] = NavigationGridCell.ReadVersion7(br, i);
                    }
                    for (int i = 0; i < Cells.Length; i++)
                    {
                        Cells[i].SetFlags((NavigationGridCellFlags)br.ReadUInt16());
                    }

                    for (int i = 0; i < RegionTags.Length; i++)
                    {
                        RegionTags[i] = br.ReadUInt32();
                    }
                }

                if(major >= 5)
                {
                    uint groupCount = major == 5 ? 4u : 8u;
                    RegionTagTable = new NavigationRegionTagTable(br, groupCount);
                }

                SampledHeightsCountX = br.ReadUInt32();
                SampledHeightsCountY = br.ReadUInt32();
                SampledHeightsDistance = br.ReadVector2();
                SampledHeights = new float[SampledHeightsCountX * SampledHeightsCountY];
                for (int i = 0; i < SampledHeights.Length; i++)
                {
                    SampledHeights[i] = br.ReadSingle();
                }

                HintGrid = new NavigationHintGrid(br);

                MapWidth = MaxGridPosition.X + MinGridPosition.X;
                MapHeight = MaxGridPosition.Z + MinGridPosition.Z;
                MiddleOfMap = new Vector2(MapWidth / 2, MapHeight / 2);
            }
        }

        // A cell enters the closed set exactly once, on discovery. Keep its
        // parent instead of copying the entire route on every queue insertion.
        // Scratch contains only integers and floats. No game objects survive a
        // reset, and simultaneous queries on different threads never share it.
        [ThreadStatic] private static PathScratch _scratch;

        private sealed class PathScratch
        {
            public readonly PriorityQueue<(int Cell, float Cost), float> Queue = new(1024);
            public readonly int[] Seen;
            public readonly int[] Parent;
            private int _stamp;

            public PathScratch(int size)
            {
                Seen = new int[size];
                Parent = new int[size];
            }

            public int Begin()
            {
                Queue.Clear();
                if (_stamp == int.MaxValue)
                {
                    Array.Clear(Seen);
                    _stamp = 0;
                }
                return ++_stamp;
            }
        }

        // Direct-mapped, instance-local caches have fixed memory limits and no
        // eviction locks. Entries are immutable and published atomically. Keys
        // retain every float bit and endpoint order: neither cell quantization
        // nor reversing a sweep preserves all of the existing corner rules.
        private readonly CircleCacheEntry[] _circleCache = new CircleCacheEntry[32768];
        private readonly PathCacheEntry[] _pathCache = new PathCacheEntry[128];
        private readonly RouteRemainderEntry[] _routeRemainderCache = new RouteRemainderEntry[128];

        // After the exact arbitrary-origin sweeps, the first expansion's seen
        // cells are fixed by the starting cell, and its frontier is fixed by
        // the enqueued directions. All later edges and smoothing use centers.
        private readonly struct RouteRemainderKey : IEquatable<RouteRemainderKey>
        {
            private readonly int _cell, _directions, _toX, _toY, _radius;
            public readonly int Hash;

            public RouteRemainderKey(int cell, int directions, Vector2 to, float radius)
            {
                _cell = cell;
                _directions = directions;
                _toX = BitConverter.SingleToInt32Bits(to.X);
                _toY = BitConverter.SingleToInt32Bits(to.Y);
                _radius = BitConverter.SingleToInt32Bits(radius);
                Hash = HashCode.Combine(_cell, _directions, _toX, _toY, _radius);
            }

            public bool Equals(RouteRemainderKey other) => _cell == other._cell && _directions == other._directions
                && _toX == other._toX && _toY == other._toY && _radius == other._radius;
        }

        private sealed class RouteRemainderEntry
        {
            public readonly RouteRemainderKey Key;
            public readonly long TerrainVersion;
            public readonly Vector2[] Result;

            public RouteRemainderEntry(RouteRemainderKey key, long terrainVersion, Vector2[] result)
            {
                Key = key;
                TerrainVersion = terrainVersion;
                Result = result;
            }
        }

        private List<Vector2> CacheRouteRemainder(RouteRemainderKey key, long version, List<Vector2> result)
        {
            // Bound waypoint storage as well as entry count. Null is a cached
            // exhausted search, distinct from an absent entry.
            if (result == null || result.Count <= 256)
            {
                var entry = new RouteRemainderEntry(key, version, result?.ToArray());
                if (NavigationGridCell.TerrainVersion == version)
                    Volatile.Write(ref _routeRemainderCache[key.Hash & (_routeRemainderCache.Length - 1)], entry);
            }
            return result;
        }

        private readonly struct QueryKey : IEquatable<QueryKey>
        {
            private readonly int _fromX, _fromY, _toX, _toY, _radius;
            public readonly int Hash;

            public QueryKey(Vector2 from, Vector2 to, float radius)
            {
                _fromX = BitConverter.SingleToInt32Bits(from.X);
                _fromY = BitConverter.SingleToInt32Bits(from.Y);
                _toX = BitConverter.SingleToInt32Bits(to.X);
                _toY = BitConverter.SingleToInt32Bits(to.Y);
                _radius = BitConverter.SingleToInt32Bits(radius);
                Hash = HashCode.Combine(_fromX, _fromY, _toX, _toY, _radius);
            }

            public bool Equals(QueryKey other) => _fromX == other._fromX && _fromY == other._fromY
                && _toX == other._toX && _toY == other._toY && _radius == other._radius;
        }

        private sealed class CircleCacheEntry
        {
            public readonly QueryKey Key;
            public readonly long TerrainVersion;
            public readonly bool Result;

            public CircleCacheEntry(QueryKey key, long terrainVersion, bool result)
            {
                Key = key;
                TerrainVersion = terrainVersion;
                Result = result;
            }
        }

        private sealed class PathCacheEntry
        {
            public readonly QueryKey Key;
            public readonly long TerrainVersion;
            public readonly Vector2[] Result;

            public PathCacheEntry(QueryKey key, long terrainVersion, Vector2[] result)
            {
                Key = key;
                TerrainVersion = terrainVersion;
                Result = result;
            }
        }

        private sealed class BrushCacheEntry
        {
            public readonly long TerrainVersion;
            public readonly int[] Components;

            public BrushCacheEntry(long terrainVersion, int[] components)
            {
                TerrainVersion = terrainVersion;
                Components = components;
            }
        }

        /// <summary>
        /// Finds a path of waypoints, which are aligned by the cells of the navgrid (A* method), that lead to a set destination.
        /// </summary>
        /// <param name="from">Point that the path starts at.</param>
        /// <param name="to">Point that the path ends at.</param>
        /// <param name="distanceThreshold">Amount of distance away from terrain that the path should be.</param>
        /// <returns>List of points forming a path in order: from -> to</returns>
        public List<Vector2> GetPath(Vector2 from, Vector2 to, float distanceThreshold = 0)
        {
            var key = new QueryKey(from, to, distanceThreshold);
            int slot = key.Hash & (_pathCache.Length - 1);
            long version = NavigationGridCell.TerrainVersion;
            var entry = Volatile.Read(ref _pathCache[slot]);
            if (entry != null && entry.TerrainVersion == version && entry.Key.Equals(key))
                return entry.Result == null ? null : new List<Vector2>(entry.Result);

            var result = FindPath(from, to, distanceThreshold);
            // Bound retained waypoint storage too; callers own the returned list.
            if ((result == null || result.Count <= 256) && NavigationGridCell.TerrainVersion == version)
                Volatile.Write(ref _pathCache[slot],
                    new PathCacheEntry(key, version, result?.ToArray()));
            return result;
        }

        // Interior A* edges use exact cell centers. Index them directly by
        // origin cell and ordered neighbor direction. The first step has an
        // arbitrary world origin and must always use the general sweep path.
        // At most eight 32-bit words per cell, shared across searches.
        private sealed class EdgeTable
        {
            public readonly int RadiusBits;
            public readonly long TerrainVersion;
            public readonly int[] Rows;

            public EdgeTable(int bits, long version, int cellCount)
            {
                RadiusBits = bits;
                TerrainVersion = version;
                Rows = new int[cellCount];
            }
        }

        private readonly EdgeTable[] _edges = new EdgeTable[8];

        private EdgeTable EdgesFor(float radius)
        {
            int bits = BitConverter.SingleToInt32Bits(radius);
            long version = NavigationGridCell.TerrainVersion;
            for (int i = 0; i < _edges.Length; i++)
            {
                var table = Volatile.Read(ref _edges[i]);
                if (table == null || table.TerrainVersion != version)
                {
                    table = new EdgeTable(bits, version, Cells.Length);
                    Volatile.Write(ref _edges[i], table);
                }
                if (table.RadiusBits == bits) return table;
            }
            return null; // Uncommon radii still use the general exact query.
        }

        private bool EdgeBlocked(EdgeTable table, int cell, int direction, Vector2 a, Vector2 b, float radius)
        {
            if (table.TerrainVersion != NavigationGridCell.TerrainVersion)
                return CastCircle(a, b, radius, false);

            // One bit for computed and one for blocked, per direction.
            var edges = table.Rows;
            int mask = 1 << (direction * 2);
            int row = Volatile.Read(ref edges[cell]);
            if ((row & mask) != 0) return (row & (mask << 1)) != 0;
            bool blocked = CastCircleUncached(a, b, radius);
            if (table.TerrainVersion == NavigationGridCell.TerrainVersion)
                Interlocked.Or(ref edges[cell], blocked ? mask | (mask << 1) : mask);
            return blocked;
        }

        private List<Vector2> FindPath(Vector2 from, Vector2 to, float distanceThreshold)
        {
            if(from == to)
            {
                return null;
            }
            
            long version = NavigationGridCell.TerrainVersion;
            var requestedDestination = to;
            var fromNav = TranslateToNavGrid(from);
            var cellFrom = GetCell(fromNav, false);
            //var goal = GetClosestWalkableCell(to, distanceThreshold, true);
            to = GetClosestTerrainExit(to, distanceThreshold);
            var toNav = TranslateToNavGrid(to);
            var cellTo = GetCell(toNav, false);
            
            if (cellFrom == null || cellTo == null)
            {
                return null;
            }
            if(cellFrom.ID == cellTo.ID)
            {
                return new List<Vector2>(2){ from, to };
            }

            if (_scratch == null || _scratch.Seen.Length < Cells.Length)
                _scratch = new PathScratch(Cells.Length);
            var search = _scratch;
            int stamp = search.Begin();
            var edges = EdgesFor(distanceThreshold);
            int width = (int)CellCountX;
            int height = (int)CellCountY;
            bool dense = width > 0 && height > 0 && (long)width * height == Cells.Length;
            search.Seen[cellFrom.ID] = stamp;

            // Expand the sole initial queue item before consulting the cache.
            // Keep the original sweep, seen-on-discovery and insertion order;
            // quantizing the origin before these sweeps changes corner rules.
            int firstX = cellFrom.Locator.X, firstY = cellFrom.Locator.Y;
            int directions = 0;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                var next = GetCell((short)(firstX + dx), (short)(firstY + dy));
                if (next == null || search.Seen[next.ID] == stamp)
                    continue;

                search.Seen[next.ID] = stamp;
                var destination = toNav;
                if (next.ID != cellTo.ID)
                {
                    destination = next.GetCenter();
                    if (CastCircle(fromNav, destination, distanceThreshold, false))
                        continue;
                }
                directions |= 1 << ((dy + 1) * 3 + dx + 1);
                search.Parent[next.ID] = cellFrom.ID;
                float cost = 1f + next.ArrivalCost + next.AdditionalCost;
                search.Queue.Enqueue((next.ID, cost),
                    cost + next.Heuristic + Vector2.Distance(destination, toNav));
            }

            var remainderKey = new RouteRemainderKey(cellFrom.ID, directions, requestedDestination, distanceThreshold);
            var remainder = Volatile.Read(ref _routeRemainderCache[remainderKey.Hash & (_routeRemainderCache.Length - 1)]);
            if (remainder != null && remainder.TerrainVersion == version && remainder.Key.Equals(remainderKey)
                && NavigationGridCell.TerrainVersion == version)
            {
                if (remainder.Result == null) return null;
                var cached = new List<Vector2>(remainder.Result);
                cached[0] = from;
                return cached;
            }

            while (true)
            {
                if (!search.Queue.TryDequeue(out var current, out _))
                    return CacheRouteRemainder(remainderKey, version, null);
                if (current.Cell == cellTo.ID)
                    break;

                var cell = Cells[current.Cell];
                var origin = cell.GetCenter();
                int x = cell.Locator.X, y = cell.Locator.Y;
                // Use the locator, not the cell ID, to match GetCell even on
                // grids whose serialized locators differ from their indexes.
                bool interior = dense && x > 0 && y > 0 && x < short.MaxValue && y < short.MaxValue
                    && x + 1 < width && y + 1 < height;
                int center = y * width + x;
                // Preserve the original y-major visitation and priority tie order.
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    var next = interior ? Cells[center + dy * width + dx]
                                        : GetCell((short)(x + dx), (short)(y + dy));
                    if (next == null || search.Seen[next.ID] == stamp)
                        continue;

                    // The old algorithm also closes blocked neighbors immediately.
                    search.Seen[next.ID] = stamp;
                    var destination = toNav;
                    if (next.ID != cellTo.ID)
                    {
                        destination = next.GetCenter();
                        bool blocked = edges == null
                            ? CastCircle(origin, destination, distanceThreshold, false)
                            : EdgeBlocked(edges, current.Cell, (dy + 1) * 3 + dx + 1,
                                origin, destination, distanceThreshold);
                        if (blocked) continue;
                    }
                    search.Parent[next.ID] = current.Cell;
                    float cost = current.Cost + 1 + next.ArrivalCost + next.AdditionalCost;
                    search.Queue.Enqueue((next.ID, cost),
                        cost + next.Heuristic + Vector2.Distance(destination, toNav));
                }
            }

            int minLength = 1 + Math.Max(Math.Abs(cellFrom.Locator.X - cellTo.Locator.X),
                                         Math.Abs(cellFrom.Locator.Y - cellTo.Locator.Y));
            var path = new List<NavigationGridCell>(minLength);
            for (int id = cellTo.ID; id != cellFrom.ID; id = search.Parent[id])
                path.Add(Cells[id]);
            path.Add(cellFrom);
            path.Reverse();

            SmoothPath(path, distanceThreshold);

            var returnList = new List<Vector2>(path.Count);
            
            returnList.Add(from);
            for (int i = 1; i < path.Count - 1; i++)
            {
                var navGridCell = path[i];
                returnList.Add(TranslateFromNavGrid(navGridCell.Locator));
            }
            returnList.Add(to);

            return CacheRouteRemainder(remainderKey, version, returnList);
        }

        /// <summary>
        /// Remove waypoints (cells) that have LOS from one to the other from path.
        /// </summary>
        /// <param name="path"></param>
        private void SmoothPath(List<NavigationGridCell> path, float checkDistance = 0f)
        {
            if(path.Count < 3)
            {
                return;
            }
            int j = 0;
            // The first point remains untouched.
            for(int i = 2; i < path.Count; i++)
            {
                // If there is something between the last added point and the current one
                if(CastCircle(path[j].GetCenter(), path[i].GetCenter(), checkDistance, false))
                {
                    // add previous.
                    path[++j] = path[i - 1];
                }
            }
            // Add last.
            path[++j] = path[path.Count - 1];
            j++; // Remove everything after.
            path.RemoveRange(j, path.Count - j);
        }

        /// <summary>
        /// Translates the given Vector2 into cell format where each unit is a cell.
        /// This is to simplify the calculations required to get cells.
        /// </summary>
        /// <param name="vector">Vector2 to translate.</param>
        /// <returns>Cell formatted Vector2.</returns>
        public Vector2 TranslateToNavGrid(Vector2 vector)
        {
            return new Vector2
            (
                (vector.X - MinGridPosition.X) / CellSize,
                (vector.Y - MinGridPosition.Z) / CellSize
            );
        }

        /// <summary>
        /// Translates the given cell locator position back into normal coordinate space as a Vector2.
        /// *NOTE*: Returns the coordinates of the center of the cell.
        /// </summary>
        /// <param name="locator">Cell locator.</param>
        /// <returns>Normal coordinate space Vector2.</returns>
        public Vector2 TranslateFromNavGrid(NavigationGridLocator locator)
        {
            return TranslateFromNavGrid(new Vector2(locator.X, locator.Y)) + Vector2.One * 0.5f * CellSize;
        }

        /// <summary>
        /// Translates the given cell formatted Vector2 back into normal coordinate space.
        /// </summary>
        /// <param name="vector">Vector2 to translate.</param>
        /// <returns>Normal coordinate space Vector2.</returns>
        public Vector2 TranslateFromNavGrid(Vector2 vector)
        {
            return new Vector2
            (
                vector.X * CellSize + MinGridPosition.X,
                vector.Y * CellSize + MinGridPosition.Z
            );
        }

        public NavigationGridCell GetCell(Vector2 coords, bool translate = true)
        {
            if(translate)
            {
                coords = TranslateToNavGrid(coords);
            }
            return GetCell((short)coords.X, (short)coords.Y);
        }

        /// <summary>
        /// Gets the cell at the given cell based coordinates.
        /// </summary>
        /// <param name="x">cell based X coordinate</param>
        /// <param name="y">cell based Y coordinate.</param>
        /// <returns>Cell instance.</returns>
        public NavigationGridCell GetCell(short x, short y)
        {
            long index = y * CellCountX + x;
            if (x < 0 || x >= CellCountX || y < 0 || y >= CellCountY || index >= Cells.Length)
            {
                return null;
            }
            return Cells[index];
        }

        /// <summary>
        /// Gets the index of a cell that is closest to the given 2D point.
        /// Usually used when the given point is outside the boundaries of the Navigation Grid.
        /// </summary>
        /// <param name="x">X coordinate to check.</param>
        /// <param name="y">Y coordinate to check.</param>
        /// <param name="translate">Whether or not the given coordinates are in LS form.</param>
        /// <returns>Index of a valid cell.</returns>
        public NavigationGridCell GetClosestValidCell(Vector2 coords, bool translate = true)
        {
            Vector2 minGridPos = Vector2.Zero;
            Vector2 maxGridPos = TranslateToNavGrid(
                new Vector2(MaxGridPosition.X, MaxGridPosition.Z)
            );

            if (translate)
            {
                coords = TranslateToNavGrid(coords);
            }

            return GetCell(
                new Vector2(
                    Math.Clamp(coords.X, minGridPos.X, maxGridPos.X),
                    Math.Clamp(coords.Y, minGridPos.Y, maxGridPos.Y)
                ),
                false
            );
        }

        /// <summary>
        /// Gets a list of cells within the specified range of a specified point.
        /// </summary>
        /// <param name="origin">Vector2 with normal coordinates to start the check.</param>
        /// <param name="radius">Range to check around the origin.</param>
        /// <returns>List of all cells in range. Null if range extends outside of NavigationGrid boundaries.</returns>
        private IEnumerable<NavigationGridCell> GetAllCellsInRange(Vector2 origin, float radius, bool translate = true)
        {
            radius /= CellSize;
            if(translate)
            {
                origin = TranslateToNavGrid(origin);
            }

            short fx = (short)(origin.X - radius);
            short lx = (short)(origin.X + radius);
            short fy = (short)(origin.Y - radius);
            short ly = (short)(origin.Y + radius);

            for(short x = fx; x <= lx; x++)
            {
                for(short y = fy; y <= ly; y++)
                {
                    float distSquared = Extensions.DistanceSquaredToRectangle(
                        new Vector2(x + 0.5f, y + 0.5f), 1f, 1f, origin
                    );
                    if(distSquared <= radius*radius)
                    {
                        var cell = GetCell(x, y);
                        if(cell != null)
                        {
                            yield return cell;
                        }
                    }
                }
            }
        }

        bool IsWalkable(NavigationGridCell cell)
        {
            return cell != null
                && !cell.HasFlag(NavigationGridCellFlags.NOT_PASSABLE)
                && !cell.HasFlag(NavigationGridCellFlags.SEE_THROUGH);
        }

        bool IsWalkable(NavigationGridCell cell, float checkRadius)
        {
            Vector2 cellCenter = cell.GetCenter();
            return IsWalkable(cellCenter, checkRadius, false);
        }

        /// <summary>
        /// Whether or not the cell at the given position can be pathed on.
        /// </summary>
        /// <param name="coords">Vector2 position to check.</param>
        /// <param name="checkRadius">Radius around the given point to check for walkability.</param>
        /// <param name="translate">Whether or not to translate the given position to cell-based format.</param>
        /// <returns>True/False.</returns>
        public bool IsWalkable(Vector2 coords, float checkRadius = 0, bool translate = true)
        {
            if (checkRadius == 0)
            {
                NavigationGridCell cell = GetCell(coords, translate);
                return IsWalkable(cell);
            }

            var cells = GetAllCellsInRange(coords, checkRadius, translate);            
            foreach (NavigationGridCell c in cells)
            {
                if (!IsWalkable(c))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Whether or not the given position is see-through. In other words, if it does not block vision.
        /// </summary>
        /// <param name="coords">Vector2 position to check.</param>
        /// <param name="translate">Whether or not to translate the given position to cell-based format.</param>
        /// <returns>True/False.</returns>
        public bool IsVisible(Vector2 coords, bool translate = true)
        {
            NavigationGridCell cell = GetCell(coords, translate);
            return IsVisible(cell);
        }

        bool IsVisible(NavigationGridCell cell)
        {
            return cell != null
                && (!cell.HasFlag(NavigationGridCellFlags.NOT_PASSABLE)
                || cell.HasFlag(NavigationGridCellFlags.SEE_THROUGH)
                || cell.HasFlag(NavigationGridCellFlags.HAS_GLOBAL_VISION));
        }

        /// <summary>
        /// Whether or not the given position has the specified flags.
        /// </summary>
        /// <param name="coords">Vector2 position to check.</param>
        /// <param name="translate">Whether or not to translate the given position to cell-based format.</param>
        /// <returns>True/False.</returns>
        public bool HasFlag(Vector2 coords, NavigationGridCellFlags flag, bool translate = true)
        {
            NavigationGridCell cell = GetCell(coords, translate);
            return cell != null && cell.HasFlag(flag);
        }

        /// <summary>
        /// Gets the height of the ground at the given position. Used purely for packets.
        /// </summary>
        /// <param name="location">Vector2 position to check.</param>
        /// <returns>Height (3D Y coordinate) at the given position.</returns>
        public float GetHeightAtLocation(Vector2 location)
        {
            // Uses SampledHeights to get the height of a given location on the Navigation Grid
            // This is the method the game uses to get height data

            if (location.X >= MinGridPosition.X && location.Y >= MinGridPosition.Z &&
                location.X <= MaxGridPosition.X && location.Y <= MaxGridPosition.Z)
            {
                float reguestedHeightX = (location.X - MinGridPosition.X) / SampledHeightsDistance.X;
                float requestedHeightY = (location.Y - MinGridPosition.Z) / SampledHeightsDistance.Y;

                int sampledHeight1IndexX = (int)reguestedHeightX;
                int sampledHeight1IndexY = (int)requestedHeightY;
                int sampledHeight2IndexX;
                int sampledHeight2IndexY;

                float v13;
                float v15;

                if (reguestedHeightX >= SampledHeightsCountX - 1)
                {
                    v13 = 1.0f;
                    sampledHeight2IndexX = sampledHeight1IndexX--;
                }
                else
                {
                    v13 = 0.0f;
                    sampledHeight2IndexX = sampledHeight1IndexX + 1;
                }
                if (requestedHeightY >= SampledHeightsCountY - 1)
                {
                    v15 = 1.0f;
                    sampledHeight2IndexY = sampledHeight1IndexY--;
                }
                else
                {
                    v15 = 0.0f;
                    sampledHeight2IndexY = sampledHeight1IndexY + 1;
                }

                uint sampledHeightsCount = SampledHeightsCountX * SampledHeightsCountY;
                int v1 = (int)SampledHeightsCountX * sampledHeight1IndexY;
                int x0y0 = v1 + sampledHeight1IndexX;

                if (v1 + sampledHeight1IndexX < sampledHeightsCount)
                {
                    int v19 = sampledHeight2IndexX + v1;
                    if (v19 < sampledHeightsCount)
                    {
                        int v20 = sampledHeight2IndexY * (int)SampledHeightsCountX;
                        int v21 = v20 + sampledHeight1IndexX;

                        if (v21 < sampledHeightsCount)
                        {
                            int v22 = sampledHeight2IndexX + v20;
                            if (v22 < sampledHeightsCount)
                            {
                                float height = ((1.0f - v13) * SampledHeights[x0y0])
                                          + (v13 * SampledHeights[v19])
                                          + (((SampledHeights[v21] * (1.0f - v13))
                                          + (SampledHeights[v22] * v13)) * v15);

                                return (1.0f - v15) * height;
                            }
                        }
                    }
                }

            }

            return 0.0f;
        }

        /// <summary>
        /// Casts a ray and returns false when failed, with a stopping position, or true on success with the given destination.
        /// </summary>
        /// <param name="origin">Vector position to start the ray cast from.</param>
        /// <param name="destination">Vector2 position to end the ray cast at.</param>
        /// <param name="checkWalkable">Whether or not the ray stops when hitting a position which blocks pathing.</param>
        /// <param name="checkVisible">Whether or not the ray stops when hitting a position which blocks vision.</param>
        /// <returns>True = Reached destination. True = Failed.</returns>
        public bool CastRay(Vector2 origin, Vector2 destination, bool checkWalkable = false, bool checkVisible = false, bool translate = true)
        {
            if(translate)
            {
                origin = TranslateToNavGrid(origin);
                destination = TranslateToNavGrid(destination);
            }

            // Validate in the coordinate space used by the ray, including both ends.
            // NaN coordinates must never turn into a valid cell at the map origin.
            if (!float.IsFinite(origin.X) || !float.IsFinite(origin.Y)
                || !float.IsFinite(destination.X) || !float.IsFinite(destination.Y)
                || origin.X < 0 || origin.X >= CellCountX || origin.Y < 0 || origin.Y >= CellCountY
                || destination.X < 0 || destination.X >= CellCountX || destination.Y < 0 || destination.Y >= CellCountY)
                return true;

            var cells = GetAllCellsInLine(origin, destination).GetEnumerator();

            bool destinationHasGrass = HasFlag(destination, NavigationGridCellFlags.HAS_GRASS, false);
            // Brush hides units inside it. It does not hide open ground behind it.
            if (checkVisible && destinationHasGrass && !ShareBrush(origin, destination)) return true;

            bool hasNext;
            while (hasNext = cells.MoveNext())
            {
                var cell = cells.Current;

                //TODO: Implement methods for maps whose NavGrids don't use SEE_THROUGH flags for buildings
                if (checkWalkable)
                {
                    if(!IsWalkable(cell))
                    {
                        break;
                    }
                }

                if (checkVisible)
                {
                    if (!IsVisible(cell))
                    {
                        break;
                    }

                }
            }

            return hasNext;
        }

        // Static nav-grid grass is grouped by edge-connected cells. Terrain ray
        // blocking is still checked separately, including within the same brush.
        private bool ShareBrush(Vector2 first, Vector2 second)
        {
            long version = NavigationGridCell.BrushVersion;
            var cached = Volatile.Read(ref _brushComponents);
            var components = cached != null && cached.TerrainVersion == version ? cached.Components : null;
            if (components == null)
            {
                components = new int[Cells.Length];
                var width = (int)CellCountX;
                var queue = new Queue<int>();
                var component = 0;
                for (var index = 0; index < Cells.Length; index++)
                {
                    if (components[index] != 0 || !(Cells[index]?.HasFlag(NavigationGridCellFlags.HAS_GRASS) ?? false)) continue;
                    components[index] = ++component;
                    queue.Enqueue(index);
                    while (queue.Count > 0)
                    {
                        var current = queue.Dequeue();
                        var x = current % width;
                        var y = current / width;
                        void Include(int nx, int ny)
                        {
                            if (nx < 0 || nx >= width || ny < 0 || ny >= CellCountY) return;
                            var neighbor = ny * width + nx;
                            if (components[neighbor] == 0 && (Cells[neighbor]?.HasFlag(NavigationGridCellFlags.HAS_GRASS) ?? false))
                            {
                                components[neighbor] = component;
                                queue.Enqueue(neighbor);
                            }
                        }
                        Include(x - 1, y); Include(x + 1, y); Include(x, y - 1); Include(x, y + 1);
                    }
                }
                if (NavigationGridCell.BrushVersion == version)
                    Volatile.Write(ref _brushComponents, new BrushCacheEntry(version, components));
            }
            var firstIndex = (int)first.Y * (int)CellCountX + (int)first.X;
            var secondIndex = (int)second.Y * (int)CellCountX + (int)second.X;
            return components[firstIndex] != 0 && components[firstIndex] == components[secondIndex];
        }

        // https://playtechs.blogspot.com/2007/03/raytracing-on-grid.html
        private IEnumerable<NavigationGridCell> GetAllCellsInLine(Vector2 v0, Vector2 v1)
        {
            double dx = Math.Abs(v1.X - v0.X);
            double dy = Math.Abs(v1.Y - v0.Y);

            short x = (short)(Math.Floor(v0.X));
            short y = (short)(Math.Floor(v0.Y));

            int n = 1;
            short x_inc, y_inc;
            double error;

            if (dx == 0)
            {
                x_inc = 0;
                error = float.PositiveInfinity;
            }
            else if (v1.X > v0.X)
            {
                x_inc = 1;
                n += (int)(Math.Floor(v1.X)) - x;
                error = (Math.Floor(v0.X) + 1 - v0.X) * dy;
            }
            else
            {
                x_inc = -1;
                n += x - (int)(Math.Floor(v1.X));
                error = (v0.X - Math.Floor(v0.X)) * dy;
            }

            if (dy == 0)
            {
                y_inc = 0;
                error = float.NegativeInfinity;
            }
            else if (v1.Y > v0.Y)
            {
                y_inc = 1;
                n += (int)(Math.Floor(v1.Y)) - y;
                error -= (Math.Floor(v0.Y) + 1 - v0.Y) * dx;
            }
            else
            {
                y_inc = -1;
                n += y - (int)(Math.Floor(v1.Y));
                error -= (v0.Y - Math.Floor(v0.Y)) * dx;
            }

            for (; n > 0; --n)
            {
                yield return GetCell(x, y);

                if (error > 0)
                {
                    y += y_inc;
                    error -= dx;
                }
                else if(error < 0)
                {
                    x += x_inc;
                    error += dy;
                }
                else //if (error == 0)
                {
                    yield return GetCell((short)(x + x_inc), y);
                    yield return GetCell(x, (short)(y + y_inc));

                    x += x_inc;
                    y += y_inc;
                    error += dy - dx;
                    n--;
                }
            }
        }

        private bool OpenSweepBounds(Vector2 a, Vector2 b, float radius, Vector2 offset)
        {
            float rx = Math.Max(radius, Math.Abs(offset.X));
            float ry = Math.Max(radius, Math.Abs(offset.Y));
            // The final exact-corner iteration of GetAllCellsInLine also
            // visits the next two side cells, even past the ray endpoint.
            float left = MathF.Floor(Math.Min(a.X, b.X) - rx) - 1;
            float top = MathF.Floor(Math.Min(a.Y, b.Y) - ry) - 1;
            float right = MathF.Floor(Math.Max(a.X, b.X) + rx) + 1;
            float bottom = MathF.Floor(Math.Max(a.Y, b.Y) + ry) + 1;
            if (!(left >= 0 && top >= 0 && right < CellCountX && bottom < CellCountY &&
                  right < short.MaxValue && bottom < short.MaxValue))
                return false;
            for (int y = (int)top; y <= (int)bottom; y++)
            {
                int row = y * (int)CellCountX;
                for (int x = (int)left; x <= (int)right; x++)
                    if (!IsWalkable(Cells[row + x])) return false;
            }
            return true;
        }

        public bool CastCircle(Vector2 orig, Vector2 dest, float radius, bool translate = true)
        {
            if(translate)
            {
                orig = TranslateToNavGrid(orig);
                dest = TranslateToNavGrid(dest);
            }

            var key = new QueryKey(orig, dest, radius);
            int slot = key.Hash & (_circleCache.Length - 1);
            long version = NavigationGridCell.TerrainVersion;
            var entry = Volatile.Read(ref _circleCache[slot]);
            if (entry != null && entry.TerrainVersion == version && entry.Key.Equals(key))
                return entry.Result;

            bool result = CastCircleUncached(orig, dest, radius);
            if (NavigationGridCell.TerrainVersion == version)
                Volatile.Write(ref _circleCache[slot], new CircleCacheEntry(key, version, result));
            return result;
        }

        private bool CastCircleUncached(Vector2 orig, Vector2 dest, float radius)
        {
            float tradius = radius / CellSize;
            Vector2 p = (dest - orig).Normalized().Perpendicular() * tradius;

            // A short sweep over entirely open terrain cannot hit a wall.
            // Test a conservative box against current flags, including both
            // actual offset rays. Fall back at boundaries or near obstacles.
            if (tradius >= 0 && tradius <= 2 && Math.Abs(dest.X - orig.X) <= 1 &&
                Math.Abs(dest.Y - orig.Y) <= 1 &&
                OpenSweepBounds(orig, dest, tradius, p))
                return false;

            int minY = (int)(Math.Min(orig.Y, dest.Y) - tradius) - 1;
            int maxY = (int)(Math.Max(orig.Y, dest.Y) + tradius) + 1;

            int countY = maxY - minY + 1;
            // Preserve the exact traversal and early exits. Most sweeps span a
            // handful of rows. Cap stack use for arbitrary endpoints and radii.
            Span<SweepRow> rows = (uint)countY <= 128 ? stackalloc SweepRow[countY] : new SweepRow[countY];
            rows.Clear();
            if (CollectSweep(GetAllCellsInRange(orig, radius, false), minY, rows) ||
                CollectSweep(GetAllCellsInRange(dest, radius, false), minY, rows) ||
                CollectSweep(GetAllCellsInLine(orig + p, dest + p), minY, rows) ||
                CollectSweep(GetAllCellsInLine(orig - p, dest - p), minY, rows))
                return true;

            for (int y = 0; y < rows.Length; y++)
            {
                for (int x = rows[y].Min + 1; x < rows[y].Max; x++)
                    if (!IsWalkable(GetCell((short)x, (short)(minY + y)))) return true;
            }
            return false;
        }

        private struct SweepRow
        {
            public short Min, Max;
            public bool Seen;
        }

        private bool CollectSweep(IEnumerable<NavigationGridCell> cells, int minY, Span<SweepRow> rows)
        {
            foreach (var cell in cells)
            {
                if (!IsWalkable(cell)) return true;
                ref var row = ref rows[cell.Locator.Y - minY];
                short x = cell.Locator.X;
                if (!row.Seen)
                {
                    row.Min = row.Max = x;
                    row.Seen = true;
                }
                else
                {
                    row.Min = Math.Min(row.Min, x);
                    row.Max = Math.Max(row.Max, x);
                }
            }
            return false;
        }

        /// <summary>
        /// Casts a ray in the given direction and returns false when failed, with a stopping position, or true on success with the given destination.
        /// *NOTE*: Is not actually infinite, just travels (direction * 1024) units ahead of the given origin.
        /// </summary>
        /// <param name="origin">Vector position to start the ray cast from.</param>
        /// <param name="direction">Ray cast direction.</param>
        /// <param name="checkWalkable">Whether or not the ray stops when hitting a position which blocks pathing.</param>
        /// <param name="checkVisible">Whether or not the ray stops when hitting a position which blocks vision. *NOTE*: Does not apply if checkWalkable is also true.</param>
        /// <returns>False = Reached destination. True = Failed.</returns>
        public bool CastInfiniteRay(Vector2 origin, Vector2 direction, bool checkWalkable = true, bool checkVisible = false)
        {
            return CastRay(origin, origin + direction * 1024, checkWalkable, checkVisible);
        }

        /// <summary>
        /// Whether or not there is anything blocking the two given GameObjects from either seeing eachother or pathing straight towards eachother (depending on checkVision).
        /// </summary>
        /// <param name="a">GameObject to start the check from.</param>
        /// <param name="b">GameObject to end the check at.</param>
        /// <param name="checkVision">True = Check for positions that block vision. False = Check for positions that block pathing.</param>
        /// <returns>True/False.</returns>
        public bool IsAnythingBetween(GameObject a, GameObject b, bool checkVision = false)
        {
            // Sight tests the actual positions. Collision-radius offsets can move
            // an endpoint out of a brush and reveal a unit whose center is hidden.
            if (checkVision) return CastRay(a.Position, b.Position, checkVisible: true);
            if (Vector2.DistanceSquared(a.Position, b.Position) == 0)
                return CastRay(a.Position, b.Position, checkWalkable: true);
            var d = Vector2.Normalize(b.Position - a.Position);

            Vector2 origin = a.Position + d * a.PathfindingRadius;
            Vector2 destination = b.Position - d * b.PathfindingRadius;

            return CastRay(origin, destination, !checkVision, checkVision);
        }

        /// <summary>
        /// Gets the closest pathable position to the given position. *NOTE*: Computationally heavy, use sparingly.
        /// </summary>
        /// <param name="location">Vector2 position to start the check at.</param>
        /// <param name="distanceThreshold">Amount of distance away from terrain the exit should be.</param>
        /// <returns>Vector2 position which can be pathed on.</returns>
        public Vector2 GetClosestTerrainExit(Vector2 location, float distanceThreshold = 0)
        {
            double angle = Math.PI / 4;

            // x = r * cos(angle)
            // y = r * sin(angle)
            // r = distance from center
            // Draws spirals until it finds a walkable spot
            for (int r = 1; !IsWalkable(location, distanceThreshold); r++)
            {
                location.X += r * (float)Math.Cos(angle);
                location.Y += r * (float)Math.Sin(angle);
                angle += Math.PI / 4;
            }

            return location;
        }

        public NavigationGridCell GetClosestWalkableCell(Vector2 coords, float distanceThreshold = 0, bool translate = true)
        {
            if(translate)
            {
                coords = TranslateToNavGrid(coords);
            }
            float closestDist = 0;
            NavigationGridCell closestCell = null;
            foreach(var cell in Cells)
            {
                if(IsWalkable(cell, distanceThreshold))
                {
                    float dist = Vector2.DistanceSquared(cell.GetCenter(), coords);
                    if(closestCell == null || dist < closestDist)
                    {
                        closestCell = cell;
                        closestDist = dist;
                    }
                }
            }
            return closestCell;
        }
    }
}
