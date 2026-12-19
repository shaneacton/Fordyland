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
    }

    public class Level
    {
        public string name;
        public string hint;            // shown when the level starts
        public Vector4 start;          // where the player appears, and comes back to after a fall
        public float fallLimit = -10;  // below this height the player is put back at the start
        public Piece[] pieces;
        public Finish finish;          // reaching it ends the level
    }

    /// <summary>
    /// The finish line: a thin round pad lying on a platform's top, from 'from' to 'to' (its bottom centre, which
    /// must differ in q, so a pad on a sliding platform slides with it). It is not solid; the player reaches it by
    /// standing over it within that q range. 'position' is added, as for pieces.
    /// </summary>
    public class Finish
    {
        public Vec4 from, to;
        public double radius = 2.5;
        public Vector4 position = Vector4.zero;
        public const double thickness = 0.15;
        public const float reachHeight = 3; // how far above the pad the player still counts as on it

        public Piece Piece()
        {
            Vec4 a = from, b = to; double r = radius;
            return new Piece { name = "Finish line", kind = "finish", position = position,
                shape = () => Shapes4.SweptPlatform(a, b, thickness, r, r, sides) };
        }

        public bool Reached(Vector4 p)
        {
            double x = p.x - position.x, y = p.y - position.y, z = p.z - position.z, q = p.q - position.q;
            double lo = Math.Min(from.q, to.q), hi = Math.Max(from.q, to.q);
            if (q < lo || q > hi) return false;
            double t = (q - from.q) / (to.q - from.q);
            double cx = from.x + (to.x - from.x) * t, cy = from.y + (to.y - from.y) * t, cz = from.z + (to.z - from.z) * t;
            double dx = x - cx, dz = z - cz;
            return dx * dx + dz * dz <= radius * radius && y >= cy && y <= cy + thickness + reachHeight;
        }
    }

    // a finish pad on top of a stone at (x, z), for its whole q range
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

    public static readonly Level[] all =
    {
        new Level
        {
            name = "The shuttle",
            hint = "Reach the pink finish! W A S D move, Space jumps, Z / X move the shuttle",
            start = new Vector4(0, 8, 0, 0),
            pieces = new[]
            {
                // laid out straight ahead (z), where the camera looks at the start
                Stone("Starting island", 0, 0, -12, 12),
                // at q -10 it touches the starting island, at q 10 the far one
                Island("Shuttle", new Vec4(0, 0, 7, -10), new Vec4(0, 0, 27, 10), "shuttle"),
                Stone("Far island", 0, 34, -12, 12),
            },
            finish = StoneFinish(0, 34, -12, 12)
        },
        new Level
        {
            name = "Drifting islands",
            hint = "Islands drift as you move through the 4th dimension: ride them across",
            start = new Vector4(6, 8, 0, 0),
            pieces = new[]
            {
                Island("First island", new Vec4(0, 0, 0, -6), new Vec4(12, 0, 0, 6)),
                Island("Second island", new Vec4(24, 0, 0, -6), new Vec4(20, 0, 0, 6)),
                Stone("Far shore", 30, 0, -6, 6),
            },
            finish = StoneFinish(30, 0, -6, 6)
        },
        new Level
        {
            name = "Stepping stones",
            hint = "A stone missing? Press Z or X to find it in the 4th dimension",
            start = new Vector4(0, 8, 0, 0),
            pieces = new[]
            {
                Stone("First stone", 0, 0, -4, 4),
                Stone("Second stone", 9, 0, -4, 12),
                Stone("Hidden stone", 18, 0, 6, 12),
                Stone("Last stone", 27, 0, -4, 4),
            },
            finish = StoneFinish(27, 0, -4, 4)
        },
        new Level
        {
            name = "The sliding path",
            hint = "The path slides as you move through the 4th dimension: Z / X to follow it to the pink finish",
            start = new Vector4(0, 15, 0, 0),
            pieces = new[] { new Piece { name = "Path", kind = "path", shape = Path4.Shape } },
            // the far end of the path, where it has slid to by q 10 (Path4: from (0, 0, 0, -5) to (25, 0, 5, 10), 5 high);
            // LevelManager gives it the scene Path's offset, as the path itself
            finish = new Finish { from = new Vec4(20, 5, 4, 7), to = new Vec4(25, 5, 5, 10), radius = 3 }
        },
    };
}
