using System;
using System.Collections.Generic;
using Color = UnityEngine.Color;
using V3 = UnityEngine.Vector3;

/// <summary>
/// Level 1, Bounce meadow: an easy 3D run straight ahead (z) over seven round dusk islands with short gaps, one low
/// wall to jump, waddlers to squash (Levels.Walker, run by LevelManager) and three checkpoints. Along q every island is
/// laid in beds (Beds.cs), with gaps, steps and low walls between them to jump in the side view, and each bed is a little
/// different in 3D. The way goes along q twice, with an arrow in the side view each time: the stepping stone is only
/// there past a gap (q 5 on), the little stone only past a low wall (q 13 on). Lanes: q 0, 8 and 15.7, and from the middle
/// of each the side view shows the next thing to jump.
/// </summary>
public static class Meadow
{
    const double Q0 = -12, Q1 = 26;   // the q range of the scenery round the islands
    const double Top = 4;             // the islands' top (where the isle look puts its grass)

    static readonly Color grass = Dusk.grass, leaves = Dusk.leaves, bark = Dusk.bark, cyan = Dusk.cyan,
        violet = Dusk.violet, amber = Dusk.amber, pink = Dusk.pink, blade = Dusk.blade,
        rock = new Color(0.8f, 0.68f, 0.62f);

    static Levels.Piece Decor(string name, string kind, string look, Color color, Func<Mesh4> shape, bool solid = false)
    {
        return new Levels.Piece { name = name, kind = kind, look = look, color = color, solid = solid, decoration = true, shape = shape };
    }

    static Vec4 At(double x, double z, double y = Top) { return new Vec4(x, y, z, 0); }

    static Decor4.Station[] Still() { return Decor4.Along(Q0, Q1, 2); }

    static Decor4.Station[] Roots(int seed)
    {
        var rnd = new Random(seed);
        var st = new List<Decor4.Station>();
        for (double q = Q0; q <= Q1 + 1e-9; q += 2)
            st.Add(new Decor4.Station { q = q, scale = 0.93 + 0.07 * rnd.NextDouble(), height = 0.75 + 0.4 * rnd.NextDouble() });
        return st.ToArray();
    }

    static int Sides(double r) { return r > 4 ? 18 : 14; }

    // a round island centred at (0, z), its top 'r' wide, laid in beds along q, with a grass carpet and rocky roots
    static void Island(List<Levels.Piece> list, string name, double z, double r, int seed, Beds.Bed[] beds)
    {
        int sides = Sides(r);
        foreach (Beds.Bed bed in beds)
        {
            Beds.Bed b = bed;
            list.Add(new Levels.Piece { name = b.top > Top ? name + " (raised)" : name, kind = "island", look = b.top > Top ? "farisle" : "isle", color = grass,
                shape = () => Shapes4.SweptPlatform(new Vec4(0, b.top - Top, z, b.q0), new Vec4(0, b.top - Top, z, b.q1), Top, r * 0.85, r, sides) });
        }
        list.Add(Decor(name + " (grass)", "grass", "isle", grass, () => Beds.Cut(beds, Still(),
            (b, st) => Decor4.Carpet(new Vec4(0, b.top - 0.1, z, 0), r + 0.06, 0.14, st, seed))));
        list.Add(Decor(name + " (rocky root)", "root", "isle", grass, () => Beds.Cut(beds, Roots(seed + 1),
            (b, st) => Decor4.Underside(new Vec4(0, b.top - Top, z, 0), r * 0.86, 1.3 * r + 1, st, seed + 2))).Rock());
    }

    static void Tuft(List<Levels.Piece> list, Beds.Bed[] beds, double x, double z, int seed)
    {
        list.Add(Decor("Grass tuft", "grass", "foliage", blade, () => Beds.Cut(beds, Still(), (b, st) =>
        {
            var rnd = new Random(seed);
            var blades = new List<Mesh4>();
            for (int i = 0; i < 5; i++)
            {
                double a = rnd.NextDouble() * 2 * Math.PI, h = 0.5 + 0.5 * rnd.NextDouble();
                blades.Add(Decor4.Loft(At(x + 0.12 * Math.Cos(a), z + 0.12 * Math.Sin(a), b.top), new[] { 0, h }, new[] { 0.07, 0.01 },
                                       st, 4, 0.35 * Math.Cos(a), 0.35 * Math.Sin(a)));
            }
            return Mesh4.Combine(blades.ToArray());
        })));
    }

