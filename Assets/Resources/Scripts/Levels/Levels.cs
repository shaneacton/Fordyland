using System;

/// <summary>Every level the player can pick, in order. Each piece's shape is in world coordinates.</summary>
public static class Levels
{
    public class Piece
    {
        public string name, kind;
        public Func<Mesh4> shape;
        public Vector4 position = Vector4.zero;
        // how far the piece moves in x, y, z for each step in q: a player standing on it is carried along
        public UnityEngine.Vector3 drift = UnityEngine.Vector3.zero;
        // a decoration: drawn in this colour (Shaders/Decor) instead of the platforms' look; solid false: walk through it
        public UnityEngine.Color? color;
        public bool solid = true;
        // a look from LevelManager.LookMaterial ("isle", "moss", "glow", ...; Dusk.cs), tinted by color; null: as above
        public string look;
        // sweep: slides back and forth along q by itself (amplitude in q, seconds per swing, phase), LevelManager
        public UnityEngine.Vector3 sweep = UnityEngine.Vector3.zero;
        // hazard: touching it puts you back at the level's start (no level has one now: the sweeper was removed)
        public bool hazard;
        // decoration (Dusk.cs, Garden.cs): when solid, each separate part gets its own collider (LevelManager.Load),
        // and the 3D camera is never pulled in by it (PlayerController), so passing a tree doesn't jolt the view
        public bool decoration;
        // spring: standing on it throws you this high (Spire.cs: the bounce caps). Its shape is round the origin, at 'position'
        public float spring;
        // loose: it shakes when you stand on it, drops, and comes back a little later (Spire.cs: the loose stones)
        public bool loose;
        // asDrawn: it collides exactly as it is drawn, dents and all (a mesh collider that isn't convex), for lumpy rock
        public bool asDrawn;

        /// <summary>Makes a lump of rock solid: the roots under the islands and the islands in the sky. All rock is, or you
        /// pass through where you want to kick off it. 'rise': how much higher it is for each step in q.</summary>
        public Piece Rock(double rise = 0)
        {
            solid = asDrawn = true;
            drift = new UnityEngine.Vector3(0, (float)rise, 0);
            return this;
        }
    }

    public class Level
    {
        public string name;
        public string hint;            // shown when the level starts
        public Vector4 start;          // where the player appears, and comes back to after a fall
        public float fallLimit = -10;  // below this height the player is put back at the start
        public Piece[] pieces;
        public Finish finish;          // reaching it ends the level
        public string sky;             // "dusk": the sunset sky and haze of LevelManager.ApplySky; null: the plain sky
        public Checkpoint[] checkpoints; // passing one: falls and bumps put you back there instead of at the start
        public Walker[] walkers;       // waddling enemies (Meadow.cs): land on one's head to squash it
        public Tip[] tips;             // a message shown the first time you come near a spot
        public WayArrow[] arrows;      // arrows pointing the way in the side view (WayArrows.cs)
        public Climb climb;            // a climb round an upright axis (Spire.cs); null: any other level
    }

    /// <summary>
    /// A level that climbs round the upright axis at x 0, z 0 (Spire.cs). A and D go round it, W and S towards it and
    /// away, and the camera looks at it from outside, turning with you (PlayerController, CameraRoutes). Falling 'catchBelow'
    /// under the ground of the last checkpoint puts you back there, and a line shows how high you are (LevelManager).
    /// </summary>
    public class Climb
    {
        public float bottom, top;      // the heights the line runs between
        public float catchBelow = 5;
        // before the first checkpoint: standing no higher than fellTo after you stood at fellFrom or higher is a fall too
        public float fellTo = float.NegativeInfinity, fellFrom;
        public View[] views;           // the camera on the way up, lowest first
        public Vector4[] way;          // places on the way, for the check on what is in sight (SightAlongTheWay.cs)

        /// <summary>The camera at a height: degrees down, how far off, and how many degrees it looks ahead round the axis.</summary>
        public struct View
        {
            public float y, pitch, distance, ahead;
            public View(float y, float pitch, float distance, float ahead) { this.y = y; this.pitch = pitch; this.distance = distance; this.ahead = ahead; }
        }

        public View At(float y)
        {
            int i = 0;
            while (i + 1 < views.Length && views[i + 1].y < y) i++;
            View a = views[i], b = views[Math.Min(i + 1, views.Length - 1)];
            float t = b.y > a.y ? UnityEngine.Mathf.SmoothStep(0, 1, UnityEngine.Mathf.Clamp01((y - a.y) / (b.y - a.y))) : 0;
            return new View(y, a.pitch + (b.pitch - a.pitch) * t, a.distance + (b.distance - a.distance) * t, a.ahead + (b.ahead - a.ahead) * t);
        }
    }

