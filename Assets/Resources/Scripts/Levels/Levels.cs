using System;

/// <summary>Every level the player can pick, in order. Each piece's shape is in world coordinates.</summary>
public static class Levels
{
    public class Piece
    {
        public string name, kind;
        public Func<Mesh4> shape;
        public Vector4 position = Vector4.zero;
    }

    public class Level
    {
        public string name;
        public string hint;            // shown when the level starts
        public Vector4 start;          // where the player appears, and comes back to after a fall
        public float fallLimit = -10;  // below this height the player is put back at the start
        public Piece[] pieces;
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
    static Piece Island(string name, Vec4 from, Vec4 to)
    {
        return new Piece
        {
            name = name, kind = "island",
            shape = () => Shapes4.SweptPlatform(from, to, stoneHeight, stoneBottom, stoneTop, sides)
        };
    }

    public static readonly Level[] all =
    {
        new Level
        {
            name = "The sliding path",
            hint = "W A S D to move, Space to jump, Z / X to slide through the 4th dimension",
            start = new Vector4(0, 15, 0, 0),
            pieces = new[] { new Piece { name = "Path", kind = "path", shape = Path4.Shape } }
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
            }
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
            }
        },
    };
}
