using System.Collections.Generic;
using Color = UnityEngine.Color;

/// <summary>
/// Six puzzle levels, each teaching one more way to use the 4th dimension (q), in this order:
/// Phantom bridge (shift in mid-air), Ghost doors (walls solid over part of q only), Rising pillars (platforms whose
/// height changes with q: ride them like lifts), Squeeze chimney (walls that close in along q, for wall jumps),
/// Blind leap (landings only the side view shows), The sweeper (hazards sliding along q by themselves).
///
/// Looks keep one meaning each: "isle"/"farisle" ground stays put, "rune" (violet moss with glowing runes) is anything
/// that is different at another q, and the hot "glow" is only ever a hazard. Coordinates are world coordinates.
/// </summary>
public static class Puzzles
{
    static readonly Color grass = Dusk.grass, moss = Dusk.moss, rock = new Color(0.78f, 0.7f, 0.66f),
        fire = new Color(1f, 0.38f, 0.16f), embers = new Color(0.75f, 0.2f, 0.1f);

    // a solid 4D box: from x0 to x1, y0 to y1, z0 to z1, q0 to q1
    static Levels.Piece Box(string name, string kind, string look, Color color,
                            double x0, double x1, double y0, double y1, double z0, double z1, double q0, double q1)
    {
        return new Levels.Piece { name = name, kind = kind, look = look, color = color,
            shape = () => Decor4.Block(x0, x1, y0, y1, z0, z1, q0, q1) };
    }

    // ground that is the same at every q it spans, its top at 4 (where the isle look puts its grass)
    static Levels.Piece Ground(string name, double x0, double x1, double z0, double z1, double q0, double q1)
    {
        return Box(name, "island", "isle", grass, x0, x1, 0, 4, z0, z1, q0, q1);
    }

    // a finish pad lying on a top at height y, over (x, z), from q0 to q1
    static Levels.Finish Pad(double x, double y, double z, double q0, double q1, double radius = 2)
    {
        return new Levels.Finish { from = new Vec4(x, y, z, q0), to = new Vec4(x, y, z, q1), radius = radius };
    }

    // ------------------------------------------------------------------ 1. Phantom bridge

    // The gap is far too wide to jump. The bridge over it is there only further along q, so you jump, then tap X in
    // mid-air and it appears under you. Halfway over, the second half is back along q: jump and tap Z.
    public static readonly Levels.Level phantomBridge = new Levels.Level
    {
        name = "Phantom bridge",
        hint = "The bridge is further along the 4th dimension: jump, then tap X in mid-air",
        start = new Vector4(0, 6, 0, -0.5f),
        sky = "dusk",
        pieces = new[]
        {
            Ground("Cliff", -3, 3, -4, 4, -4, 0.5),
            Box("Phantom bridge (first half)", "bridge", "rune", moss, -1.3, 1.3, 3.4, 4, 6, 13.5, 2, 4),
            Box("Phantom bridge (second half)", "bridge", "rune", moss, -1.3, 1.3, 3.4, 4, 15.5, 22, -2, 0),
            Ground("Far cliff", -3.5, 3.5, 24, 32, -4, 4),
        },
        finish = Pad(0, 4, 28.5, -4, 4, 2.5)
    };

    // ------------------------------------------------------------------ 2. Ghost doors

    // a wall across the corridor at z, too tall to jump and too wide to get round, solid at every q except from gap0 to gap1
    static IEnumerable<Levels.Piece> Door(string name, double z, double gap0, double gap1)
    {
        const double q0 = -6, q1 = 6;
        if (gap0 > q0) yield return Box(name, "ghost-wall", "rune", moss, -8, 8, 4, 11, z - 0.5, z + 0.5, q0, gap0);
        if (gap1 < q1) yield return Box(name, "ghost-wall", "rune", moss, -8, 8, 4, 11, z - 0.5, z + 0.5, gap1, q1);
    }

    static Levels.Piece[] DoorPieces()
    {
        var list = new List<Levels.Piece> { Ground("Corridor", -3, 3, -3, 42, -6, 6) };
        list.AddRange(Door("Ghost door 1", 8, 2, 4.5));
        list.AddRange(Door("Ghost door 2", 16, -4.5, -2));
        list.AddRange(Door("Ghost door 3", 24, -1, 1));
        list.AddRange(Door("Ghost door 4", 32, 4, 6));
        return list.ToArray();
    }

    public static readonly Levels.Level ghostDoors = new Levels.Level
    {
        name = "Ghost doors",
        hint = "Each door is open somewhere along the 4th dimension: the right-hand view shows where",
        start = new Vector4(0, 6, 0, 0),
        sky = "dusk",
        pieces = DoorPieces(),
        finish = Pad(0, 4, 38, -6, 6, 2.5)
    };