    /// <summary>A checkpoint: a band across the way at 'at' (x within 'halfWidth', z from at.z to at.z + depth,
    /// above at.y - 3). Passing it, falls and bumps bring you back to 'at' (LevelManager).</summary>
    public class Checkpoint
    {
        public string name;
        public Vector4 at;
        public float halfWidth = 4.5f, depth = 3f;
        public string tip;             // shown under "Checkpoint!" when it is reached
        public float q0 = -40, q1 = 40; // where along q its lantern stands (the bed it is on, Beds.cs)
        // alongQ (Ridge.cs, a side-view level): the band is across q instead, from at.q - 0.5 to at.q + depth, at any
        // x and z; its lantern stands at q at.q - 1 and keeps to your x and z, so the side view always shows it
        public bool alongQ;
        // ring (Switchback.cs): a gold ring on the ground at 'at' (its centre, at.y - 2) instead of a band and a lantern,
        // reached by standing in it: within ringRadius in x, z and q. It marks where control hands over between views
        public bool ring;
        public const float ringRadius = 2.1f;
        // ledge (Spire.cs): reached by standing on the ledge at 'at': within ledgeRadius in x and z, at its q0..q1, and no
        // lower than its ground (at.y - 2). Its lantern stands at 'lamp' (x and z)
        public bool ledge;
        public UnityEngine.Vector2 lamp;
        public const float ledgeRadius = 2.6f;

        public bool Reached(Vector4 p)
        {
            if (ledge)
            {
                float dx = p.x - at.x, dz = p.z - at.z;
                return dx * dx + dz * dz <= ledgeRadius * ledgeRadius && p.q >= q0 - 0.2f && p.q <= q1 + 0.2f && p.y > at.y - 2 && p.y < at.y + 1;
            }
            if (ring)
                return System.Math.Abs(p.x - at.x) <= ringRadius && System.Math.Abs(p.z - at.z) <= ringRadius
                    && System.Math.Abs(p.q - at.q) <= ringRadius && p.y > at.y - 3;
            if (alongQ) return p.q >= at.q - 0.5f && p.q <= at.q + depth && p.y > at.y - 3;
            return System.Math.Abs(p.x - at.x) <= halfWidth && p.z >= at.z - 0.5f && p.z <= at.z + depth && p.y > at.y - 3;
        }
    }

    /// <summary>A waddling enemy walking back and forth from 'from' to 'to' (its feet, on the ground) at 'speed'.
    /// It lives at whatever q you are at, so moving through the 4th dimension never leaves it behind.</summary>
    public class Walker
    {
        public string name = "Waddler";
        public UnityEngine.Vector3 from, to;
        public float speed = 1.4f;
        public float phase;            // 0..1: how far along its walk it starts
        // alongQ (Ridge.cs): it walks back and forth in q, from q0 to q1, at the height of 'from', and keeps to your
        // x and z instead, so the side view always shows it and only q and height decide a touch
        public bool alongQ;
        public float q0, q1;
        // shown (and able to touch you) only while you are within these q and z (Switchback.cs: each stretch's own
        // enemies); outside it is hidden. The defaults: everywhere
        public float qMin = float.NegativeInfinity, qMax = float.PositiveInfinity;
        public float zMin = float.NegativeInfinity, zMax = float.PositiveInfinity;
        public bool gem;               // it wears a gem on its head, and drops it when you beat it (Gems.cs)
        public Walker Wearing() { gem = true; return this; }
    }

    /// <summary>A message shown once per visit, the first time you are within 'radius' of 'at' (x and z).</summary>
    public class Tip
    {
        public float x, z, radius = 4;
        public string title, text;
        public float y = float.NaN;    // a climb (Spire.cs): only when you are within 'tall' of this height too
        public float tall = 3;
        public bool stays;             // shown for as long as you are there, not only for a moment
    }

    /// <summary>
    /// The finish: where the balloon that takes you to the next level is moored (Balloon.cs), a line on a platform's top
    /// from 'from' to 'to' (which must differ in q). Nothing of it is solid; the player reaches it by coming within
    /// 'radius' (x and z) in that q range, and then hops into the basket. 'position' is added, as for pieces.
    /// </summary>
    public class Finish
    {
        public Vec4 from, to;
        public double radius = 2.5;
        public Vector4 position = Vector4.zero;
        public const float reachHeight = 3.15f; // how far above the ground there the player still counts as at it
        // alongQ (Ridge.cs, reached along q): the balloon stands at one q, 'mooring' past the range's start, and keeps to your x and z within the
        // radius. Otherwise it stands at one x and z and keeps to your q within from.q..to.q
        public bool alongQ;
        public float mooring;
        const float edge = 0.45f; // its basket stays whole on the ground in q: beyond the range there is a gap or a low wall
        // how the 3D camera takes the balloon in as you come near (CameraRoutes.At), and how far off it watches the ride
        public float viewPitch = 13, viewDistance = 8, rideDistance = 11;

