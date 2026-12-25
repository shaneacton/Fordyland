using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The 3D view's camera is not aimed by the player. Every point in a level gives a camera direction (yaw), pitch
/// and distance: a flow field built from that level's route, the way through it from start to finish.
///
/// A route is a line of waypoints in x, z and q (height is ignored, so any height above the route counts). For a
/// point anywhere in the level the nearest place on the route is found (x, z and q all count), and the camera looks
/// from the player towards the route a little further on (lookAhead), so it always shows where to go next. Pitch and
/// distance are blended between the waypoints, so a level can pull the camera up and back where there is more to see.
///
/// Routes are designed per level, by level name, below (world coordinates, before the finish's 'position' is
/// added, which is how the scene's path is offset). A level without one gets a straight route from its start to the
/// middle of its finish.
/// </summary>
public static class CameraRoutes
{
    public struct Point
    {
        public float x, z, q;
        public float pitch, distance; // degrees down, and how far behind the player
        public Point(float x, float z, float q, float pitch = defaultPitch, float distance = defaultDistance)
        { this.x = x; this.z = z; this.q = q; this.pitch = pitch; this.distance = distance; }
    }

    public const float defaultPitch = 24f, defaultDistance = 4.6f;
    const float lookAhead = 7f;  // how far along the route (in x and z) the camera aims ahead of the player
    const float step = 0.5f;     // how finely the route is walked to find that point

    static readonly Dictionary<string, Point[]> designed = new Dictionary<string, Point[]>
    {
        // Bounce meadow (Meadow.cs): straight ahead over the islands, a little higher and further back than usual so
        // the next gap and the waddlers on the next island are in view. The way goes along q twice (at z 28 and 48.5).
        { "Bounce meadow", new[]
        {
            new Point(0, -3, 0, 26, 5.6f),
            new Point(0, 28, 0, 27, 5.8f),
            new Point(0, 28, 8, 27, 5.8f),
            new Point(0, 48.5f, 8, 27, 6f),
            new Point(0, 48.5f, 15.7f, 27, 6f),
            new Point(0, 66, 15.7f, 24, 5.4f),
        } },
        // Ridge run (Ridge.cs): the way is along q, so the 3D view just looks ahead (+z) over the ridge you stand on,
        // a little high and back so the whole block under you, and its edge in q, are in view
        { "Ridge run", new[]
        {
            new Point(0, -2, 0, 30, 6.5f),
            new Point(0, 2, 0, 30, 6.5f),
        } },
        // Ride the first island forward (q up), step across, ride the second one forward (q down), step ashore.
        { "Drifting islands", new[]
        {
            new Point(6, 0, 0, 28, 5.2f),
            new Point(12, 0, 6, 30, 5.6f),
            new Point(20, 0, 6, 30, 5.6f),
            new Point(24, 0, -6, 28, 5.2f),
            new Point(30, 0, 0),
        } },
        // Slide back (q down) until the shuttle touches the starting island, step on, ride it across through the
        // 4th dimension (q up), step off onto the far island.
        // Straight up the garden path (Garden.cs), a little higher and further back to take in the decorations.
        { "The 4D garden", new[]
        {
            new Point(0, -15, 0, 22, 6f),
            new Point(0, 6.5f, 0, 24, 6.6f),
            new Point(0, 6.5f, 8, 22, 6f),
            new Point(0, 10.5f, 8, 22, 6f),
            new Point(0, 10.5f, 0, 22, 6f),
            new Point(0, 16, 0, 22, 6f),
        } },
        // Puzzles.cs. Ghost doors: straight down the corridor, weaving through q to each door's gap.
        { "Ghost doors", new[]
        {
            new Point(0, 0, 0, 22, 5.2f),
            new Point(0, 7, 3.2f, 22, 5.2f), new Point(0, 9, 3.2f, 22, 5.2f),
            new Point(0, 15, -3.2f, 22, 5.2f), new Point(0, 17, -3.2f, 22, 5.2f),
            new Point(0, 23, 0, 22, 5.2f), new Point(0, 25, 0, 22, 5.2f),
            new Point(0, 31, 4.4f, 22, 5.2f), new Point(0, 33, 4.4f, 22, 5.2f),
            new Point(0, 38, 4.4f),
        } },
        // Rising pillars: onto the first pillar, ride it up (q up), over to the second, ride it up (q down), and on to
        // the ledge. Further back and higher while riding, so both pillars and the ledge are in view.
        { "Rising pillars", new[]
        {
            new Point(0, 0, -8, 24, 5.2f),
            new Point(0, 8, -8, 28, 6.5f),
            new Point(0, 8, 8, 30, 7.5f),
            new Point(0, 15, 8, 30, 7.5f),
            new Point(0, 15, -8, 28, 7f),
            new Point(0, 23, -8, 26, 5.6f),
        } },
        // Squeeze chimney: low and far back, so the walls and the ledge on top are in view while you climb.
        { "Squeeze chimney", new[]
        {
            new Point(0, -4, -6, 14, 7f),
            new Point(0, -1, 6, 8, 7.5f),
            new Point(0, 7, 6, 24, 6f),
        } },
        // Blind leap: steep, to look down over the edge at each ledge below.
        { "Blind leap", new[]
        {
            new Point(0, -1, -2, 34, 6f),
            new Point(0, 5, 3.5f, 45, 6.5f),
            new Point(0, 10, 3.5f, 45, 6.5f),
            new Point(0, 12, 0, 45, 6.5f),
            new Point(0, 21, 0, 40, 6f),
            new Point(0, 27, 0, 30, 5.5f),
        } },
        // The spire (Spire.cs) has its own way of looking: Levels.Climb.views by height, always at its axis (Round, below).
        // This is only the way up to its balloon, across the summit.
        { "The spire", new[]
        {
            new Point(0, -4, 26),
            new Point(0, 0, 26),
        } },
        // Switchback isles (Switchback.cs): along z, along q (the side view), along z, along q, along z to the
        // finish. The way in x and z is always +z, so the camera keeps looking ahead the whole way.
        { "Switchback isles", new[]
        {
            new Point(0, -3, 0, 26, 5.6f),
            new Point(0, 30, 0, 26, 5.6f),
            new Point(0, 30, 37, 26, 5.6f),
            new Point(0, 70, 37, 26, 5.6f),
            new Point(0, 70, 86, 26, 5.6f),
            new Point(0, 103, 86, 24, 5.4f),
        } },
        { "The shuttle", new[]
        {
            new Point(0, 0, 0),
            new Point(0, 0, -10),
            new Point(0, 7, -10, 30, 5.6f),
            new Point(0, 27, 10, 30, 5.6f),
            new Point(0, 34, 10),
            new Point(0, 36, 0),
        } },
    };

