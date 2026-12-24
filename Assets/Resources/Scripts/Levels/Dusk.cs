using System;
using System.Collections.Generic;
using Color = UnityEngine.Color;

/// <summary>
/// Level 1's dusk look: floating grassy islands under a sunset sky. Dress() gives the level's own islands their
/// look (LevelManager.LookMaterial) and adds the 4D dressing around them: flat grass carpets with a ragged edge, rocky roots hanging under each island, glowing crystals that grow and sink as you move through q, a tree,
/// glowing flowers, a lantern riding the shuttle, and, out in the sky, shards that bloom in and out along q, small
/// islands that rise and sink as you move, and a moon that waxes and wanes. The crystals, trees and the lantern post
/// are solid (each part its own collider, LevelManager.Load); grass, flowers and the sky are not. All of it stays
/// inside the level's q range (-10..10), where its islands are.
/// </summary>
public static class Dusk
{
    const double Q0 = -10, Q1 = 10;   // the level's q range: nothing may reach past it
    const double Top = 4;             // the islands' top
    const double Radius = 3.5;        // the islands' top radius (Levels.stoneTop)

    public static readonly Color grass = new Color(0.55f, 0.86f, 0.42f), moss = new Color(0.74f, 0.56f, 1f),
        leaves = new Color(0.36f, 0.7f, 0.42f), bark = new Color(0.42f, 0.27f, 0.25f), cyan = new Color(0.35f, 0.95f, 1f),
        violet = new Color(0.75f, 0.45f, 1f), amber = new Color(1f, 0.75f, 0.35f), pink = new Color(1f, 0.45f, 0.7f),
        moon = new Color(1f, 0.93f, 0.85f), blade = new Color(0.45f, 0.78f, 0.4f);

    // the islands' and the shuttle's beds along q (Beds.cs): gaps between them to jump in the side view. Levels.cs
    // builds the ground from these, and the dressing here stands on them, so nothing hangs over a gap
    public static readonly Beds.Bed[] startBeds = Beds.Of(Q0, -4.6, Top,  -2.6, 3.6, Top,  5.4, Q1, Top),
        shuttleBeds = Beds.Of(Q0, -1, Top,  1, Q1, Top), farBeds = Beds.Of(Q0, -5.2, Top,  -3.2, 3, Top,  5, Q1, Top);

    // solid: you bump into it (crystals, trees, the lantern post); the rest (grass, flowers, the sky) you pass through
    static Levels.Piece Decor(string name, string kind, string look, Color color, Func<Mesh4> shape, bool solid = false)
    {
        return new Levels.Piece { name = name, kind = kind, look = look, color = color, solid = solid, decoration = true, shape = shape };
    }

    static Vec4 At(double x, double z, double y = Top) { return new Vec4(x, y, z, 0); }

    // stations for something that lasts the whole level, riding along with an island that moves 'dz' over q
    static Decor4.Station[] Still(int n = 2, double dz = 0)
    {
        return Decor4.Along(Q0, Q1, n, t => new Vec4(0, 0, dz * t, 0));
    }

    // an underside's stations: deeper at some q than others
    static Decor4.Station[] Roots(int seed, double dz = 0)
    {
        var rnd = new Random(seed);
        var st = new List<Decor4.Station>();
        for (double q = Q0; q <= Q1 + 1e-9; q += 2.5)
        {
            double t = (q - Q0) / (Q1 - Q0);
            st.Add(new Decor4.Station { q = q, scale = 0.93 + 0.07 * rnd.NextDouble(), height = 0.75 + 0.4 * rnd.NextDouble(), dz = dz * t });
        }
        return st.ToArray();
    }

    // grass and roots for one island at (x, z), which moves dz over the level's q (the shuttle)
    static IEnumerable<Levels.Piece> Ground(string name, Beds.Bed[] beds, double x, double z, string look, Color color, int seed, double dz = 0)
    {
        yield return Decor(name + " (grass)", "grass", look, color, () => Beds.Cut(beds, Still(2, dz),
            (b, st) => Decor4.Carpet(new Vec4(x, Top - 0.1, z, 0), Radius + 0.06, 0.14, st, seed)));
        yield return Decor(name + " (rocky root)", "root", look, color, () => Beds.Cut(beds, Roots(seed + 1, dz),
            (b, st) => Decor4.Underside(new Vec4(x, 0, z, 0), 3.0, 5.5, st, seed + 2)));
    }