    // ------------------------------------------------------------------ 3. Rising pillars

    // a round pillar at (x, z) whose top is at height top0 at q -8 and top1 at q 8; standing on it, Z / X lift you
    static Levels.Piece Pillar(string name, double x, double z, double top0, double top1, double radius = 2)
    {
        const double q0 = -8, q1 = 8, tall = 10;
        var from = new Vec4(x, top0 - tall, z, q0);
        var to = new Vec4(x, top1 - tall, z, q1);
        return new Levels.Piece { name = name, kind = "pillar", look = "rune", color = moss,
            shape = () => Shapes4.SweptPlatform(from, to, tall, radius * 0.85, radius, 12),
            drift = new UnityEngine.Vector3(0, (float)((top1 - top0) / (q1 - q0)), 0) };
    }

    public static readonly Levels.Level risingPillars = new Levels.Level
    {
        name = "Rising pillars",
        hint = "Stand on a pillar and hold X or Z: it rises and sinks through the 4th dimension",
        start = new Vector4(0, 6, 0, -8),
        sky = "dusk",
        fallLimit = -8,
        pieces = new[]
        {
            Ground("Start", -3, 3, -3, 3.5, -8, 8),
            Pillar("Rising pillar", 0, 8, 4, 12),
            Pillar("Sinking pillar", 0, 15, 14, 6),
            Box("High ledge", "island", "farisle", grass, -3.5, 3.5, 8, 14, 19, 26, -8, 8),
        },
        finish = Pad(0, 14, 23, -8, 8, 2.2)
    };

    // ------------------------------------------------------------------ 4. Squeeze chimney

    // one side wall of the chimney: its inner face is 'wide' from the middle at q -6 and 'narrow' at q 6
    static Levels.Piece ChimneyWall(string name, int side, double wide, double narrow)
    {
        const double q0 = -6, q1 = 6, thick = 1.2, y0 = 4, y1 = 14, z0 = -1.5, z1 = 2;
        return new Levels.Piece { name = name, kind = "squeeze-wall", look = "rune", color = moss, shape = () =>
            // a box swept along q while it slides in x: a straight shear, so every cell stays flat
            Decor4.Block(0, thick, y0, y1, z0, z1, q0, q1).Transformed(p =>
            {
                double t = (p.q - q0) / (q1 - q0), inner = wide + (narrow - wide) * t;
                return new Vec4(side * (inner + p.x), p.y, p.z, p.q);
            }) };
    }

    public static readonly Levels.Level squeezeChimney = new Levels.Level
    {
        name = "Squeeze chimney",
        hint = "Hold X to squeeze the walls in, then wall jump: A or D into a wall, Space",
        start = new Vector4(0, 6, -4, -6),
        sky = "dusk",
        pieces = new[]
        {
            Ground("Chimney floor", -5, 5, -12, 2, -6, 6),
            ChimneyWall("Squeezing wall (left)", -1, 3.6, 0.6),
            ChimneyWall("Squeezing wall (right)", 1, 3.6, 0.6),
            Box("Chimney back", "island", "farisle", rock, -5, 5, 0, 11, 2, 3, -6, 6),
            Box("Top ledge", "island", "farisle", grass, -5, 5, 0, 11, 3, 10, -6, 6),
        },
        finish = Pad(0, 11, 6.5, -6, 6, 2.2)
    };

    // ------------------------------------------------------------------ 5. Blind leap

    // Ahead is only sky. The side view shows ledges lower down, further along q: walk off and shift as you fall.
    public static readonly Levels.Level blindLeap = new Levels.Level
    {
        name = "Blind leap",
        hint = "Nothing ahead? The right-hand view shows ledges below, further along the 4th",
        start = new Vector4(0, 6, -1, -2),
        sky = "dusk",
        fallLimit = -22,
        pieces = new[]
        {
            Ground("Cliff top", -3, 3, -4, 4, -6, 1),
            Box("Hidden ledge", "ledge", "rune", moss, -2.5, 2.5, -2, -1, 1.5, 11, 2.5, 5.5),
            Box("Deeper ledge", "ledge", "rune", moss, -2.5, 2.5, -7, -6, 9, 22, -2, 1.8),
            Box("Valley floor", "island", "farisle", grass, -4, 4, -14, -11, 21, 31, -6, 6),
        },
        finish = Pad(0, -11, 27, -6, 6, 2.5)
    };

    // ------------------------------------------------------------------ 6. The sweeper

