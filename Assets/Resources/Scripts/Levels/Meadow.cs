using System;
using System.Collections.Generic;
using Color = UnityEngine.Color;
using V3 = UnityEngine.Vector3;

/// <summary>
/// Level 1, Bounce meadow: an easy 3D run straight ahead (z) over seven round dusk islands with short gaps, one low
/// wall to jump, waddlers to squash (Levels.Walker, run by LevelManager) and three checkpoints. Every island is the
/// same at every q, so Z / X never change the way: at three spots they change only the scenery around it (flowers
/// that bloom, sky islands that rise with trees that grow, shards that spiral round the finish).
/// </summary>
public static class Meadow
{
    const double Q0 = -30, Q1 = 30;   // the islands' q range: wide, so the 4th dimension is for looking around here
    const double Top = 4;             // the islands' top (where the isle look puts its grass)

    static readonly Color grass = Dusk.grass, leaves = Dusk.leaves, bark = Dusk.bark, cyan = Dusk.cyan,
        violet = Dusk.violet, amber = Dusk.amber, pink = Dusk.pink, blade = Dusk.blade,
        rock = new Color(0.8f, 0.68f, 0.62f);

    static Levels.Piece Decor(string name, string kind, string look, Color color, Func<Mesh4> shape, bool solid = false)
    {
        return new Levels.Piece { name = name, kind = kind, look = look, color = color, solid = solid, decoration = true, shape = shape };
    }

    static Vec4 At(double x, double z, double y = Top) { return new Vec4(x, y, z, 0); }

    static Decor4.Station[] Still(int n = 2) { return Decor4.Along(Q0, Q1, n); }

    static Decor4.Station[] Roots(int seed)
    {
        var rnd = new Random(seed);
        var st = new List<Decor4.Station>();
        for (double q = Q0; q <= Q1 + 1e-9; q += 5)
            st.Add(new Decor4.Station { q = q, scale = 0.93 + 0.07 * rnd.NextDouble(), height = 0.75 + 0.4 * rnd.NextDouble() });
        return st.ToArray();
    }

    // a round island centred at (0, z), its top 'r' wide, with a grass carpet and a rocky root
    static void Island(List<Levels.Piece> list, string name, double z, double r, int seed)
    {
        int sides = r > 4 ? 18 : 14;
        list.Add(new Levels.Piece { name = name, kind = "island", look = "isle", color = grass,
            shape = () => Shapes4.SweptPlatform(new Vec4(0, 0, z, Q0), new Vec4(0, 0, z, Q1), Top, r * 0.85, r, sides) });
        list.Add(Decor(name + " (grass)", "grass", "isle", grass,
            () => Decor4.Carpet(new Vec4(0, Top - 0.1, z, 0), r + 0.06, 0.14, Still(), seed)));
        list.Add(Decor(name + " (rocky root)", "root", "isle", grass,
            () => Decor4.Underside(new Vec4(0, 0, z, 0), r * 0.86, 1.3 * r + 1, Roots(seed + 1), seed + 2)));
    }

    static void Tuft(List<Levels.Piece> list, double x, double z, int seed)
    {
        list.Add(Decor("Grass tuft", "grass", "foliage", blade, () =>
        {
            var rnd = new Random(seed);
            var blades = new List<Mesh4>();
            for (int i = 0; i < 5; i++)
            {
                double a = rnd.NextDouble() * 2 * Math.PI, h = 0.5 + 0.5 * rnd.NextDouble();
                blades.Add(Decor4.Loft(At(x + 0.12 * Math.Cos(a), z + 0.12 * Math.Sin(a)), new[] { 0, h }, new[] { 0.07, 0.01 },
                                       Still(), 4, 0.35 * Math.Cos(a), 0.35 * Math.Sin(a)));
            }
            return Mesh4.Combine(blades.ToArray());
        }));
    }

    // a flower whose glowing head swells and shrinks along q with 'size' (t 0..1 over the level's q)
    static void Flower(List<Levels.Piece> list, double x, double z, double h, Color head, Func<double, double> size)
    {
        list.Add(Decor("Flower (stem)", "flower", "foliage", blade, () =>
            Decor4.Loft(At(x, z), new[] { 0, h }, new[] { 0.05, 0.035 }, Still(), 5, 0.08)));
        list.Add(Decor("Glowing flower", "flower", "glow", head, () =>
            Decor4.Ball(new Vec4(x + 0.08 * h, Top + h + 0.12, z, 0), 0.22, 7, 4, 0, Decor4.Along(Q0, Q1, 31, null, size))));
    }

