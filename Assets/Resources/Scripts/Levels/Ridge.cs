using System;
using System.Collections.Generic;
using Color = UnityEngine.Color;
using V3 = UnityEngine.Vector3;

/// <summary>
/// Level 2, Ridge run: a side-view platformer. The way runs along q (Z / X), so the side view on the right is where
/// you play it: gaps to jump, steps up and down, and walls that need the double jump or a wall jump. Every block of
/// the ridge is 8 wide in x and z, so in the 3D view you can't fall off sideways. Waddlers walk back and forth along
/// q (Levels.Walker.alongQ: they keep to your x and z) and squash when you land on them, as in Bounce meadow.
/// </summary>
public static class Ridge
{
    const double W = 4;        // the ridge's half-width in x and in z
    const double Bottom = -5;  // every block reaches down to here
    static readonly Color grass = Dusk.grass, rock = new Color(0.8f, 0.68f, 0.62f), bark = Dusk.bark, blade = Dusk.blade;

    // a stretch of ridge from q0 to q1 with its top at 'top'
    static Levels.Piece Ground(string name, double q0, double q1, double top)
    {
        return new Levels.Piece { name = name, kind = "ridge", look = "farisle", color = grass,
            shape = () => Decor4.Block(-W, W, Bottom, top, -W, W, q0, q1) };
    }

    // a wall across the whole ridge, standing on ground at 'ground', 'height' tall
    static Levels.Piece Wall(string name, double q0, double q1, double ground, double height)
    {
        return new Levels.Piece { name = name, kind = "wall", look = "farisle", color = rock,
            shape = () => Decor4.Block(-W, W, ground - 0.2, ground + height, -W, W, q0, q1) };
    }

    // grass tufts and a flower here and there, each only over a short stretch of q, so the 3D view passes them by
    static void Tufts(List<Levels.Piece> list, double q0, double q1, double top, int seed)
    {
        var rnd = new Random(seed);
        for (double q = q0 + 0.8; q < q1 - 0.8; q += 2.2 + rnd.NextDouble())
        {
            double x = (rnd.NextDouble() * 2 - 1) * 3.2, z = 1.5 + rnd.NextDouble() * 2.2;
            double qq = q, h = 0.45 + 0.4 * rnd.NextDouble();
            list.Add(new Levels.Piece { name = "Grass tuft", kind = "grass", look = "foliage", color = blade, solid = false, decoration = true,
                shape = () => Decor4.Loft(new Vec4(x, top, z, 0), new[] { 0, h }, new[] { 0.09, 0.01 }, Decor4.Round(qq, 0.5, 5, 0.3, 0, false), 4) });
        }
    }

    // the ridge along q: [name, q from, q to, top]
    static readonly object[][] stretches =
    {
        new object[] { "Start of the ridge", -4.0, 8.0, 0.0 },
        new object[] { "First hop",          9.8, 15.2, 0.0 },
        new object[] { "Low step",           15.2, 20.0, 1.0 },
        new object[] { "High step",          20.0, 24.0, 2.0 },
        new object[] { "Wall ledge",         26.5, 35.2, 1.0 },
        new object[] { "Ledge step",         35.2, 37.8, 1.9 }, // right behind the walker: a bounce off its head lands here
        new object[] { "Little ledge",       37.8, 42.6, 0.0 },
        new object[] { "Waddler run",        44.5, 57.0, 0.0 },
        new object[] { "Stair 1",            57.0, 61.0, 1.2 },
        new object[] { "Stair 2",            61.0, 64.0, 2.4 },
        new object[] { "Stair 3",            64.0, 67.0, 3.6 },
        new object[] { "Last wall ledge",    70.0, 76.6, 2.0 }, // running off the wall you land at about 75.9
        new object[] { "Finish ledge",       78.5, 83.0, 2.0 },
        new object[] { "Finish step",        83.0, 88.5, 2.9 },
    };