    // a flower whose glowing head swells and shrinks along q with 'size' (t 0..1 over the level's q)
    static void Flower(List<Levels.Piece> list, Beds.Bed[] beds, double x, double z, double h, Color head, Func<double, double> size)
    {
        list.Add(Decor("Flower (stem)", "flower", "foliage", blade, () => Beds.Cut(beds, Still(),
            (b, st) => Decor4.Loft(At(x, z, b.top), new[] { 0, h }, new[] { 0.05, 0.035 }, st, 5, 0.08))));
        list.Add(Decor("Glowing flower", "flower", "glow", head, () => Beds.Cut(beds, Decor4.Along(Q0, Q1, 39, null, size),
            (b, st) => Decor4.Ball(new Vec4(x + 0.08 * h, b.top + h + 0.12, z, 0), 0.22, 7, 4, 0, st))));
    }

    static void Tree(List<Levels.Piece> list, Beds.Bed[] beds, double x, double z, double s)
    {
        list.Add(Decor("Tree (trunk)", "tree", "bark", bark, () => Beds.Cut(beds, Still(),
            (b, st) => Decor4.Trunk(At(x, z, b.top), 2.2 * s, 0.22 * s, 0.1, 0, st)), true));
        // the crown's four clumps, each swelling and shrinking a little differently along q
        double[][] clumps = { new[] { 0.2, 0, 2.8, 1.0, 9 }, new[] { -0.5, 0.3, 2.3, 0.7, 11 }, new[] { 0.8, -0.4, 2.4, 0.65, 8 }, new[] { 0.1, -0.2, 3.5, 0.55, 7 } };
        list.Add(Decor("Tree", "tree", "foliage", leaves, () =>
        {
            var balls = new List<Mesh4>();
            foreach (double[] clump in clumps)
            {
                double[] c = clump;
                balls.Add(Beds.Cut(beds, Decor4.Along(Q0, Q1, 13, null, t => 0.9 + 0.1 * Math.Cos(t * c[4] + c[0])),
                    (b, st) => Decor4.Ball(At(x + c[0] * s, z + c[1] * s, b.top + c[2] * s), c[3] * s, c[3] > 0.9 ? 9 : 8, c[3] > 0.9 ? 6 : 5, 0, st)));
            }
            return Mesh4.Combine(balls.ToArray());
        }, true));
    }

    // glowing crystals, only on these beds
    static void Crystals(List<Levels.Piece> list, Beds.Bed[] beds, double x, double z, Color c)
    {
        list.Add(Decor("Crystals", "crystal", "glow", c, () => Mesh4.Combine(
            Beds.Cut(beds, Still(), (b, st) => Decor4.Crystal(At(x, z, b.top), 2.2, 0.4, 1, 0, -0.1, 0.05, 0, st)),
            Beds.Cut(beds, Still(), (b, st) => Decor4.Crystal(At(x + 0.7, z + 0.5, b.top), 1.3, 0.28, 1, 0, 0.2, 0.1, 0, st))), true));
    }