    // a tuft of grass blades at (x, z), leaning outwards
    static Levels.Piece Tuft(Beds.Bed[] beds, double x, double z, int seed)
    {
        return Decor("Grass tuft", "grass", "foliage", blade, () => Beds.Cut(beds, Still(), (b, st) =>
        {
            var rnd = new Random(seed);
            var blades = new List<Mesh4>();
            for (int i = 0; i < 5; i++)
            {
                double a = rnd.NextDouble() * 2 * Math.PI, h = 0.5 + 0.5 * rnd.NextDouble();
                blades.Add(Decor4.Loft(At(x + 0.12 * Math.Cos(a), z + 0.12 * Math.Sin(a)), new[] { 0, h }, new[] { 0.07, 0.01 },
                                       st, 4, 0.35 * Math.Cos(a), 0.35 * Math.Sin(a)));
            }
            return Mesh4.Combine(blades.ToArray());
        }));
    }

    // a flower with a glowing head that bobs
    static IEnumerable<Levels.Piece> Flower(Beds.Bed[] beds, double x, double z, double h, Color head, int seed)
    {
        yield return Decor("Flower (stem)", "flower", "foliage", blade, () => Beds.Cut(beds, Still(),
            (b, st) => Decor4.Loft(At(x, z), new[] { 0, h }, new[] { 0.05, 0.035 }, st, 5, 0.08)));
        yield return Decor("Glowing flower", "flower", "glow", head, () => Beds.Cut(beds,
            Decor4.Along(Q0, Q1, 9, null, t => 0.8 + 0.25 * Math.Sin(t * Math.PI * 6 + seed)),
            (b, st) => Decor4.Ball(new Vec4(x + 0.08 * h, Top + h + 0.12, z, 0), 0.2, 7, 4, 0, st)));
    }