    static Levels.Piece[] Pieces()
    {
        var list = new List<Levels.Piece>();
        int seed = 200;
        foreach (object[] s in stretches)
        {
            double q0 = (double)s[1], q1 = (double)s[2], top = (double)s[3];
            list.Add(Ground((string)s[0], q0, q1, top));
            Tufts(list, q0, q1, top, seed++);
        }
        // low walls, a single jump each, where the ridge would lie flat for longer than Beds.longest
        list.Add(Wall("Low wall", 2.6, 3.4, 0, 0.9));
        list.Add(Wall("Low wall", 49.8, 50.6, 0, 1.0));
        // behind you at the start, and past the balloon: something in sight there too
        list.Add(Wall("Low wall", -2.8, -2.1, 0, 0.9));
        list.Add(Wall("Low wall", 87.8, 88.5, 2.9, 0.9));
        // two walls: the double jump (or a wall jump) clears both, a single jump neither. At 2.2 and 2.4 no double jump did
        list.Add(Wall("Tall wall", 31, 32, 1, 1.9));
        list.Add(Wall("Taller wall", 73, 74, 2, 2.05));

        // a lantern-lit tree at the start and a moon that waxes and wanes along q, for the dusk
        list.Add(new Levels.Piece { name = "Tree (trunk)", kind = "tree", look = "bark", color = bark, solid = false, decoration = true,
            shape = () => Decor4.Trunk(new Vec4(-2.6, 0, 2.6, 0), 2.2, 0.22, 0.1, 0, Decor4.Round(-1, 1.2, 7, 0.5, 0, false)) });
        list.Add(new Levels.Piece { name = "Tree", kind = "tree", look = "foliage", color = Dusk.leaves, solid = false, decoration = true,
            shape = () => Decor4.Ball(new Vec4(-2.4, 2.9, 2.6, -1), 1.1, 9, 6, 0, Decor4.Round(-1, 1.3, 7, 0.4)) });
        list.Add(new Levels.Piece { name = "A 4D moon", kind = "moon", look = "moon", color = Dusk.moon, solid = false, decoration = true,
            shape = () => Decor4.Ball(new Vec4(-26, 34, 90, 0), 9, 14, 9, 0, Decor4.Along(-10, 95, 9, null, t => 0.7 + 0.3 * Math.Sin(Math.PI * t))) });
        return list.ToArray();
    }

    static Levels.Walker Walk(double top, float q0, float q1, float phase, float speed = 1.4f)
    {
        return new Levels.Walker { alongQ = true, from = new V3(0, (float)top, 0), to = new V3(0, (float)top, 0),
                                   q0 = q0, q1 = q1, phase = phase, speed = speed };
    }

    public static readonly Levels.Level level = new Levels.Level
    {
        name = "Ridge run",
        hint = "Watch the right-hand view: Z / X run along the ridge. Squash the waddlers!",
        start = new Vector4(0, 2, 0, 0),
        sky = "dusk",
        fallLimit = -7,
        pieces = Pieces(),
        walkers = new[]
        {
            Walk(0, 12.4f, 14.4f, 0.3f, 1.2f),
            Walk(1, 33.2f, 34.4f, 0.6f, 1.0f).Wearing(),
            Walk(0, 47.9f, 49.0f, 0.1f, 1.2f),
            Walk(0, 54.0f, 56.2f, 0.55f, 1.4f).Wearing(),
            Walk(2, 80.6f, 82.2f, 0.2f, 1.0f).Wearing(), // in front of the finish, clear of where the jump over the last gap lands (79.1-79.4)
        },
        checkpoints = new[]
        {
            new Levels.Checkpoint { name = "Checkpoint 1", alongQ = true, at = new Vector4(0, 3, 0, 28),
                                    tip = "Too tall? Jump again in mid-air, or kick off the wall" },
            new Levels.Checkpoint { name = "Checkpoint 2", alongQ = true, at = new Vector4(0, 2, 0, 46),
                                    tip = "Hold Space as you land on a waddler to bounce higher" },
            new Levels.Checkpoint { name = "Checkpoint 3", alongQ = true, at = new Vector4(0, 4, 0, 71.5f),
                                    tip = "One last wall, then the balloon" },
        },
        // about one to a platform: the side view is only some 7 of q wide, so there is always one in it or just ahead
        arrows = new[]
        {
            new WayArrow(1.5, 0), new WayArrow(7, 0), new WayArrow(13, 0), new WayArrow(18, 1), new WayArrow(22.2, 2),
            new WayArrow(29.3, 1), new WayArrow(34.2, 1), new WayArrow(40.2, 0), new WayArrow(47.5, 0), new WayArrow(53.5, 0),
            new WayArrow(59.5, 1.2), new WayArrow(65.5, 3.6), new WayArrow(71.8, 2), new WayArrow(77.3, 2),
        },
        finish = new Levels.Finish { from = new Vec4(0, 2.9, 0, 84.2), to = new Vec4(0, 2.9, 0, 87.8), radius = 3.8, alongQ = true, mooring = 1.7f },
    };
}
