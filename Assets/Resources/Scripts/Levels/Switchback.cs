using System;
using System.Collections.Generic;
using Color = UnityEngine.Color;
using V3 = UnityEngine.Vector3;

/// <summary>
/// Level 3, Switchback isles: the way swaps between 3D stretches, run straight ahead (+z) with W A S D, and side-view
/// stretches, run along the 4th dimension (+q) with Z and X. A gold ring on the ground marks each hand-over and is a
/// checkpoint (Levels.Checkpoint.ring). 3D stretches have waddlers (Levels.Walker, at the player's q, shown only within
/// their stretch's q); side stretches have The long ridge's walkers that pace along q (Levels.Walker.alongQ). Never both in one stretch.
///
/// Layout (x is always 0): 3D stretch A at q 0 (z 0..30), side stretch B at z 30 (q 0..37), 3D stretch C at q 37
/// (z 30..70), side stretch D at z 70 (q 37..86), 3D stretch E at q 86 (z 70..100, the finish). 3D islands reach
/// 2 to 3 of q round their stretch, with a step or, over a gap, a stone beside them, in sight from the middle of the island; side platforms are 4.5 wide round their x, z.
/// Nothing lies flat along q for longer than Beds.longest.
/// </summary>
public static class Switchback
{
    const double Top = 4;
    static readonly Color grass = Dusk.grass, leaves = Dusk.leaves, bark = Dusk.bark, cyan = Dusk.cyan,
        violet = Dusk.violet, amber = Dusk.amber, pink = Dusk.pink;

    // the q of each 3D stretch, and of the rings (z, q) where control hands over
    const double QA = 0, QC = 37, QE = 86;
    const double H = 3; // how far a 3D stretch's islands reach along q on either side of it

    static Levels.Piece Decor(string name, string kind, string look, Color color, Func<Mesh4> shape)
    {
        return new Levels.Piece { name = name, kind = kind, look = look, color = color, solid = false, decoration = true, shape = shape };
    }

    // a round island at (0, z), its top 'r' wide and at height 'top', there from q0 to q1, with a grass carpet
    static void Island(List<Levels.Piece> list, string name, double z, double r, double q0, double q1, double top = Top)
    {
        double y = top - Top;
        list.Add(new Levels.Piece { name = name, kind = "island", look = "farisle", color = grass,
            shape = () => Shapes4.SweptPlatform(new Vec4(0, y, z, q0), new Vec4(0, y, z, q1), Top, r * 0.85, r, 16) });
        list.Add(Decor(name + " (grass)", "grass", "isle", grass,
            () => Decor4.Carpet(new Vec4(0, top - 0.1, z, 0), r + 0.06, 0.14, Decor4.Along(q0, q1, 2), (int)(z * 7 + q0))));
    }

    // a low wall across an island, so there is something to jump in sight from all of it
    static void Low(List<Levels.Piece> list, double z, double r, double q0, double q1, double top = Top)
    {
        list.Add(Beds.Wall("Low wall across the 4th dimension", 0, z, r, q0, q1, top, 0.9, 16));
    }

    static void Tree(List<Levels.Piece> list, double x, double z, double q0, double q1, double s)
    {
        list.Add(new Levels.Piece { name = "Tree (trunk)", kind = "tree", look = "bark", color = bark, decoration = true,
            shape = () => Decor4.Trunk(new Vec4(x, Top, z, 0), 2.2 * s, 0.22 * s, 0.1, 0, Decor4.Along(q0, q1, 2)) });
        list.Add(new Levels.Piece { name = "Tree", kind = "tree", look = "foliage", color = leaves, decoration = true,
            shape = () => Mesh4.Combine(
                Decor4.Ball(new Vec4(x + 0.2 * s, Top + 2.8 * s, z, 0), 1.0 * s, 9, 6, 0, Decor4.Along(q0, q1, 5)),
                Decor4.Ball(new Vec4(x - 0.5 * s, Top + 2.3 * s, z + 0.3 * s, 0), 0.7 * s, 8, 5, 0, Decor4.Along(q0, q1, 5))) });
    }