    // the islands' centres (z) and top radii: gaps of 0.6 to 2.2 between them, an easy hop each. The
    // bounce off a waddler lands you 1.6 to 3.8 past its middle with W held, and 5.1 to 7.2 past it with Space held too: there is
    // ground at both, with the next gap between them, or the island goes on for all of it (Tools/squash-bot.mjs tries them all)
    static readonly double[][] isles =
    {
        new[] { 0.0, 4.85 }, new[] { 11.5, 5.1 }, new[] { 23.5, 5.9 }, new[] { 33.0, 2.95 }, new[] { 44, 5.85 }, new[] { 54.0, 3.2 }, new[] { 64.1, 5.6 },
    };
    static readonly string[] isleNames =
    {
        "Starting island", "Flower island", "Wall island", "Stepping stone", "Waddler green", "Little stone", "Finish island",
    };
    // each island's beds along q: from, to, top. The way: q 0 up to the wall island, over a gap to q 5..11, where the
    // stepping stone is, over the green's low wall to q 13 on, where the little stone and the finish are
    static readonly Beds.Bed[][] beds =
    {
        Beds.Of(-10.5, -4.2, 4.9, -3, 3, 4,   3, 7, 4.9,   9, 14.5, 4),
        Beds.Of(-10.5, -4, 4,     -2.8, 1.8, 4, 3, 7.8, 4.9,  9, 17.4, 4),
        Beds.Of(-10.5, -4, 4,     -2.8, 2, 4, 3.2, 9.7, 4, 11.3, 17.4, 4.9),
        Beds.Of(5, 9.7, 4,        11.3, 17.4, 4),
        Beds.Of(-3, 3.4, 4,       5, 17.4, 4,   18.6, 23.4, 4.9),
        Beds.Of(13, 16.4, 4,      16.4, 23.4, 4.9),
        Beds.Of(9.4, 11.2, 4.9,   13, 17.8, 4,   17.8, 21.4, 4.9),
    };

    // the low walls on them, across the whole island: which island, from q, to q, the ground's top. With these, wherever
    // you stand on an island something to jump is in sight (SightAlongTheWay). The green's at q 10.6 stands in the way
    static readonly double[][] walls =
    {
        new[] { 0, -8.2, -7.4, 4.9 }, new[] { 0, 12, 12.8, 4 },
        new[] { 1, -8.2, -7.4, 4 }, new[] { 1, 13.2, 14, 4 },
        new[] { 2, -8.2, -7.4, 4 }, new[] { 2, 6.5, 7.2, 4 }, new[] { 2, 13.8, 14.6, 4.9 },
        new[] { 3, 6.5, 7.2, 4 }, new[] { 3, 13.8, 14.6, 4 },
        new[] { 4, -0.3, 0.4, 4 }, new[] { 4, 10.6, 11.4, 4 }, new[] { 4, 21.4, 22.1, 4.9 },
        new[] { 5, 19.6, 20.3, 4.9 },
    };

