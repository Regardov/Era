using System;
using System.Collections.Generic;
using UnityEngine;

namespace Era
{
    // Flood once per terrain layout. The grid is stricter than player motion:
    // no roof shortcuts, no jumping through gaps. Rivers are walkable.
    public static class RealmRoutes
    {
        const int Step = 2, Half = (int)GameData.ArenaRadius / Step, Width = 2 * Half + 1;
        const float Margin = 1.6f; // player radius + half the longest (cardinal) step
        static readonly int[] Neighbours = { 1, -1, Width, -Width };
        static List<WorldBuilding> cachedBuildings;
        static readonly byte[] cells = new byte[Width * Width];
        static readonly int[] queue = new int[cells.Length];
        static int reachable;

        static int Index(Vector3 p) => (Mathf.RoundToInt(p.z / Step) + Half) * Width + Mathf.RoundToInt(p.x / Step) + Half;
        static Vector3 Point(int index) => new Vector3((index % Width - Half) * Step, 0, (index / Width - Half) * Step);

        static void Build()
        {
            if (ReferenceEquals(cachedBuildings,WorldMap.Buildings)) return;
            cachedBuildings = WorldMap.Buildings;
            int start = -1;
            float best = float.MaxValue;
            for (int i = 0; i < cells.Length; i++)
            {
                var point = Point(i);
                bool blocked = point.sqrMagnitude > (GameData.ArenaRadius - 9) * (GameData.ArenaRadius - 9)
                    || (point.sqrMagnitude < 48*48 && WorldTreeLayout.ContainsTrunk(point,Margin));
                cells[i] = blocked ? (byte)1 : (byte)0;
            }
            // Rasterize each collider only into its own bounding box.
            foreach (var b in cachedBuildings)
            {
                var building = b;
                Mark(b.position, b.HalfSize.magnitude + 2 * Margin, p => WorldMap.BuildingContains(building,p,Margin));
            }
            foreach (var prop in WorldMap.Props)
            {
                if (prop.kind == 2) continue;
                float r = (prop.kind == 0 ? .48f : .85f) * prop.size + Margin;
                var center = new Vector3(prop.position.x,0,prop.position.z);
                Mark(center,r,p => (p-center).sqrMagnitude <= r*r);
            }
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i] != 0) continue;
                float d = (Point(i) - WorldTreeLayout.Sanctuary).sqrMagnitude;
                if (d < best) { start = i; best = d; }
            }
            if (start < 0) throw new InvalidOperationException("No walkable terrain");
            reachable = 1;
            queue[0] = start;
            cells[start] = 2;
            for (int n = 0; n < reachable; n++)
                foreach (int dir in Neighbours)
                {
                    int next = queue[n] + dir; // perimeter cells always blocked
                    if (cells[next] != 0) continue;
                    cells[next] = 2;
                    queue[reachable++] = next;
                }
        }

        static void Mark(Vector3 center, float radius, Predicate<Vector3> contains)
        {
            int steps = Mathf.CeilToInt(radius / Step) + 1;
            int x = Mathf.RoundToInt(center.x / Step) + Half, z = Mathf.RoundToInt(center.z / Step) + Half;
            for (int row = Mathf.Max(0,z-steps); row <= Mathf.Min(Width-1,z+steps); row++)
                for (int col = Mathf.Max(0,x-steps); col <= Mathf.Min(Width-1,x+steps); col++)
                {
                    int index = row * Width + col;
                    if (contains(Point(index))) cells[index] = 1;
                }
        }

        public static bool CanReach(Vector3 p, float clearance)
        {
            Build();
            return WorldMap.ClearLocation(p,clearance) && cells[Index(p)] == 2;
        }

        public static Vector3 Find(System.Random rng, float clearance, Vector3 avoid, float separation)
        {
            Build();
            for (int i = 0; i < 8; i++)
            {
                var p = WorldMap.RandomClearLocation(rng,clearance,avoid,separation);
                if (Vector3.Distance(p,avoid) >= separation && CanReach(p,clearance)) return p;
            }
            // Exhaust the connected component instead of accepting an obstructed fallback.
            for (int i = 0; i < reachable; i++)
            {
                var p = Point(queue[i]);
                p.y = WorldMap.Ground(p);
                if (Vector3.Distance(p,avoid) >= separation && WorldMap.ClearLocation(p,clearance)) return p;
            }
            throw new InvalidOperationException("No accessible objective in realm " + WorldMap.Stage);
        }

        public static Vector3 FindTrial(System.Random rng, WorldState state, int index)
        {
            // The first trial is a short detour from the route to the Warden.
            Vector3 start = state.playerSpawnPosition, forward = state.bossStatuePosition - start;
            forward.y = 0;
            float side = rng.Next(2) == 0 ? -1 : 1;
            for (int i = 0; i < 80; i++)
            {
                var p = index == 0
                    ? start + Quaternion.Euler(0,side*(25 + i%6*10),0) * forward.normalized * (29 + rng.Next(17))
                    : Quaternion.Euler(0,index*120 + rng.Next(90),0) * Vector3.forward * (112 + rng.Next(110));
                p.y = WorldMap.Ground(p);
                if (Vector3.Distance(p,state.bossStatuePosition) < 14 || !CanReach(p,2.5f)) continue;
                if (state.eliteShrines.Exists(s => Vector3.Distance(p,s.position) < 30)) continue;
                if (state.chests.Exists(c => Vector3.Distance(p,c.position) < 5)) continue;
                return p;
            }
            return Find(rng,2.5f,start,28);
        }
    }
}