    static Levels.Piece[] Pieces()
    {
        var list = new List<Levels.Piece>();
        // ---- A: 3D, along z at q 0. Beside the way, a stone over a gap or a step up, on alternating sides
        Island(list, "Starting island", 0, 4.5, QA - H, 1.8);
        Low(list, 0, 4.5, -2.5, -1.8);
        Island(list, "Stone beside it", 0, 3.5, 3.2, 5.4, Top + 0.9);
        Island(list, "Hop isle", 10, 4.3, QA - H, QA + H);
        Low(list, 10, 4.3, 1.7, 2.4);
        Island(list, "Hop isle (raised)", 10, 4.3, -6.4, QA - H, Top + 0.8);
        Island(list, "Waddle isle", 20, 4.6, QA - H, QA + H);
        Island(list, "Waddle isle (raised)", 20, 4.6, QA + H, 6.4, Top + 0.8);
        Island(list, "Stone beside it", 20, 4.6, -6.6, -4.2);
        // first ring island: reached in 3D, left along q (B)
        Island(list, "First ring island", 30, 4.5, QA - H, 2.4);
        Low(list, 30, 4.5, QA - H, -2.4);
        Tree(list, -3.2, -1.5, QA - H, 1.8, 1);
        Tree(list, 3.4, 20.5, QA - H, QA + H, 0.8);

        // ---- B: side view, along q at z 30: gaps and steps up and down. A step up stands right behind a walker, with no gap
        // between, and the next gap is more than 7 past the middle of its walk: so the bounce off its head never drops you
        // into one, not with X held (about 3) and not with Space held too (about 5.7)
        Island(list, "Little step", 30, 4.5, 3.6, 7.9, Top + 0.8);
        Island(list, "Ridge stone 1", 30, 4.5, 9.6, 15.1);
        Island(list, "Ridge step", 30, 4.5, 15.1, 20.6, Top + 0.9);
        Island(list, "Ridge stone 2", 30, 4.5, 22.2, 27.8);
        Island(list, "Ridge step", 30, 4.5, 27.8, 33.4, Top + 0.9);
        // second ring island: reached along q, left in 3D (C)
        Island(list, "Second ring island", 30, 4.5, 33.4, 39.4);
        Island(list, "Second ring island (raised)", 30, 4.5, 39.4, 43, Top + 0.8);

        // ---- C: 3D, along z at q 37
        Island(list, "Lantern isle", 40, 4.3, QC - H, QC + H);
        Island(list, "Lantern isle (raised)", 40, 4.3, QC + H, 43.4, Top + 0.8);
        Low(list, 40, 4.3, QC - H, 34.7);
        Island(list, "Wide green", 50, 4.6, QC - H, 38.8);
        Island(list, "Stone beside it", 50, 4.6, 30.4, 32.8, Top + 0.9);
        Island(list, "Stone beside it", 50, 4.6, 40, 42.4);
        Island(list, "Small isle", 60, 4.3, QC - H, QC + H);
        Island(list, "Small isle (raised)", 60, 4.3, 30.6, QC - H, Top + 0.8);
        Low(list, 60, 4.3, 39.3, QC + H);
        Island(list, "Third ring island", 70, 4.5, QC - H, 39.4);
        Low(list, 70, 4.5, QC - H, 34.6);
        Tree(list, -3.4, 50, QC - H, 38.8, 0.9);

        // ---- D: side view, along q at z 70: four steps up, a drop over a gap, and one more hop
        Island(list, "Little step", 70, 4.5, 40.5, 45, Top + 0.8);
        Island(list, "Low stone", 70, 4.5, 46.6, 52.2);
        Island(list, "Middle step", 70, 4.5, 52.2, 58, Top + 0.9);
        Island(list, "High step", 70, 4.5, 58, 63.8, Top + 1.8);
        Island(list, "Top step", 70, 4.5, 63.8, 68.4, Top + 2.7);
        Island(list, "Long stone", 70, 4.5, 69.8, 75);
        Island(list, "Last step", 70, 4.5, 75, 80.9, Top + 0.9);
        Island(list, "Fourth ring island", 70, 4.5, 82.2, 88.2);
        Low(list, 70, 4.5, 82.9, 83.6);
        Island(list, "Fourth ring island (raised)", 70, 4.5, 88.2, 91.8, Top + 0.8);

        // ---- E: 3D, along z at q 86, to the finish
        Island(list, "Last hop", 80, 4.3, 84.2, QE + H);
        Island(list, "Stone beside it", 80, 4.3, 80.6, 82.7, Top + 0.9);
        Low(list, 80, 4.3, 88.3, QE + H);
        Island(list, "Last green", 90, 4.6, QE - H, 87.8);
        Island(list, "Stone beside it", 90, 4.6, 89.3, 91.4);
        Low(list, 90, 4.6, QE - H, 83.7);
        Island(list, "Finish island", 100, 4.5, QE - H, QE + H);
        Island(list, "Finish island (raised)", 100, 4.5, QE + H, 92.4, Top + 0.8);
        Low(list, 100, 4.5, QE - H, 83.7);
        Tree(list, 3.3, 101.5, QE - H, QE + H, 1);

        // ---- far off in the sky: shards round each stretch, so the sky is never empty
        double[][] shards = { new double[] { -12, 8, 15, QA }, new double[] { 12, 9, 30, 20 }, new double[] { -13, 7, 55, QC },
                              new double[] { 13, 10, 70, 62 }, new double[] { -12, 9, 95, QE } };
        foreach (double[] s in shards)
        {
            Color c = s[0] < 0 ? cyan : pink;
            list.Add(Decor("Floating shard", "shard", "shard", c, () =>
                Decor4.Shard(new Vec4(s[0], s[1], s[2], 0), 1.6, 0.42, Decor4.Round(s[3], 9, 7, 0.1, 2.5))));
        }
        return list.ToArray();
    }