    static Levels.Piece[] Pieces()
    {
        var list = new List<Levels.Piece>();
        for (int i = 0; i < isles.Length; i++) Island(list, isleNames[i], isles[i][0], isles[i][1], 60 + 10 * i, beds[i]);
        foreach (double[] w in walls)
            list.Add(Beds.Wall("Low wall across the 4th dimension", 0, isles[(int)w[0]][0], isles[(int)w[0]][1], w[1], w[2], w[3], 1, Sides(isles[(int)w[0]][1])));

        // ---- the starting island: a tree and some tufts at the rim, the way ahead left open; crystals over the gap to the left
        Beds.Bed[] on = beds[0];
        Tree(list, new[] { on[1], on[3] }, -3.0, -1.2, 1);
        Crystals(list, new[] { on[0] }, -1.4, 1.6, cyan);
        Tuft(list, on, 2.8, -1.5, 1); Tuft(list, on, -2.2, 2.6, 2); Tuft(list, on, 3.2, 1.2, 3);
        Flower(list, on, 3.3, -0.2, 0.6, amber, t => 1);
        Flower(list, on, -3.5, 1.0, 0.5, pink, t => 1);

        // ---- spot 1, Flower island: a ring of flowers round the rim that bloom in a wave as you move through q
        on = beds[1];
        for (int i = 0; i < 10; i++)
        {
            int k = i;
            double fx = (k % 2 == 0 ? -1 : 1) * (3.3 + 0.25 * (k % 3)), fz = 9.3 + 0.5 * k;
            Color c = k % 3 == 0 ? pink : k % 3 == 1 ? violet : cyan;
            Flower(list, on, fx, fz, 0.5 + 0.15 * (k % 3), c, t => 0.15 + 1.6 * Math.Max(0, Math.Sin(t * Math.PI * 5 + k * 0.9)));
        }
        Tuft(list, on, -3.4, 9.6, 4); Tuft(list, on, 3.5, 13.4, 5);

        // ---- the wall island: one low wall across the way (a normal jump clears it). Over the gap to the right there is none
        on = beds[2];
        foreach (Beds.Bed bed in on)
        {
            Beds.Bed b = bed;
            if (b.q0 == on[2].q0) continue;
            list.Add(new Levels.Piece { name = "Low wall", kind = "wall", look = "farisle", color = rock,
                shape = () => Decor4.Block(-5.75, 5.75, b.top - 0.2, b.top + 1.1, 23.1, 23.9, b.q0, b.q1) });
        }
        Tuft(list, on, -3.8, 26.5, 6); Tuft(list, on, 3.9, 20.6, 7);
        Flower(list, on, 4.0, 25.8, 0.6, amber, t => 1);
        Tree(list, new[] { on[2] }, 3.4, 22.6, 0.8);

        // ---- spot 2, Waddler green: sky islands on both sides rise and sink along q, their trees grow from saplings
        foreach (int side in new[] { -1, 1 })
        {
            double sx = side * 10.5;
            Func<double, Vec4> rise = t => new Vec4(0, side * 5 * (t - 0.5), 0, 0);
            list.Add(Decor("Sky island, rising and sinking along the 4th dimension", "sky-island", "farisle", grass, () =>
                Decor4.SkyIsle(new Vec4(sx, 4, 44, 0), 3, Decor4.Along(Q0, Q1, 9, rise), 80 + side)).Rock(side * 5 / (Q1 - Q0))); // near enough to hop onto
            list.Add(Decor("Tree that grows along the 4th dimension (trunk)", "tree", "bark", bark, () =>
                Decor4.Trunk(new Vec4(sx, 4, 44, 0), 2.2, 0.2, 0, 0, Decor4.Along(Q0, Q1, 9, rise, t => 0.25 + 0.75 * (side > 0 ? t : 1 - t))), true));
            list.Add(Decor("Tree that grows along the 4th dimension", "tree", "foliage", leaves, () =>
                Decor4.PineCrown(new Vec4(sx, 4, 44, 0), 0.8, 3.2, 1.6, Decor4.Along(Q0, Q1, 9, rise, t => 0.2 + 0.8 * (side > 0 ? t : 1 - t))), true));
        }
        on = beds[4];
        Tree(list, on, 4.3, 47.2, 0.8);
        Tuft(list, on, -4.4, 41.5, 8); Tuft(list, on, -3.9, 47.6, 9);
        Flower(list, on, -4.6, 44.5, 0.55, violet, t => 1);

        // ---- spot 3, the finish island: shards circle in the sky behind the balloon, climbing and turning as you move
        // through q (behind it at every q, and none of them pink: that is the balloon's)
        for (int i = 0; i < 6; i++)
        {
            double a0 = 2 * Math.PI * i / 6;
            Color c = i % 2 == 0 ? cyan : violet;
            list.Add(Decor("Shard circling behind the balloon along the 4th dimension", "shard", "shard", c, () =>
                Decor4.Shard(new Vec4(0, 0, 0, 0), 1.3, 0.34, Decor4.Along(Q0, Q1, 25, t =>
                {
                    double a = a0 + t * Math.PI * 4;
                    return new Vec4(8.5 * Math.Cos(a), Top + 2.5 + 2.2 * Math.Sin(t * Math.PI * 6 + a0), 75.3 + 5 * Math.Sin(a), 0);
                }))));
        }
        on = beds[6];
        Tuft(list, on, 3.9, 61.0, 10); Tuft(list, on, -4.1, 65.5, 11);
        Flower(list, on, -3.6, 61.5, 0.6, violet, t => 1);

        // ---- out in the sky: a few shards far off, and a moon that waxes and wanes along q
        double[][] shards = { new double[] { -12, 7, 20, -12 }, new double[] { 13, 9, 30, 8 }, new double[] { -14, 5, 56, 18 }, new double[] { 11, 11, 8, 2 } };
        foreach (double[] s in shards)
        {
            Color c = s[0] < 0 ? cyan : pink;
            list.Add(Decor("Floating shard", "shard", "shard", c, () =>
                Decor4.Shard(new Vec4(s[0], s[1], s[2], 0), 1.6, 0.42, Decor4.Round(s[3], 8, 7, 0.1, 2.5))));
        }
        list.Add(Decor("A 4D moon", "moon", "moon", Dusk.moon, () =>
            Decor4.Ball(new Vec4(-28, 40, 110, 0), 9, 14, 9, 0, Decor4.Along(Q0, Q1, 9, null, t => 0.7 + 0.3 * Math.Sin(Math.PI * t)))));
        return list.ToArray();
    }

