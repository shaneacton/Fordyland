using System;
using System.Collections.Generic;
using Color = UnityEngine.Color;

/// <summary>
/// Level 3, the 4D garden: one big lawn with a paved path from the start to the finish, and along it a showcase of 4D
/// decorations (Cells/Decor4.cs): woods, mushrooms, crystals, a gateway, a picnic table with chairs, rocks, a giant you
/// walk between, and a few things that are only there further along q. Decorations are solid, each part on its own
/// (LevelManager.Load), except the flat path; the side view shows the flat twins when you stand under the giant or
/// the gateway. Coordinates are world coordinates; the lawn's top is at y = 4.
/// </summary>
public static class Garden
{
    const double G = 4; // the lawn's top

    static readonly Color trunk = new Color(0.45f, 0.29f, 0.17f), leaves = new Color(0.22f, 0.62f, 0.28f),
        needles = new Color(0.1f, 0.42f, 0.3f), cyan = new Color(0.35f, 0.85f, 1f), violet = new Color(0.68f, 0.38f, 1f),
        amber = new Color(1f, 0.72f, 0.2f), stone = new Color(0.82f, 0.8f, 0.74f), rock = new Color(0.5f, 0.5f, 0.54f),
        wood = new Color(0.72f, 0.5f, 0.3f), sand = new Color(0.86f, 0.76f, 0.55f), mushroom = new Color(0.9f, 0.2f, 0.18f),
        stem = new Color(0.95f, 0.9f, 0.8f), skin = new Color(0.95f, 0.75f, 0.6f), denim = new Color(0.2f, 0.3f, 0.6f);

    static Vec4 At(double x, double z, double q = 0) { return new Vec4(x, G, z, q); }

    static Levels.Piece Decor(string name, string kind, Color color, Func<Mesh4> shape, bool solid = true)
    {
        return new Levels.Piece { name = name, kind = kind, color = color, solid = solid, decoration = true, shape = shape };
    }

    static readonly Beds.Bed[] beds = Beds.Of(-10.5, -4, G,  -2.8, 2, G,  3.2, 8.3, G,  8.3, 11.9, G + 0.8);

    static Levels.Piece Lawn(Beds.Bed b)
    {
        return new Levels.Piece { name = "Lawn", kind = "island", look = b.top > G ? "farisle" : "isle", color = Dusk.grass,
            shape = () => Shapes4.SweptPlatform(new Vec4(0, b.top - G, 0, b.q0), new Vec4(0, b.top - G, 0, b.q1), G, 20, 20, 24) };
    }

    // too tall for a double jump, low enough to see the garden over it
    static Levels.Piece Hedge(Beds.Bed b)
    {
        return new Levels.Piece { name = "Hedge", kind = "wall", look = "foliage", color = Dusk.leaves,
            shape = () => Decor4.Block(-18.4, 18.4, G - 0.1, G + 3.4, 7.7, 8.4, b.q0, b.q1) };
    }

    const double middle = -0.4; // the middle of the way's bed along q: wide things stand there, whole and clear of both gaps

    // a shape's stations along q, cut off at the edges of the bed it stands on: nothing hangs over a gap (HangingOverGaps)
    static Decor4.Station[] OnBed(double q, Decor4.Station[] st)
    {
        foreach (Beds.Bed b in beds)
            if (q >= b.q0 && q <= b.q1) return Decor4.Within(st, Math.Max(b.q0, st[0].q), Math.Min(b.q1, st[st.Length - 1].q));
        return st;
    }

    static IEnumerable<Levels.Piece> Pine(string name, double x, double z, double q, double height)
    {
        double width = 0.45 * height;
        yield return Decor(name + " (trunk)", "tree", trunk, () => Decor4.Trunk(At(x, z, q), height * 0.4, 0.22 + 0.03 * height));
        yield return Decor(name, "tree", needles, () => Decor4.PineCrown(At(x, z, q), height * 0.22, height * 0.8, width,
            OnBed(q, Decor4.Round(q, width, 7, 0.12, 0.5, false))));
    }