    // a waddler pacing across a 3D island at z, shown only within its island's q ('left' and 'right' of q)
    static Levels.Walker Waddle(double z, double x0, double x1, double q, float phase, double left = H, double right = H)
    {
        return new Levels.Walker { from = new V3((float)x0, (float)Top, (float)z), to = new V3((float)x1, (float)Top, (float)z),
                                   phase = phase, speed = 1.1f, qMin = (float)(q - left), qMax = (float)(q + right) };
    }

    // a walker pacing along q on a side-view platform at z, from q0 to q1, on ground at height 'top'
    static Levels.Walker Pace(double z, double q0, double q1, float phase, double top = Top)
    {
        var at = new V3(0, (float)top, (float)z);
        // alongQ: The long ridge's walkers (Ridge.cs), shown only while you are on this side stretch (near its z)
        return new Levels.Walker { name = "Walker", from = at, to = at, alongQ = true, q0 = (float)q0, q1 = (float)q1, phase = phase,
                                   speed = 1.6f, zMin = (float)z - 5, zMax = (float)z + 5 };
    }

    static Levels.Checkpoint Ring(string name, double z, double q, string tip)
    {
        return new Levels.Checkpoint { name = name, ring = true, at = new Vector4(0, 6, (float)z, (float)q), tip = tip };
    }

    public static readonly Levels.Level level = new Levels.Level
    {
        name = "Switchback isles",
        hint = "Gold rings swap the way: W A S D in 3D, Z and X in the side view on the right",
        start = new Vector4(0, 6, -1, 0),
        sky = "dusk",
        fallLimit = -8,
        pieces = Pieces(),
        walkers = new[]
        {
            // 3D stretches: waddlers where the bounce lands on ground: 1.6 to 3.8 past them with W, 5.1 to 7.2 with W and Space (Meadow.isles)
            Waddle(10.4, -1.3, 1.3, QA, 0.2f, H, 1.6),
            Waddle(20.6, 1.3, -1.3, QA, 0.6f).Wearing(),
            Waddle(40.4, -1.3, 1.3, QC, 0.4f, 2.2, H),
            Waddle(47.3, -1.3, 1.3, QC, 0.1f, H, 1.9),
            Waddle(50.7, 1.3, -1.3, QC, 0.55f, H, 1.9).Wearing(),
            Waddle(60.4, -1.3, 1.3, QC, 0.8f, H, 2.2),
            Waddle(80.4, 1.3, -1.3, QE, 0.3f, 1.8, 2.2),
            Waddle(90.6, -1.3, 1.3, QE, 0.7f, 2.2, 1.8),
            // side stretches: walkers along q, never near the spot where a jump from the platform before comes down
            Pace(30, 12.8, 13.8, 0.3f).Wearing(),
            Pace(30, 25.4, 27.0, 0.7f),
            Pace(70, 49.9, 51.4, 0.5f),
            Pace(70, 60.9, 61.7, 0.2f, Top + 1.8).Wearing(),
            Pace(70, 73.4, 74.1, 0.6f),
        },
        checkpoints = new[]
        {
            Ring("Gold ring 1", 30, QA, "Now run with X along the side view on the right"),
            Ring("Gold ring 2", 30, QC, "Back to W A S D in the 3D view"),
            Ring("Gold ring 3", 70, QC, "Side view again: run on with X"),
            Ring("Gold ring 4", 70, QE, "W A S D to the balloon"),
        },
        // the side stretches only: they show while you are at that stretch's z
        arrows = new[]
        {
            new WayArrow(QA + 1.5, Top, 25.5, 34.5), new WayArrow(5.8, Top + 0.8, 25.5, 34.5), new WayArrow(12.4, Top, 25.5, 34.5),
            new WayArrow(19, Top + 0.9, 25.5, 34.5), new WayArrow(25.6, Top, 25.5, 34.5),
            new WayArrow(QC + 1.5, Top, 65.5, 74.5), new WayArrow(43, Top + 0.8, 65.5, 74.5), new WayArrow(50, Top, 65.5, 74.5),
            new WayArrow(55.5, Top + 0.9, 65.5, 74.5), new WayArrow(60.5, Top + 1.8, 65.5, 74.5), new WayArrow(66.2, Top + 2.7, 65.5, 74.5), new WayArrow(73.3, Top, 65.5, 74.5),
            new WayArrow(78.2, Top + 0.9, 65.5, 74.5),
        },
        finish = new Levels.Finish { from = new Vec4(0, Top, 101.5, 83.7), to = new Vec4(0, Top, 101.5, QE + H), radius = 2 },
    };
}
