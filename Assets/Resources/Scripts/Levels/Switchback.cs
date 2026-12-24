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
/// (z 30..70), side stretch D at z 70 (q 37..86), 3D stretch E at q 86 (z 70..100, the finish). 3D islands span 12
/// of q round their stretch, so a little Z/X there is harmless; side platforms are 4.5 wide round their x, z.
/// </summary>
public static class Switchback
{
    const double Top = 4;
    static readonly Color grass = Dusk.grass, leaves = Dusk.leaves, bark = Dusk.bark, cyan = Dusk.cyan,
        violet = Dusk.violet, amber = Dusk.amber, pink = Dusk.pink;

    // the q of each 3D stretch, and of the rings (z, q) where control hands over
    const double QA = 0, QC = 37, QE = 86;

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
        // ---- A: 3D, along z at q 0
        Island(list, "Starting island", 0, 4.5, QA - 6, QA + 6);
        Island(list, "Hop isle", 10, 4, QA - 6, QA + 6);
        Island(list, "Waddle isle", 20, 4.5, QA - 6, QA + 6);
        // first ring island: reached in 3D, left along q (B)
        Island(list, "First ring island", 30, 4.5, QA - 6, 7);
        Tree(list, -3.2, -1.5, QA - 6, QA + 6, 1);
        Tree(list, 3.4, 20.5, QA - 6, QA + 6, 0.8);

        // ---- B: side view, along q at z 30: gaps and a step up, then down
        Island(list, "Ridge stone 1", 30, 4.5, 9, 15);
        Island(list, "Ridge step", 30, 4.5, 17.5, 22.5, Top + 0.9);
        Island(list, "Ridge stone 2", 30, 4.5, 24.8, 31);
        // second ring island: reached along q, left in 3D (C)
        Island(list, "Second ring island", 30, 4.5, 33, QC + 6);

        // ---- C: 3D, along z at q 37
        Island(list, "Lantern isle", 40, 4, QC - 6, QC + 6);
        Island(list, "Wide green", 50, 4.5, QC - 6, QC + 6);
        Island(list, "Small isle", 60, 4, QC - 6, QC + 6);
        Island(list, "Third ring island", 70, 4.5, QC - 6, 45);
        Tree(list, -3.4, 50, QC - 6, QC + 6, 0.9);

        // ---- D: side view, along q at z 70: three steps up, then a drop
        Island(list, "Low stone", 70, 4.5, 47, 53);
        Island(list, "Middle step", 70, 4.5, 55.5, 60.5, Top + 0.9);
        Island(list, "High step", 70, 4.5, 63, 68, Top + 1.8);
        Island(list, "Long stone", 70, 4.5, 70.5, 78);
        Island(list, "Fourth ring island", 70, 4.5, 80, QE + 6);

        // ---- E: 3D, along z at q 86, to the finish
        Island(list, "Last hop", 80, 4, QE - 6, QE + 6);
        Island(list, "Last green", 90, 4, QE - 6, QE + 6);
        Island(list, "Finish island", 100, 4.5, QE - 6, QE + 6);
        Tree(list, 3.3, 101.5, QE - 6, QE + 6, 1);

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

    // a waddler pacing across a 3D island at z, shown only within that stretch's q
    static Levels.Walker Waddle(double z, double x0, double x1, double q, float phase)
    {
        return new Levels.Walker { from = new V3((float)x0, (float)Top, (float)z), to = new V3((float)x1, (float)Top, (float)z),
                                   phase = phase, qMin = (float)(q - 6), qMax = (float)(q + 6) };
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
            // 3D stretches: waddlers
            Waddle(10, -2.4, 2.4, QA, 0.2f),
            Waddle(21, 2.8, -2.8, QA, 0.6f),
            Waddle(40, -2.4, 2.4, QC, 0.4f),
            Waddle(48.5, -3, 3, QC, 0.1f),
            Waddle(51.5, 3, -3, QC, 0.55f),
            Waddle(60, -2.4, 2.4, QC, 0.8f),
            Waddle(80, 2.4, -2.4, QE, 0.3f),
            Waddle(90, -2.4, 2.4, QE, 0.7f),
            // side stretches: walkers along q
            Pace(30, 10, 14, 0.3f),
            Pace(30, 25.5, 30.2, 0.7f),
            Pace(70, 48, 52, 0.5f),
            Pace(70, 63.6, 67.4, 0.2f, Top + 1.8),
            Pace(70, 71.5, 77, 0.6f),
        },
        checkpoints = new[]
        {
            Ring("Gold ring 1", 30, QA, "Now run with X along the side view on the right"),
            Ring("Gold ring 2", 30, QC, "Back to W A S D in the 3D view"),
            Ring("Gold ring 3", 70, QC, "Side view again: run on with X"),
            Ring("Gold ring 4", 70, QE, "W A S D to the finish"),
        },
        // each stretch's own, in the view it is run in: at a ring the arrows change sides with the controls
        arrows = new[]
        {
            WayArrow.Ahead(2.4, Top, QA - 6, QA + 6), WayArrow.Ahead(10.5, Top, QA - 6, QA + 6), WayArrow.Ahead(22.4, Top, QA - 6, QA + 6),
            WayArrow.Right(3.2, Top, 25.5, 34.5), WayArrow.Right(12, Top, 25.5, 34.5), WayArrow.Right(20, Top + 0.9, 25.5, 34.5),
            WayArrow.Right(28, Top, 25.5, 34.5),
            WayArrow.Ahead(33, Top, QC - 2.1, QC + 6), WayArrow.Ahead(40.5, Top, QC - 6, QC + 6), WayArrow.Ahead(52.4, Top, QC - 6, QC + 6),
            WayArrow.Ahead(60.5, Top, QC - 6, QC + 6),
            WayArrow.Right(QC + 3.2, Top, 65.5, 74.5), WayArrow.Right(50, Top, 65.5, 74.5), WayArrow.Right(58, Top + 0.9, 65.5, 74.5),
            WayArrow.Right(65.5, Top + 1.8, 65.5, 74.5), WayArrow.Right(74, Top, 65.5, 74.5),
            WayArrow.Ahead(73, Top, QE - 2.1, QE + 6), WayArrow.Ahead(80.5, Top, QE - 6, QE + 6), WayArrow.Ahead(90.5, Top, QE - 6, QE + 6),
        },
        finish = new Levels.Finish { from = new Vec4(0, Top, 101.5, QE - 6), to = new Vec4(0, Top, 101.5, QE + 6), radius = 2 },
    };
}