    static Levels.Level routeFor;
    static Point[] route;
    static Vector3 routeOffset;

    /// <summary>The route through a level, in world coordinates.</summary>
    public static Point[] Route(Levels.Level level)
    {
        float ox = 0, oz = 0, oq = 0;
        if (level.finish != null && level.finish.position != null)
        { ox = level.finish.position.x; oz = level.finish.position.z; oq = level.finish.position.q; }
        // the scene's path gets its offset only once the level manager has started, so the offset is part of the key
        if (level == routeFor && route != null && ox == routeOffset.x && oz == routeOffset.y && oq == routeOffset.z) return route;
        routeFor = level;
        routeOffset = new Vector3(ox, oz, oq);

        Point[] r;
        if (!designed.TryGetValue(level.name, out r))
        {
            var list = new List<Point> { new Point(level.start.x - ox, level.start.z - oz, level.start.q - oq) };
            if (level.finish != null)
            {
                Levels.Finish f = level.finish;
                list.Add(new Point((float)(f.from.x + f.to.x) / 2, (float)(f.from.z + f.to.z) / 2, (float)(f.from.q + f.to.q) / 2));
            }
            r = list.ToArray();
        }
        route = new Point[r.Length];
        for (int i = 0; i < r.Length; i++)
        {
            Point p = r[i];
            p.x += ox; p.z += oz; p.q += oq;
            route[i] = p;
        }
        return route;
    }