    static void Tree(List<Levels.Piece> list, double x, double z, double s)
    {
        list.Add(Decor("Tree (trunk)", "tree", "bark", bark, () => Decor4.Trunk(At(x, z), 2.2 * s, 0.22 * s, 0.1, 0, Still()), true));
        list.Add(Decor("Tree", "tree", "foliage", leaves, () => Mesh4.Combine(
            Decor4.Ball(At(x + 0.2 * s, z, Top + 2.8 * s), 1.0 * s, 9, 6, 0, Decor4.Along(Q0, Q1, 9, null, t => 0.92 + 0.08 * Math.Cos(t * 9))),
            Decor4.Ball(At(x - 0.5 * s, z + 0.3 * s, Top + 2.3 * s), 0.7 * s, 8, 5, 0, Decor4.Along(Q0, Q1, 9, null, t => 0.85 + 0.15 * Math.Sin(t * 11))),
            Decor4.Ball(At(x + 0.8 * s, z - 0.4 * s, Top + 2.4 * s), 0.65 * s, 8, 5, 0, Decor4.Along(Q0, Q1, 9, null, t => 0.88 + 0.12 * Math.Sin(t * 8 + 1))),
            Decor4.Ball(At(x + 0.1 * s, z - 0.2 * s, Top + 3.5 * s), 0.55 * s, 8, 5, 0, Decor4.Along(Q0, Q1, 9, null, t => 0.9 + 0.1 * Math.Cos(t * 7)))), true));
    }

    // the islands' centres (z) and top radii: gaps of 0.8 to 1.8 between them, an easy hop each
    static readonly double[][] isles =
    {
        new[] { 0.0, 4.85 }, new[] { 11.5, 4.85 }, new[] { 23.5, 5.35 }, new[] { 33.0, 3.35 }, new[] { 44, 5.85 }, new[] { 54.0, 3 }, new[] { 63.5, 5 },
    };
    static readonly string[] isleNames =
    {
        "Starting island", "Flower island", "Wall island", "Stepping stone", "Waddler green", "Little stone", "Finish island",
    };

