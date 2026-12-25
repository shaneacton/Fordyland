using System.Collections.Generic;
using Color = UnityEngine.Color;

/// <summary>
/// Puzzle levels, each teaching one more way to use the 4th dimension (q), in this order:
/// Ghost doors (walls solid over part of q only), Rising pillars (platforms whose
/// height changes with q: ride them like lifts), Squeeze chimney (walls that close in along q, for wall jumps),
/// Blind leap (landings only the side view shows), The tower (steps on alternating sides and bands of q).
///
/// Looks keep one meaning each: "isle"/"farisle" ground stays put, "rune" (violet moss with glowing runes) is anything
/// that is different at another q, and hot fire is only ever a hazard (no level has one since the sweeper was removed). Coordinates are world coordinates.
/// Low walls and gaps along q (Beds.cs) keep every floor from lying flat for long in the side view.
/// </summary>
public static class Puzzles
{
    static readonly Color grass = Dusk.grass, moss = Dusk.moss, rock = new Color(0.78f, 0.7f, 0.66f);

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

    // a low wall across the 4th dimension, on ground at height 'ground': jump over it in the side view
    static Levels.Piece Low(double x0, double x1, double z0, double z1, double q0, double q1, double ground, double height)
    {
        return Box("Low wall across the 4th dimension", "wall", "farisle", Beds.rock, x0, x1, ground - 0.2, ground + height, z0, z1, q0, q1);
    }

    // a finish on a top at height y, over (x, z), from q0 to q1
    static Levels.Finish Pad(double x, double y, double z, double q0, double q1, double radius = 2, float viewPitch = 13, float viewDistance = 8, float rideDistance = 11)
    {
        return new Levels.Finish { viewPitch = viewPitch, viewDistance = viewDistance, rideDistance = rideDistance, from = new Vec4(x, y, z, q0), to = new Vec4(x, y, z, q1), radius = radius };
    }

    // ------------------------------------------------------------------ Ghost doors (Phantom bridge, which came first, was deleted at the owner's word)

    // a wall across the corridor at z, too tall to jump and too wide to get round, solid at every q except from gap0 to gap1
    const double doorsFrom = -5.5, doorsTo = 5.2; // the corridor, along q
    static IEnumerable<Levels.Piece> Door(string name, double z, double gap0, double gap1)
    {
        const double q0 = doorsFrom, q1 = doorsTo;
        if (gap0 > q0) yield return Box(name, "ghost-wall", "rune", moss, -8, 8, 4, 11, z - 0.5, z + 0.5, q0, gap0);
        if (gap1 < q1) yield return Box(name, "ghost-wall", "rune", moss, -8, 8, 4, 11, z - 0.5, z + 0.5, gap1, q1);
    }

    static Levels.Piece[] DoorPieces()
    {
        // weaving through q from door to door means jumping: a low wall before doors 1 and 3, a gap before 2 and 4.
        // The floor is whole but for those two gaps: z 8..16 over q -0.6..0.6 and z 24..32 over q 1.6..3.4.
        // Wherever you come through a door or line up for the next, a wall or a gap's far side is in sight
        var list = new List<Levels.Piece>
        {
            Ground("Corridor", -3, 3, -3, 42, doorsFrom, -0.6),
            Ground("Corridor", -3, 3, -3, 8, -0.6, 0.6), Ground("Corridor", -3, 3, 16, 42, -0.6, 0.6),
            Ground("Corridor", -3, 3, -3, 42, 0.6, 1.6),
            Ground("Corridor", -3, 3, -3, 24, 1.6, 3.4), Ground("Corridor", -3, 3, 32, 42, 1.6, 3.4),
            Ground("Corridor", -3, 3, -3, 42, 3.4, doorsTo),
            Low(-3, 3, -3, 7.5, 1.0, 1.7, 4, 0.9), Low(-3, 3, -3, 7.5, -3.3, -2.6, 4, 0.9),
            Low(-3, 3, 8.5, 15.5, 4.6, doorsTo, 4, 0.9), Low(-3, 3, 8.5, 15.5, doorsFrom, -4.7, 4, 0.9),
            Low(-3, 3, 16.5, 23.5, -1.9, -1.2, 4, 1.0), Low(-3, 3, 16.5, 23.5, 2.6, 3.3, 4, 1.0),
            Low(-3, 3, 24.5, 31.5, -3.6, -2.9, 4, 1.0),
            Low(-3, 3, 32.5, 42, 1.7, 2.4, 4, 0.9), Low(-3, 3, 32.5, 42, -3.2, -2.5, 4, 0.9),
        };
        list.AddRange(Door("Ghost door 1", 8, 2, 4.5));
        list.AddRange(Door("Ghost door 2", 16, -4.5, -2));
        list.AddRange(Door("Ghost door 3", 24, -1, 1));
        list.AddRange(Door("Ghost door 4", 32, 3.5, doorsTo));
        return list.ToArray();
    }