    // a waddler walking across x at z, there only while you are on the bed from q0 to q1 (its ground is at Top)
    static Levels.Walker Walk(double z, double x0, double x1, float phase, double q0, double q1, float speed = 1.4f)
    {
        return new Levels.Walker { from = new V3((float)x0, (float)Top, (float)z), to = new V3((float)x1, (float)Top, (float)z), phase = phase, speed = speed,
                                   qMin = (float)q0, qMax = (float)q1 };
    }

    public static readonly Levels.Level level = new Levels.Level
    {
        name = "Bounce meadow",
        hint = "W A S D run, Space jumps. Z / X run along the right-hand view",
        start = new Vector4(0, 6, -1, 0),
        sky = "dusk",
        fallLimit = -8,
        pieces = Pieces(),
        walkers = new[]
        {
            Walk(12.7, -1.4, 1.4, 0.25f, -3, 1.8, 1.1f).Wearing(),
            Walk(12.7, 1.4, -1.4, 0.5f, 14, 17.4, 1.1f),
            Walk(21.9, 1.4, -1.4, 0.6f, -3, 2, 1.1f),       // before the low wall: its bounce takes you over
            Walk(42, -2.9, -0.6, 0.1f, 5, 10.6, 1.1f).Wearing(),      // two side by side
            Walk(42, 0.6, 2.9, 0.45f, 5, 10.6, 1.1f),
            Walk(46, 1.4, -1.4, 0.3f, 11.4, 17.4, 1.1f),
            Walk(62, -1.6, 1.6, 0.7f, 13, 17.8, 1.1f).Wearing(),
        },
        checkpoints = new[]
        {
            new Levels.Checkpoint { name = "Checkpoint 1", at = new Vector4(0, 6, 18.9f, 0), halfWidth = 5, q0 = -3, q1 = 2,
                                    tip = "Hold Space as you land on a waddler to bounce higher" },
            new Levels.Checkpoint { name = "Checkpoint 2", at = new Vector4(0, 6, 39.6f, 8), halfWidth = 5.5f, q0 = 5, q1 = 17.4f,
                                    tip = "Bump into one from the side and you're back here" },
            new Levels.Checkpoint { name = "Checkpoint 3", at = new Vector4(0, 6, 60, 15.7f), halfWidth = 5, q0 = 13, q1 = 17.8f,
                                    tip = "Hop in the balloon to fly to the next level" },
        },
        tips = new[]
        {
            new Levels.Tip { x = 0, z = 9.2f, radius = 2.5f, title = "Squash the waddler!", text = "Land on its head, or press E (X on a controller): it drops its gem" },
            new Levels.Tip { x = 0, z = 28.4f, radius = 2.6f, title = "No way ahead?", text = "Follow the arrow: hold X and jump the gap on the right" },
            new Levels.Tip { x = 0, z = 49.2f, radius = 2.4f, title = "Look right again", text = "Hold X and jump the low wall: the next stone is past it" },
        },
        // where the way runs along q: beyond the low wall on the wall island, and at the far end of the green
        arrows = new[]
        {
            new WayArrow(1.9, Top, 24.2, 30), new WayArrow(1.9, Top, 37, 51), new WayArrow(9.1, Top, 46.5, 51),
        },
        finish = new Levels.Finish { from = new Vec4(0, Top, 65.5, 13), to = new Vec4(0, Top, 65.5, 17.8), radius = 2 },
    };
}