        /// <summary>Where the balloon stands (the ground under its basket) for a player at p.</summary>
        public Vector4 Mooring(Vector4 p)
        {
            float lo = (float)Math.Min(from.q, to.q), hi = (float)Math.Max(from.q, to.q);
            float q = alongQ ? lo + mooring : UnityEngine.Mathf.Clamp(p.q - position.q, lo + edge, hi - edge);
            float t = (q - (float)from.q) / (float)(to.q - from.q);
            float x = UnityEngine.Mathf.Lerp((float)from.x, (float)to.x, t), y = UnityEngine.Mathf.Lerp((float)from.y, (float)to.y, t),
                  z = UnityEngine.Mathf.Lerp((float)from.z, (float)to.z, t);
            if (alongQ)
            {
                float r = (float)radius;
                x = UnityEngine.Mathf.Clamp(p.x - position.x, x - r, x + r);
                z = UnityEngine.Mathf.Clamp(p.z - position.z, z - r, z + r);
            }
            return new Vector4(x + position.x, y + position.y, z + position.z, q + position.q);
        }

        /// <summary>Whether its ground is there at this q.</summary>
        public bool Over(float q)
        {
            q -= position.q;
            return q > Math.Min(from.q, to.q) - 0.1 && q < Math.Max(from.q, to.q) + 0.1;
        }

        public bool Reached(Vector4 p)
        {
            double x = p.x - position.x, y = p.y - position.y, z = p.z - position.z, q = p.q - position.q;
            double lo = Math.Min(from.q, to.q), hi = Math.Max(from.q, to.q);
            if (q < lo || q > hi) return false;
            double t = (q - from.q) / (to.q - from.q);
            double cx = from.x + (to.x - from.x) * t, cy = from.y + (to.y - from.y) * t, cz = from.z + (to.z - from.z) * t;
            double dx = x - cx, dz = z - cz;
            return dx * dx + dz * dz <= radius * radius && y >= cy && y <= cy + reachHeight;
        }
    }

    // a finish on top of a stone at (x, z), for its whole q range
    static Finish StoneFinish(double x, double z, double fromQ, double toQ)
    {
        return new Finish { from = new Vec4(x, stoneHeight, z, fromQ), to = new Vec4(x, stoneHeight, z, toQ) };
    }

    const double stoneHeight = 4, stoneBottom = 3, stoneTop = 3.5;
    const int sides = 12;

    // A round stone at (x, z) that is there only from q 'fromQ' to q 'toQ'.
    static Piece Stone(string name, double x, double z, double fromQ, double toQ)
    {
        return new Piece
        {
            name = name, kind = "stone",
            shape = () => Shapes4.SweptPlatform(new Vec4(x, 0, z, fromQ), new Vec4(x, 0, z, toQ), stoneHeight, stoneBottom, stoneTop, sides)
        };
    }

    // A round island that drifts from one place to another as q goes from 'from.q' to 'to.q'.
    static Piece Island(string name, Vec4 from, Vec4 to, string kind = "island")
    {
        double dq = to.q - from.q;
        return new Piece
        {
            name = name, kind = kind,
            shape = () => Shapes4.SweptPlatform(from, to, stoneHeight, stoneBottom, stoneTop, sides),
            drift = new UnityEngine.Vector3((float)((to.x - from.x) / dq), (float)((to.y - from.y) / dq), (float)((to.z - from.z) / dq))
        };
    }

    // The part from q0 to q1 of a round island that drifts from one place to another (as Island), for one with gaps
    static Piece Part(string name, Vec4 from, Vec4 to, double q0, double q1, string kind = "island")
    {
        double a = (q0 - from.q) / (to.q - from.q), b = (q1 - from.q) / (to.q - from.q);
        return Island(name, Between(from, to, a), Between(from, to, b), kind);
    }

    // a low wall across a round stone at (x, z)
    static Piece StoneWall(double x, double z, double q0, double q1, double height)
    {
        return Beds.Wall("Low wall across the 4th dimension", x, z, stoneTop, q0, q1, stoneHeight, height, sides);
    }

    // a low wall on a Part
    static Piece PartWall(Vec4 from, Vec4 to, double q0, double q1, double height)
    {
        double dq = to.q - from.q;
        Vec4 at = Between(from, to, (q0 - from.q) / dq);
        return Beds.Wall("Low wall across the 4th dimension", at.x, at.z, stoneTop, q0, q1, stoneHeight, height, sides,
                         new UnityEngine.Vector3((float)((to.x - from.x) / dq), 0, (float)((to.z - from.z) / dq)));
    }

    static Vec4 Between(Vec4 a, Vec4 b, double t)
    {
        return new Vec4(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t, a.q + (b.q - a.q) * t);
    }