    public static readonly Levels.Level ghostDoors = new Levels.Level
    {
        name = "Ghost doors",
        hint = "Each door is open somewhere along the 4th: the right-hand view shows where",
        start = new Vector4(0, 6, 0, 0),
        sky = "dusk",
        pieces = DoorPieces(),
        finish = Pad(0, 4, 38, 2.4, doorsTo, 2.5)
    };

    // ------------------------------------------------------------------ 3. Rising pillars

    // a round pillar at (x, z) whose top is at height top0 at q -8 and top1 at q 8; standing on it, Z / X lift you.
    // On the way there is a gap in it (gap0 to gap1) and a low wall on either side of that (at wall0 and wall1), and one at the top end (end: its q there),
    // so the ride stops at something you can see instead of running you off
    const double lowWall = 0.55, lowWallWide = 0.6; // lower than on flat ground: you jump them uphill
    static IEnumerable<Levels.Piece> Pillar(string name, double x, double z, double top0, double top1, double gap0, double gap1,
                                            double wall0, double wall1, double end, double radius = 2)
    {
        const double q0 = -8, q1 = 8, tall = 10;
        double slope = (top1 - top0) / (q1 - q0);
        var drift = new UnityEngine.Vector3(0, (float)slope, 0);
        foreach (double[] part in new[] { new[] { q0 - lowWallWide, gap0 }, new[] { gap1, q1 + lowWallWide } })
        {
            var from = new Vec4(x, top0 + slope * (part[0] - q0) - tall, z, part[0]);
            var to = new Vec4(x, top0 + slope * (part[1] - q0) - tall, z, part[1]);
            yield return new Levels.Piece { name = name, kind = "pillar", look = "rune", color = moss,
                shape = () => Shapes4.SweptPlatform(from, to, tall, radius * 0.85, radius, 12), drift = drift };
        }
        foreach (double w in new[] { wall0, wall1, end })
            yield return Beds.Wall("Low wall across the 4th dimension", x, z, radius, w, w + lowWallWide, top0 + slope * (w - q0), lowWall, 12, drift);
    }

    static Levels.Piece[] PillarPieces()
    {
        var list = new List<Levels.Piece> { Ground("Start", -3, 3, -3, 3.5, -8.6, -2.4), Ground("Start", -3, 3, -3, 3.5, -0.4, 4.8),
            Low(-3, 3, -3, 3.5, -5, -4.4, 4, 0.9), Low(-3, 3, -3, 3.5, 2.2, 2.9, 4, 0.9) };
        list.AddRange(Pillar("Rising pillar", 0, 8, 4, 12, -1, 0.8, -5, 4, 8));
        list.AddRange(Pillar("Sinking pillar", 0, 15, 14, 6, -0.8, 1, -4.6, 4.4, -8 - lowWallWide));
        list.Add(Box("High ledge", "island", "farisle", grass, -3.5, 3.5, 8, 14, 19, 26, -8.6, -2.4));
        list.Add(Box("High ledge", "island", "farisle", grass, -3.5, 3.5, 8, 14, 19, 26, -0.4, 4.8));
        list.Add(Low(-3.5, 3.5, 19, 26, -5, -4.3, 14, 0.9));
        list.Add(Low(-3.5, 3.5, 19, 26, 2.2, 2.9, 14, 0.9));
        return list.ToArray();
    }