    static Levels.Piece[] Pieces()
    {
        var list = new List<Levels.Piece>();
        for (int i = 0; i < isles.Length; i++) Island(list, isleNames[i], isles[i][0], isles[i][1], 60 + 10 * i);

        // ---- the starting island: a tree and some tufts at the rim, the way ahead left open
        Tree(list, -3.0, -1.2, 1);
        Tuft(list, 2.8, -1.5, 1); Tuft(list, -2.2, 2.6, 2); Tuft(list, 3.2, 1.2, 3);
        Flower(list, 3.3, -0.2, 0.6, amber, t => 1);
        Flower(list, -3.5, 1.0, 0.5, pink, t => 1);

        // ---- spot 1, Flower island: a ring of flowers round the rim that bloom in a wave as you move through q
        for (int i = 0; i < 10; i++)
        {
            int k = i;
            double fx = (k % 2 == 0 ? -1 : 1) * (3.3 + 0.25 * (k % 3)), fz = 9.3 + 0.5 * k;
            Color c = k % 3 == 0 ? pink : k % 3 == 1 ? violet : cyan;
            Flower(list, fx, fz, 0.5 + 0.15 * (k % 3), c, t => 0.15 + 1.6 * Math.Max(0, Math.Sin(t * Math.PI * 5 + k * 0.9)));
        }
        Tuft(list, -3.4, 9.6, 4); Tuft(list, 3.5, 13.4, 5);

        // ---- the wall island: one low wall across the way (a normal jump clears it), solid at every q
        list.Add(new Levels.Piece { name = "Low wall", kind = "wall", look = "farisle", color = rock,
            shape = () => Decor4.Block(-5.2, 5.2, Top - 0.2, Top + 1.1, 23.1, 23.9, Q0, Q1) });
        Tuft(list, -3.8, 26.5, 6); Tuft(list, 3.9, 20.6, 7);
        Flower(list, 4.0, 25.8, 0.6, amber, t => 1);

        // ---- spot 2, Waddler green: sky islands on both sides rise and sink along q, their trees grow from saplings
        foreach (int side in new[] { -1, 1 })
        {
            double sx = side * 10.5;
            Func<double, Vec4> rise = t => new Vec4(0, side * 5 * (t - 0.5), 0, 0);
            list.Add(Decor("Sky island, rising and sinking along the 4th dimension", "sky-island", "farisle", grass, () =>
                Decor4.SkyIsle(new Vec4(sx, 4, 44, 0), 3, Decor4.Along(Q0, Q1, 9, rise), 80 + side)));
            list.Add(Decor("Tree that grows along the 4th dimension (trunk)", "tree", "bark", bark, () =>
                Decor4.Trunk(new Vec4(sx, 4, 44, 0), 2.2, 0.2, 0, 0, Decor4.Along(Q0, Q1, 9, rise, t => 0.25 + 0.75 * (side > 0 ? t : 1 - t)))));
            list.Add(Decor("Tree that grows along the 4th dimension", "tree", "foliage", leaves, () =>
                Decor4.PineCrown(new Vec4(sx, 4, 44, 0), 0.8, 3.2, 1.6, Decor4.Along(Q0, Q1, 9, rise, t => 0.2 + 0.8 * (side > 0 ? t : 1 - t)))));
        }
        Tree(list, 4.3, 47.2, 0.8);
        Tuft(list, -4.4, 41.5, 8); Tuft(list, -3.9, 47.6, 9);
        Flower(list, -4.6, 44.5, 0.55, violet, t => 1);

        // ---- spot 3, the finish island: shards circle it, climbing and turning as you move through q
        for (int i = 0; i < 8; i++)
        {
            double a0 = 2 * Math.PI * i / 8;
            Color c = i % 3 == 0 ? cyan : i % 3 == 1 ? violet : pink;
            list.Add(Decor("Shard circling the finish along the 4th dimension", "shard", "shard", c, () =>
                Decor4.Shard(new Vec4(0, 0, 0, 0), 1.3, 0.34, Decor4.Along(Q0, Q1, 25, t =>
                {
                    double a = a0 + t * Math.PI * 4;
                    return new Vec4(7 * Math.Cos(a), Top + 2.5 + 2.2 * Math.Sin(t * Math.PI * 6 + a0), 63.5 + 7 * Math.Sin(a), 0);
                }))));
        }
        Tuft(list, 3.9, 61.0, 10); Tuft(list, -4.1, 65.5, 11);
        Flower(list, -3.6, 61.5, 0.6, pink, t => 1);

        // ---- out in the sky: a few shards far off, and a moon that waxes and wanes along q
        double[][] shards = { new double[] { -12, 7, 20, -12 }, new double[] { 13, 9, 30, 8 }, new double[] { -14, 5, 56, 18 }, new double[] { 11, 11, 8, -22 } };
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

    static Levels.Walker Walk(double z, double x0, double x1, float phase, float speed = 1.4f)
    {
        return new Levels.Walker { from = new V3((float)x0, (float)Top, (float)z), to = new V3((float)x1, (float)Top, (float)z), phase = phase, speed = speed };
    }

    public static readonly Levels.Level level = new Levels.Level
    {
        name = "Bounce meadow",
        hint = "Run with W A S D, jump with Space. Land on a waddler's head to squash it!",
        start = new Vector4(0, 6, -1, 0),
        sky = "dusk",
        fallLimit = -8,
        pieces = Pieces(),
        walkers = new[]
        {
            Walk(12.5, -2.6, 2.6, 0.25f),
            Walk(26.6, 3, -3, 0.6f),
            Walk(42.5, -3.4, 3.4, 0.1f, 1.6f),
            Walk(46.2, 3.4, -3.4, 0.45f, 1.6f),
            Walk(62, -2.8, 2.8, 0.7f),
        },
        checkpoints = new[]
        {
            new Levels.Checkpoint { name = "Checkpoint 1", at = new Vector4(0, 6, 20.5f, 0), halfWidth = 5,
                                    tip = "Hold Space as you land on a waddler to bounce higher" },
            new Levels.Checkpoint { name = "Checkpoint 2", at = new Vector4(0, 6, 40.5f, 0), halfWidth = 5.5f,
                                    tip = "Bump into one from the side and you're back here" },
            new Levels.Checkpoint { name = "Checkpoint 3", at = new Vector4(0, 6, 60, 0), halfWidth = 5,
                                    tip = "Hold Z or X here and the shards circle round" },
        },
        tips = new[]
        {
            new Levels.Tip { x = 0, z = 9.5f, radius = 3, title = "Try Z and X here", text = "The flowers change as you move through the 4th dimension. The path doesn't" },
            new Levels.Tip { x = 0, z = 47.5f, radius = 3, title = "Try Z and X again", text = "Watch the sky islands and their trees" },
        },
        // one on each island, at the side you leave it from, and one before the wall
        arrows = new[]
        {
            WayArrow.Ahead(2.6, Top), WayArrow.Ahead(13.6, Top), WayArrow.Ahead(20.8, Top), WayArrow.Ahead(26.6, Top),
            WayArrow.Ahead(33.4, Top), WayArrow.Ahead(47, Top), WayArrow.Ahead(54, Top),
        },
        finish = new Levels.Finish { from = new Vec4(0, Top, 65.5, Q0), to = new Vec4(0, Top, 65.5, Q1), radius = 2 },
    };
}