    /// <summary>
    /// The camera for a player at (x, z, q) in this level: the direction it looks in (yaw, degrees), its pitch and
    /// its distance. 'yaw' comes in as the camera's current yaw, kept where the route gives no direction.
    /// </summary>
    public static void At(Levels.Level level, float x, float z, float q, ref float yaw, out float pitch, out float distance)
    {
        Point[] r = Route(level);
        pitch = defaultPitch; distance = defaultDistance;
        if (r.Length == 0) return;
        if (r.Length == 1) { pitch = r[0].pitch; distance = r[0].distance; return; }

        // the nearest place on the route: segment i, fraction t
        int best = 0; float bestT = 0, bestD = float.MaxValue;
        for (int i = 0; i + 1 < r.Length; i++)
        {
            float t = Closest(r[i], r[i + 1], x, z, q);
            float d = Dist2(Lerp(r[i], r[i + 1], t), x, z, q);
            if (d < bestD) { bestD = d; best = i; bestT = t; }
        }
        Point here = Lerp(r[best], r[best + 1], bestT);
        pitch = here.pitch; distance = here.distance;
        // near the finish the camera sinks and draws back a little, so the whole balloon is in view
        Levels.Finish f = level.finish;
        if (f != null)
        {
            Vector4 m = f.Mooring(new Vector4(x, 0, z, q));
            float dx = m.x - x, dz = m.z - z, dq = m.q - q;
            float w = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(9f, 4f, Mathf.Sqrt(dx * dx + dz * dz + dq * dq)));
            pitch = Mathf.Lerp(pitch, Mathf.Min(pitch, f.viewPitch), w);
            distance = Mathf.Lerp(distance, Mathf.Max(distance, f.viewDistance), w);
        }

        // walk on along the route to the first place far enough away, in x and z, to look towards
        int seg = best; float t0 = bestT;
        Vector2 me = new Vector2(x, z);
        Vector2 aim = Vector2.zero; bool found = false;
        while (seg + 1 < r.Length)
        {
            float len = Mathf.Max(0.001f, Len(r[seg], r[seg + 1]));
            for (float t = t0; t <= 1f; t += step / len)
            {
                Point p = Lerp(r[seg], r[seg + 1], t);
                Vector2 d = new Vector2(p.x, p.z) - me;
                if (d.magnitude >= lookAhead) { aim = d; found = true; break; }
            }
            if (found) break;
            seg++; t0 = 0;
        }
        if (!found)
        {
            // near the end: keep looking the way the route last went in x and z
            for (int i = r.Length - 1; i > 0 && !found; i--)
            {
                Vector2 d = new Vector2(r[i].x - r[i - 1].x, r[i].z - r[i - 1].z);
                if (d.magnitude > 0.5f) { aim = d; found = true; }
            }
        }
        if (found) yaw = Mathf.Atan2(aim.x, aim.y) * Mathf.Rad2Deg;
    }

    /// <summary>
    /// The camera for a level that climbs round an axis (Levels.Climb), at (x, y, z, q): it looks at the axis from outside,
    /// 'ahead' of that by a few degrees round it. 'steer' is the direction W goes: straight at the axis, so A and D follow
    /// the ledges round. Close to the axis (on the summit) there is no telling which way round is: both keep what they were.
    /// </summary>
    public static void Round(Levels.Level level, float x, float y, float z, float q, ref float steer, out float yaw, out float pitch, out float distance)
    {
        float r = Mathf.Sqrt(x * x + z * z);
        if (r > 3.6f) steer = Mathf.Atan2(-x, -z) * Mathf.Rad2Deg;
        Levels.Climb.View v = level.climb.At(y);
        yaw = steer + v.ahead; pitch = v.pitch; distance = v.distance;
        Levels.Finish f = level.finish;
        if (f == null) return;
        Vector4 m = f.Mooring(new Vector4(x, y, z, q));
        float dy = m.y - y, dq = m.q - q;
        float w = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(8f, 4f, Mathf.Sqrt(r * r + 4 * dy * dy + dq * dq)));
        yaw = steer + v.ahead * (1 - w);
        pitch = Mathf.Lerp(pitch, f.viewPitch, w);
        distance = Mathf.Lerp(distance, f.viewDistance, w);
    }

    static Point Lerp(Point a, Point b, float t)
    {
        return new Point(a.x + (b.x - a.x) * t, a.z + (b.z - a.z) * t, a.q + (b.q - a.q) * t,
                         a.pitch + (b.pitch - a.pitch) * t, a.distance + (b.distance - a.distance) * t);
    }

    static float Len(Point a, Point b)
    {
        float dx = b.x - a.x, dz = b.z - a.z, dq = b.q - a.q;
        return Mathf.Sqrt(dx * dx + dz * dz + dq * dq);
    }

    static float Dist2(Point p, float x, float z, float q)
    {
        float dx = p.x - x, dz = p.z - z, dq = p.q - q;
        return dx * dx + dz * dz + dq * dq;
    }

    static float Closest(Point a, Point b, float x, float z, float q)
    {
        float dx = b.x - a.x, dz = b.z - a.z, dq = b.q - a.q;
        float l2 = dx * dx + dz * dz + dq * dq;
        if (l2 < 1e-6f) return 0;
        return Mathf.Clamp01(((x - a.x) * dx + (z - a.z) * dz + (q - a.q) * dq) / l2);
    }
}