    static IEnumerable<Levels.Piece> Person(string name, double x, double z, double q, double size, Color shirt,
                                            double spread = 1, bool hat = false)
    {
        // modelled only when the garden is first loaded, not while the game starts
        var p = new Lazy<Decor4.Person>(() => Decor4.MakePerson(At(x, z, q), size, spread, true, hat));
        yield return Decor(name + " (legs)", "person", denim, () => p.Value.legs);
        yield return Decor(name, "person", shirt, () => p.Value.body);
        yield return Decor(name + " (head)", "person", skin, () => p.Value.head);
        if (hat) yield return Decor(name + " (party hat)", "person", amber, () => p.Value.hat);
    }

    static Levels.Piece[] Pieces()
    {
        var list = new List<Levels.Piece>
        {
            // beds along q with gaps and a step between them (Beds.cs); the way starts and ends on the second one
            Lawn(beds[0]), Lawn(beds[1]), Lawn(beds[2]), Lawn(beds[3]),
            // a hedge right across the middle and left beds: the way on is over the gap to the right, past it, and back
            Hedge(beds[0]), Hedge(beds[1]),
            Beds.Wall("Low wall across the 4th dimension", 0, 0, 20, -8.4, -7.7, G, 0.9, 24),
            // the path: square flagstones, laid on the lawn for its whole q range
            Decor("Path", "path-stones", sand, () =>
            {
                var stones = new List<Mesh4>();
                foreach (Beds.Bed b in beds)
                    for (double z = -15; z <= 12.1; z += 3) stones.Add(Decor4.Block(-1.3, 1.3, b.top, b.top + 0.06, z - 1.3, z + 1.3, b.q0, b.q1));
                return Mesh4.Combine(stones.ToArray());
            }, false), // flat on the lawn: walked over, not bumped into
        };

        // the woods by the start: pines, and a round tree leaning over the path
        list.AddRange(Pine("Pine tree", -4.5, -11, middle, 5.5));
        list.AddRange(Pine("Small pine", -7, -6.5, 0.1, 4));
        list.AddRange(Pine("Pine tree", -9.5, 2, middle, 6.5));
        list.AddRange(Pine("Pine tree", 9.5, -4, -0.6, 6));
        list.AddRange(Pine("Pine tree", -8.5, 11, -0.8, 5.5));
        list.AddRange(Pine("Pine tree", 9, 12, middle, 6.5));
        list.Add(Decor("Round tree (trunk)", "tree", trunk, () => Decor4.Trunk(At(4.2, -9, middle), 3.4, 0.35, -0.35)));
        list.Add(Decor("Round tree", "tree", leaves, () => Mesh4.Combine(
            Decor4.Ball(new Vec4(2.6, G + 4.4, -9, middle), 2.4),
            Decor4.Ball(new Vec4(4.2, G + 5.2, -9.6, 0.4), 1.5))));

        // mushrooms
        foreach (double[] m in new[] { new[] { -2.5, -8, 0, 0.5 }, new[] { -3.2, -7.3, 0.4, 0.38 }, new[] { -2.2, -7, -0.5, 0.3 } })
        {
            double mx = m[0], mz = m[1], mq = m[2], r = m[3];
            list.Add(Decor("Mushroom (stalk)", "mushroom", stem, () => Decor4.Trunk(At(mx, mz, mq), r * 1.1, r * 0.3)));
            list.Add(Decor("Mushroom", "mushroom", mushroom, () => Decor4.Cap(At(mx, mz, mq), r * 1.05, r)));
        }

        // crystals: a cluster right of the path, a lone one left, one leaning into the 4th dimension
        list.Add(Decor("Crystal", "crystal", cyan, () => Mesh4.Combine(
            Decor4.Crystal(At(4.5, -4), 3.2, 0.55, 1.2, 1.4),
            Decor4.Crystal(At(5.3, -3.4, 0.2), 2.1, 0.4, 0.9, -1.0, 0.35, 0.2),
            Decor4.Crystal(At(3.9, -4.7, -0.2), 1.7, 0.35, 0.8, 1.0, -0.3, -0.25))));
        list.Add(Decor("Crystal leaning into the 4th dimension", "crystal", violet, () =>
            Decor4.Crystal(At(5.4, -5, 0), 2.6, 0.4, 0.7, 0.8, 0.1, 0, 0.45)));
        list.Add(Decor("Crystal", "crystal", violet, () => Decor4.Crystal(At(-4.5, -3, 0), 2.4, 0.45, 1, -1.2)));

        // the gateway the path runs through: narrower along q than across the path, so all of it stands on the way's bed
        list.Add(Decor("Gateway", "arch", stone, () => Decor4.Arch(At(0, 0, middle), 2.2, 3.4, 0.3, 1.8)));

        // a picnic: a table with chairs on every side, the 4th dimension's sides too
        list.Add(Decor("Picnic table", "table", wood, () => Decor4.Table(At(-5.5, 4), 1.0, 1.1, 1.0)));
        list.Add(Decor("Chair", "chair", wood, () => Decor4.Chair(At(-5.5, 2.3), -1, -1)));
        list.Add(Decor("Chair", "chair", wood, () => Decor4.Chair(At(-5.5, 5.7), 1, 1)));
        list.Add(Decor("Chair in the 4th dimension", "chair", wood, () => Decor4.Chair(At(-5.5, 4, -1.8), -1, -1)));
        list.Add(Decor("Chair in the 4th dimension", "chair", wood, () => Decor4.Chair(At(-5.5, 4, 1.6), 1, 1)));
        list.AddRange(Person("Picnicker", -3, 3, 0, 1.1, new Color(1f, 0.45f, 0.2f), 1, true));

        // rocks (solid: climb them)
        list.Add(Decor("Boulder", "rock", rock, () => Decor4.Rock(At(5, 3), 1.5, 1), true));
        list.Add(Decor("Rock", "rock", rock, () => Decor4.Rock(At(6.8, 5.4, 0.5), 0.9, 2), true));
        list.Add(Decor("Rock", "rock", rock, () => Decor4.Rock(At(4, 6.6, -0.4), 0.7, 3), true));

        // a giant standing over the path: walk between its legs
        list.AddRange(Person("Giant", 0, 9.5, 0, 3.2, new Color(0.2f, 0.7f, 0.65f), 2.4));

        // crystals behind and beside the balloon
        for (int i = 0; i < 6; i++)
        {
            if (i == 2 || i == 3) continue; // the front is the balloon's
            double a = Math.PI * (0.15 + 0.34 * i); // round the far side, leaving the way in open
            double cx = Math.Sin(a) * 4.2, cz = 16 + Math.Cos(a) * 4.2, cq = (i % 3 - 1) * 0.8;
            Color col = i % 2 == 0 ? cyan : violet;
            double h = 1.8 + 0.5 * (i % 3);
            list.Add(Decor("Crystal", "crystal", col, () => Decor4.Crystal(At(cx, cz, cq), h, 0.4, 0.9, 1.0, -cx * 0.05, -(cz - 16) * 0.05)));
        }

        // further along the 4th dimension: only there once you slide that far
        list.Add(Decor("Giant crystal, far along the 4th dimension", "crystal", amber, () => Decor4.Crystal(At(-3, 12, 7), 4.5, 0.8, 1.6, 1.6)));
        list.AddRange(Person("Someone far along the 4th dimension", 3, 12.5, -7, 1.2, new Color(0.85f, 0.3f, 0.6f)));
        list.Add(Decor("Boulder, far along the 4th dimension", "rock", rock, () => Decor4.Rock(At(-3, -2, -7), 1.6, 4), true));

        return list.ToArray();
    }

    public static readonly Levels.Level level = new Levels.Level
    {
        name = "The 4D garden",
        hint = "A hedge blocks the path. Hop the gap on the right with X, pass it, hop back",
        start = new Vector4(0, 8, -15, 0),
        sky = "dusk",
        pieces = Pieces(),
        finish = new Levels.Finish { from = new Vec4(0, G, 16, -2.8), to = new Vec4(0, G, 16, 2),
                                     viewPitch = 15, viewDistance = 6, rideDistance = 6.2f } // in front of the giant, not behind it
    };
}