    // where the shuttle and the two drifting islands go
    static readonly Vec4 shuttleFrom = new Vec4(0, 0, 7, -10), shuttleTo = new Vec4(0, 0, 27, 10),
        firstFrom = new Vec4(0, 0, 0, -6), firstTo = new Vec4(12, 0, 0, 6), secondFrom = new Vec4(24, 0, 0, -6), secondTo = new Vec4(20, 0, 0, 6);

    static Piece[] ShuttlePieces()
    {
        var list = new System.Collections.Generic.List<Piece>();
        foreach (Beds.Bed b in Dusk.startBeds) list.Add(Stone("Starting island", 0, 0, b.q0, b.q1));
        list.Add(StoneWall(0, 0, -6.9, -6.2, 0.9));
        list.Add(StoneWall(0, 0, 7.6, 8.3, 0.9));
        foreach (Beds.Bed b in Dusk.shuttleBeds) list.Add(Part("Shuttle", shuttleFrom, shuttleTo, b.q0, b.q1, "shuttle"));
        // one at either end, where the ride stops, and two on either side of the gap, so that one is in sight from its rims too
        list.Add(PartWall(shuttleFrom, shuttleTo, -10, -9.6, 0.8));
        list.Add(PartWall(shuttleFrom, shuttleTo, -7.4, -6.7, 0.8));
        list.Add(PartWall(shuttleFrom, shuttleTo, -4.1, -3.4, 0.8));
        list.Add(PartWall(shuttleFrom, shuttleTo, 3.4, 4.1, 0.8));
        list.Add(PartWall(shuttleFrom, shuttleTo, 6.6, 7.3, 0.8));
        list.Add(PartWall(shuttleFrom, shuttleTo, 9.5, 10, 0.8));
        foreach (Beds.Bed b in Dusk.farBeds) list.Add(Stone("Far island", 0, 34, b.q0, b.q1));
        list.Add(StoneWall(0, 34, 7.8, 8.5, 0.9));
        list.Add(StoneWall(0, 34, -7.9, -7.2, 0.9));
        return Dusk.Dress(list.ToArray());
    }

    public static readonly Level[] all =
    {
        Meadow.level, // Meadow.cs: an easy 3D run with waddlers and checkpoints
        Ridge.level,  // Ridge.cs: a side-view platformer along the 4th dimension
        Switchback.level, // Switchback.cs: 3D and side-view stretches by turns, a gold ring at each hand-over
        new Level
        {
            name = "The shuttle",
            hint = "Hop with Z, ride the shuttle with X to the balloon. Jump: it takes you along",
            start = new Vector4(0, 8, 0, 0),
            sky = "dusk",
            // Dusk.cs gives these the floating-island look and adds the 4D dressing round them.
            // Laid out straight ahead (z), where the camera looks at the start. The islands lie in beds along q with gaps
            // between them (Beds.cs); at q -10 the shuttle touches the starting island, at q 10 the far one. The shuttle
            // has two low walls on either half and a gap in the middle. The finish is on the far island's middle bed: straight
            // ahead of you at the start, and one hop back along q when you arrive
            pieces = ShuttlePieces(),
            finish = StoneFinish(0, 34, -3, 1.8)
        },
        new Level
        {
            name = "Drifting islands",
            hint = "Islands drift as you move through the 4th dimension: ride them, jump what's on them",
            start = new Vector4(6, 8, 0, 0),
            sky = "dusk",
            pieces = new[]
            {
                Island("First island", firstFrom, firstTo),
                PartWall(firstFrom, firstTo, -6, -5.6, 0.8), // where the ride stops, at either end
                PartWall(firstFrom, firstTo, -2.6, -1.9, 0.8),
                PartWall(firstFrom, firstTo, 2.2, 2.9, 0.8),
                PartWall(firstFrom, firstTo, 5.6, 6, 0.8),
                Part("Second island", secondFrom, secondTo, -6, -2.3),
                Part("Second island", secondFrom, secondTo, -0.5, 6),
                PartWall(secondFrom, secondTo, 2.1, 2.8, 0.8),
                PartWall(secondFrom, secondTo, 5.6, 6, 0.8),
                PartWall(secondFrom, secondTo, -6, -5.3, 0.8), // in sight from where you step over to the far shore
                Stone("Far shore", 30, 0, -5.2, 0.4),
                StoneWall(30, 0, -1.6, -0.9, 0.9),
                Stone("Far shore", 30, 0, 2, 4),
            },
            finish = StoneFinish(30, 0, -5.2, -1.6)
        },
        // Puzzles.cs: one new way to use the 4th dimension each
        Puzzles.ghostDoors,
        Puzzles.risingPillars,
        Puzzles.squeezeChimney,
        Puzzles.blindLeap,
        Spire.level,  // Spire.cs: a climb round and up a giant rock spire
        Garden.level, // Garden.cs: a garden of 4D decorations
    };
}