    // a band of fire across the walkway from z0 to z1, 'high' tall, 2.4 wide in q (slow and wide, so it reads as something sliding past, not a flicker), sliding along q by itself; and
    // under it, from 'trail' on, its trail of embers: harmless, flat on the floor, sliding with it, so the floor ahead
    // glows when the flame passes your q, and the side view shows where it is before you step in
    static IEnumerable<Levels.Piece> Flame(string name, double trail, double z0, double z1, double high, double amplitude, double period, double phase)
    {
        var sweep = new UnityEngine.Vector3((float)amplitude, (float)period, (float)phase);
        yield return new Levels.Piece { name = name, kind = "hazard", look = "flame", color = fire, solid = false, hazard = true,
            shape = () => Decor4.Block(-2.5, 2.5, 4, 4 + high, z0, z1, -1.2, 1.2), sweep = sweep };
        yield return new Levels.Piece { name = name + " (its trail of embers: harmless)", kind = "embers", look = "ember",
            color = embers, solid = false, shape = () => Decor4.Block(-2.5, 2.5, 4.02, 4.14, trail, z1, -1.2, 1.2), sweep = sweep };
    }

    static Levels.Piece[] SweeperPieces()
    {
        var list = new List<Levels.Piece> { Ground("Walkway", -2.5, 2.5, -3, 40, -6, 6) };
        list.AddRange(Flame("Low flame", -3, 8, 12, 0.6, 5, 8, 0));
        list.AddRange(Flame("Wall of fire", 12, 17, 21, 5, 4, 8.8, 1.2));
        list.AddRange(Flame("Low flame (fast)", 21, 26, 30, 0.6, 5, 6, 0));
        list.AddRange(Flame("Low flame (slow)", 21, 26, 30, 0.6, 5, 10.4, 2.5));
        return list.ToArray();
    }

    public static readonly Levels.Level sweeper = new Levels.Level
    {
        name = "The sweeper",
        hint = "Watch the right-hand view: jump the low flames, dodge the fire wall at the ends",
        start = new Vector4(0, 6, -1, 0),
        sky = "dusk",
        pieces = SweeperPieces(),
        finish = Pad(0, 4, 36, -6, 6, 2.2)
    };

    // ------------------------------------------------------------------ 7. The tower

    // A climb of 24 steps, 1.3 apart: one jump up, but two steps (2.6) are higher than a double jump reaches, so you
    // can't stay on one side. The steps take turns left and right of the middle, and each is there only over a band
    // of q, a different band from the step before: standing on one, the next one up is missing until you jump and
    // shift into its band in mid-air. The two sides overlap a little in the middle, so standing at a step's inner edge
    // the side view shows the next step's band. Every 8 steps a wide landing, solid at every q, catches a fall.
    const double towerRise = 1.3, towerBase = 4;

    static Levels.Piece[] TowerPieces()
    {
        var list = new List<Levels.Piece> { Ground("Foot of the tower", -4, 4, -3, 3, -6, 6) };
        // each section's bands, in q: wide and simple, then three places, then narrow ones far apart
        double[][] bands =
        {
            new[] { -6, -0.8 }, new[] { 0.8, 6 },
            new[] { -6, -3.0 }, new[] { -1.2, 1.2 }, new[] { 3.0, 6 }, new[] { -1.2, 1.2 },
            new[] { -5.7, -4.3 }, new[] { -2.7, -1.3 }, new[] { 0.3, 1.7 }, new[] { 3.3, 4.7 }, new[] { 0.3, 1.7 }, new[] { -2.7, -1.3 },
        };
        int[][] sections = { new[] { 0, 1 }, new[] { 2, 3, 4, 5 }, new[] { 6, 7, 8, 9, 10, 11 } };
        int step = 0;
        for (int s = 0; s < 3; s++)
        {
            for (int i = 0; i < 7; i++)
            {
                step++;
                double top = towerBase + towerRise * step;
                double[] band = bands[sections[s][i % sections[s].Length]];
                bool left = step % 2 == 1;
                list.Add(Box("Step " + step + (left ? " (left)" : " (right)"), "step", "rune", moss,
                    left ? -3.2 : -0.4, left ? 0.4 : 3.2, top - 0.4, top, -1.2, 1.2, band[0], band[1]));
            }
            step++;
            double landing = towerBase + towerRise * step;
            list.Add(Box(s < 2 ? "Landing " + (s + 1) : "Top of the tower", "island", "farisle", grass,
                -3.4, 3.4, landing - 0.8, landing, -1.4, 1.4, -6, 6));
        }
        return list.ToArray();
    }

    public static readonly Levels.Level tower = new Levels.Level
    {
        name = "The tower",
        hint = "Climb! Each step up is on the other side of the 4th dimension: jump, then tap Z or X",
        start = new Vector4(0, 5, -2, -2),
        sky = "dusk",
        pieces = TowerPieces(),
        finish = Pad(0, towerBase + towerRise * 24, 0, -6, 6, 1.3)
    };
}