    /// <summary>Gives level 1's islands the dusk look and adds its 4D dressing. The islands are kept as they were.</summary>
    public static Levels.Piece[] Dress(Levels.Piece[] islands)
    {
        var list = new List<Levels.Piece>();
        foreach (Levels.Piece p in islands)
        {
            if (p.look == null) // the low walls have theirs
            {
                p.look = p.kind == "shuttle" ? "moss" : "isle";
                p.color = p.kind == "shuttle" ? moss : grass;
            }
            list.Add(p);
        }

        // ---- the starting island, at z 0
        list.AddRange(Ground("Starting island", startBeds, 0, 0, "isle", grass, 11));
        list.Add(Decor("Crystals that grow and sink along the 4th dimension", "crystal", "glow", cyan, () => Mesh4.Combine(
            Beds.Cut(startBeds, Decor4.Round(0, 7, 7, 0.1, 1.6), (b, st) => Decor4.Crystal(At(-2.3, 1.2), 2.6, 0.42, 7, 1.6, -0.12, 0.04, 0, st)),
            Beds.Cut(startBeds, Decor4.Round(0, 6, 7, 0.1, -1.2), (b, st) => Decor4.Crystal(At(-2.75, 0.5), 1.6, 0.3, 6, -1.2, -0.3, -0.1, 0, st)),
            Beds.Cut(startBeds, Decor4.Round(0, 5, 7, 0.1, 1.0), (b, st) => Decor4.Crystal(At(-1.8, 1.9), 1.2, 0.26, 5, 1.0, -0.1, 0.3, 0, st))), true));
        list.Add(Decor("Tree (trunk)", "tree", "bark", bark, () => Beds.Cut(startBeds, Still(),
            (b, st) => Decor4.Trunk(At(2.5, 1.7), 2.4, 0.24, 0.12, 0, st)), true));
        // a full canopy of clumps, each swelling and shrinking a little differently along q
        list.Add(Decor("Tree", "tree", "foliage", leaves, () => Mesh4.Combine(
            Beds.Cut(startBeds, Decor4.Along(Q0, Q1, 9, t => new Vec4(0, 0.15 * Math.Sin(t * 12), 0, 0), t => 0.92 + 0.08 * Math.Cos(t * 9)), (b, st) => Decor4.Ball(At(2.75, 1.7, Top + 3.1), 1.1, 9, 6, 0, st)),
            Beds.Cut(startBeds, Decor4.Along(Q0, Q1, 9, null, t => 0.85 + 0.15 * Math.Sin(t * 11)), (b, st) => Decor4.Ball(At(2.1, 2.1, Top + 2.5), 0.75, 8, 5, 0, st)),
            Beds.Cut(startBeds, Decor4.Along(Q0, Q1, 9, null, t => 0.88 + 0.12 * Math.Sin(t * 8 + 1)), (b, st) => Decor4.Ball(At(3.5, 1.2, Top + 2.7), 0.7, 8, 5, 0, st)),
            Beds.Cut(startBeds, Decor4.Along(Q0, Q1, 9, null, t => 0.86 + 0.14 * Math.Cos(t * 10)), (b, st) => Decor4.Ball(At(2.9, 2.5, Top + 3.5), 0.65, 8, 5, 0, st)),
            Beds.Cut(startBeds, Decor4.Along(Q0, Q1, 9, null, t => 0.84 + 0.16 * Math.Sin(t * 13 + 2)), (b, st) => Decor4.Ball(At(2.2, 1.0, Top + 3.3), 0.6, 8, 5, 0, st)),
            Beds.Cut(startBeds, Decor4.Along(Q0, Q1, 9, null, t => 0.9 + 0.1 * Math.Cos(t * 7)), (b, st) => Decor4.Ball(At(3.1, 1.6, Top + 3.95), 0.5, 8, 5, 0, st))), true));
        list.AddRange(Flower(startBeds, -1.9, -2.6, 0.7, pink, 1));
        list.AddRange(Flower(startBeds, 2.9, -0.9, 0.55, amber, 2));
        list.AddRange(Flower(startBeds, -3.0, -0.7, 0.5, violet, 3));
        list.Add(Tuft(startBeds, 1.4, -2.9, 4));
        list.Add(Tuft(startBeds, -2.9, 1.8, 5));
        list.Add(Tuft(startBeds, 2.2, -2.4, 6));

        // ---- the shuttle: violet moss, glowing runes (its look) and a lantern riding along
        list.AddRange(Ground("Shuttle", shuttleBeds, 0, 7, "moss", moss, 21, 20));
        list.Add(Decor("Lantern post on the shuttle", "lantern", "bark", bark, () =>
            Beds.Cut(shuttleBeds, Still(2, 20), (b, st) => Decor4.Loft(At(2.6, 7.4), new[] { 0, 1.9 }, new[] { 0.09, 0.06 }, st, 6)), true));
        list.Add(Decor("Lantern", "lantern", "shard", amber, () =>
            Beds.Cut(shuttleBeds, Decor4.Along(Q0, Q1, 11, t => new Vec4(0, 0, 20 * t, 0)),
                     (b, st) => Decor4.Shard(new Vec4(2.6, Top + 2.3, 7.4, 0), 0.8, 0.22, st)), true));

        // ---- the far island, at z 34: crystals rise round you as you arrive (q 10); the finish is one bed back, at q -3.2..3
        list.AddRange(Ground("Far island", farBeds, 0, 34, "isle", grass, 31));
        for (int i = 0; i < 5; i++)
        {
            double a = Math.PI * (0.25 + 0.375 * i); // round the back and sides, the way in left open
            double cx = 2.95 * Math.Cos(a), cz = 34 + 2.95 * Math.Sin(a);
            Color col = i % 2 == 0 ? violet : cyan;
            double h = 1.4 + 0.45 * (i % 3);
            list.Add(Decor("Crystal rising as you arrive", "crystal", "glow", col, () =>
                Beds.Cut(farBeds, Decor4.Grow(2, Q1, 6, 0.1, 1.2),
                         (b, st) => Decor4.Crystal(At(cx, cz), h, 0.32, 1, 1.2, cx * 0.06, (cz - 34) * 0.06, 0, st)), true));
        }
        list.Add(Decor("Pine tree (trunk)", "tree", "bark", bark, () => Beds.Cut(farBeds, Still(),
            (b, st) => Decor4.Trunk(At(-2.6, 32.4), 1.6, 0.2, 0, 0, st)), true));
        list.Add(Decor("Pine tree", "tree", "foliage", leaves, () => Mesh4.Combine(
            Beds.Cut(farBeds, Decor4.Along(Q0, Q1, 7, null, t => 0.9 + 0.1 * Math.Sin(t * 10)), (b, st) => Decor4.PineCrown(At(-2.6, 32.4), 0.7, 2.4, 1.4, st)),
            Beds.Cut(farBeds, Decor4.Along(Q0, Q1, 7, null, t => 0.9 + 0.1 * Math.Sin(t * 10 + 1)), (b, st) => Decor4.PineCrown(At(-2.6, 32.4), 1.9, 2.0, 1.05, st)),
            Beds.Cut(farBeds, Decor4.Along(Q0, Q1, 7, null, t => 0.92 + 0.08 * Math.Sin(t * 10 + 2)), (b, st) => Decor4.PineCrown(At(-2.6, 32.4), 2.95, 1.6, 0.7, st))), true));
        list.Add(Tuft(farBeds, 2.7, 32.0, 7));
        list.AddRange(Flower(farBeds, 2.2, 31.6, 0.6, pink, 8));
        for (int i = 0; i < 3; i++)
        {
            double a = 2 * Math.PI * i / 3;
            double lx = 1.6 * Math.Cos(a), lz = 34 + 1.6 * Math.Sin(a), ly = Top + 2.6 + 0.4 * i;
            list.Add(Decor("Lantern over the finish", "lantern", "shard", amber, () =>
                Decor4.Shard(new Vec4(lx, ly, lz, 0), 0.7, 0.2, Decor4.Round(0, 3, 7, 0.1, 2.0))));
        }

        // ---- out in the sky
        // shards that bloom in and out as you move through q, each around its own q
        double[][] shards =
        {
            new double[] { -7, 6, -2, -6 }, new double[] { 8, 8, 4, -2 }, new double[] { -9, 3, 14, 2 }, new double[] { 7, 5, 20, 6 },
            new double[] { -6, 9, 26, -3 }, new double[] { 9, 2, 30, 1 }, new double[] { -8, 7, 40, 7 }, new double[] { 6, 10, 12, -7 },
        };
        for (int i = 0; i < shards.Length; i++)
        {
            double[] s = shards[i];
            Color col = i % 3 == 0 ? cyan : i % 3 == 1 ? violet : pink;
            list.Add(Decor("Floating shard, there only near one place in the 4th dimension", "shard", "shard", col, () =>
                Decor4.Shard(new Vec4(s[0], s[1], s[2], 0), 1.6, 0.42, Decor4.Round(s[3], 2.8, 7, 0.1, 2.5))));
        }

        // small islands far off, rising or sinking as you move through q
        double[][] isles =
        {
            // x, y, z, radius, rise over the level's q
            new[] { -17, 3, 10, 2.6, 5 }, new[] { 19, 6, 20, 3.2, -6 }, new[] { -24, 9, 34, 3.5, -4 },
            new[] { 15, -2, 44, 2.4, 7 }, new[] { -6, 14, 62, 4.5, 3 },
        };
        for (int i = 0; i < isles.Length; i++)
        {
            double[] s = isles[i];
            Func<Decor4.Station[]> st = () => Decor4.Along(Q0, Q1, 5, t => new Vec4(0, s[4] * (t - 0.5), 0, 0));
            list.Add(Decor("Sky island, rising and sinking along the 4th dimension", "sky-island", "farisle", grass, () =>
                Decor4.SkyIsle(new Vec4(s[0], s[1], s[2], 0), s[3], st(), 40 + i)));
            if (i % 2 == 0)
                list.Add(Decor("Pine tree on a sky island", "tree", "foliage", leaves, () =>
                    Decor4.PineCrown(new Vec4(s[0] + 0.3 * s[3], s[1], s[2], 0), 0.2, 2.2 * s[3] * 0.6, 0.45 * s[3], st())));
            else
                list.Add(Decor("Crystal on a sky island", "crystal", "glow", i == 1 ? cyan : violet, () =>
                    Decor4.Crystal(new Vec4(s[0] - 0.2 * s[3], s[1], s[2], 0), 1.3 * s[3], 0.22 * s[3], 1, 0, 0.1, 0, 0, st())));
        }

        // a moon that waxes and wanes as you move through q
        list.Add(Decor("A 4D moon", "moon", "moon", moon, () =>
            Decor4.Ball(new Vec4(-30, 42, 95, 0), 9, 14, 9, 0, Decor4.Along(Q0, Q1, 9, null, t => 0.7 + 0.3 * Math.Sin(Math.PI * t)))));

        return list.ToArray();
    }
}