    public static readonly Levels.Level risingPillars = new Levels.Level
    {
        name = "Rising pillars",
        hint = "Stand on a pillar and hold X or Z: it rises and sinks. Jump what's in your way",
        start = new Vector4(0, 6, 0, -7.4f),
        sky = "dusk",
        fallLimit = -8,
        pieces = PillarPieces(),
        finish = Pad(0, 14, 23, -8.6, -5, 2.2)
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
        start = new Vector4(0, 6, -4, -5.2f),
        sky = "dusk",
        pieces = new[]
        {
            // on the way to where the walls are close: a gap, then a low wall
            Ground("Chimney floor", -5, 5, -12, 2, -6, -3.6),
            Ground("Chimney floor", -5, 5, -12, 2, -2.4, 4.6),
            Box("Chimney floor (raised)", "island", "farisle", grass, -5, 5, 0, 4.6, -12, 2, 4.6, 6),
            Low(-5, 5, -12, 2, 1.8, 2.5, 4, 0.9),
            ChimneyWall("Squeezing wall (left)", -1, 3.6, 0.6),
            ChimneyWall("Squeezing wall (right)", 1, 3.6, 0.6),
            Box("Chimney back", "island", "farisle", rock, -5, 5, 0, 11, 2, 3, -6, -1),
            Box("Chimney back", "island", "farisle", rock, -5, 5, 0, 11, 2, 3, 1, 6),
            Box("Top ledge", "island", "farisle", grass, -5, 5, 0, 11, 3, 10, -6, -1),
            Box("Top ledge", "island", "farisle", grass, -5, 5, 0, 11, 3, 10, 1, 6),
            Low(-5, 5, 2, 10, -4.4, -3.7, 11, 0.9),
            Low(-5, 5, 2, 10, 2.4, 3.1, 11, 0.9), // in sight from the balloon, which stands past it
        },
        finish = Pad(0, 11, 6.5, 3.1, 6, 2.2, 22, 6, 8.5f) // closer and higher, clear of the chimney's walls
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
            Ground("Cliff top", -3, 3, -4, 4, -6, 0.4),
            Low(-3, 3, -4, 4, -3.9, -3.2, 4, 0.9),
            Box("Hidden ledge", "ledge", "rune", moss, -2.5, 2.5, -2, -1, 1.5, 11, 2.5, 5.5),
            Box("Deeper ledge", "ledge", "rune", moss, -2.5, 2.5, -7, -6, 9, 22, -2, 1.8),
            // a low wall at the far end of each, the way you come falling: something to jump in sight the moment you land, and
            // it catches you when you shift too far. Never at the near end: there you walk off
            Low(-2.5, 2.5, 1.5, 11, 5, 5.5, -1, 0.8), Low(-2.5, 2.5, 9, 22, -2, -1.4, -6, 0.8),
            // over a gap beside each ledge, a higher one: something to jump there too. They start past the cliff and past
            // the hidden ledge's near end, so from the cliff the side view shows only the ledge you need
            Box("Ledge beside it", "ledge", "farisle", grass, -2.5, 2.5, -2, -0.1, 5.5, 11, 6.8, 9.1),
            Box("Ledge beside it", "ledge", "farisle", grass, -2.5, 2.5, -7, -5.1, 12, 21, -5.6, -3.3),
            Box("Valley floor", "island", "farisle", grass, -4, 4, -14, -11, 21, 31, -3, 3),
            Box("Valley floor", "island", "farisle", grass, -4, 4, -14, -10.1, 21, 31, -6.6, -4.2),
            Box("Valley floor", "island", "farisle", grass, -4, 4, -14, -10.1, 21, 31, 3, 6.6),
        },
        finish = Pad(0, -11, 27, -3, 3, 2.5, 24) // higher: you come down onto the valley
    };

    // ------------------------------------------------------------------ 6. The tower

    // A climb of 24 steps, 1.3 apart: one jump up, but two steps (2.6) are higher than a double jump reaches, so you
    // can't stay on one side. The steps take turns left and right of the middle, and each is there only over a band
    // of q, a different band from the step before: standing on one, the next one up is missing until you jump and
    // shift into its band in mid-air. The two sides overlap a little in the middle, so standing at a step's inner edge
    // the side view shows the next step's band. Every 8 steps a wide landing, solid at every q, catches a fall.
    // Landings (and the foot) have a trench along q to jump over, so they don't lie flat. It lies lower, never higher: a
    // wall there would be a step up that skips a step. It is where neither the step below nor the first one above is,
    // and its underside is no lower than the landing's: you come up onto the last step right under it.
    const double towerRise = 1.3, towerBase = 4, trench0 = -0.6, trench1 = 2.4, trenchDeep = 0.55, trenchThick = 0.25;

    static Levels.Piece[] TowerPieces()
    {
        var list = new List<Levels.Piece>
        {
            Ground("Foot of the tower", -4, 4, -3, 3, -6, trench0), Ground("Foot of the tower", -4, 4, -3, 3, trench1, 6),
            Box("Foot of the tower (trench)", "island", "farisle", grass, -4, 4, 0, towerBase - trenchDeep, -3, 3, trench0, trench1),
        };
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
            string name = s < 2 ? "Landing " + (s + 1) : "Top of the tower";
            list.Add(Box(name, "island", "farisle", grass, -3.4, 3.4, landing - 0.8, landing, -1.4, 1.4, -6, trench0));
            list.Add(Box(name, "island", "farisle", grass, -3.4, 3.4, landing - 0.8, landing, -1.4, 1.4, trench1, 6));
            list.Add(Box(name + " (trench)", "island", "farisle", grass, -3.4, 3.4, landing - trenchDeep - trenchThick, landing - trenchDeep, -1.4, 1.4, trench0, trench1));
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
        finish = Pad(0, towerBase + towerRise * 24, 0, -6, -0.6, 1.3)
    };
}
