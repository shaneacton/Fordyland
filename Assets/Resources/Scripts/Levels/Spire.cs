using System;
using System.Collections.Generic;
using Color = UnityEngine.Color;
using V2 = UnityEngine.Vector2;
using V3 = UnityEngine.Vector3;

/// <summary>
/// The spire: a climb round and up a giant pillar of rock, from a meadow at dusk to a summit under the stars. It took the
/// place of The tower, which the owner found terrible: 24 slabs that looked alike, the next one never in sight.
///
/// Where things are: the spire stands at x 0, z 0. A place on it is an angle 'a' (degrees, growing the way D takes you, more than
/// 360 after once round), a distance r from the middle, a height and a q. A and D follow the ledges round, W goes
/// towards the spire, and the camera looks at it from outside (Levels.Climb, CameraRoutes.Round).
///
/// Six stretches, each asking something else, a lantern (Levels.Checkpoint.ledge) before each:
///   1 round steps    y 4 to 11.5: ledges round the spire, single jumps. The fourth is only there further along q.
///   2 side climb     11.5 to 22.9: all in the side view, Z / X: zigzag up, then kick up between two walls.
///   3 carrying stone 22.9 to 31: hold X, and a stone carries you up and round the spire (drift), hopping two low walls.
///   4 the cleft      31 to 38.6: wall jumps between two rocks in the 3D view, A / D.
///   5 bounce caps    38.6 to 52.6: springs (Piece.spring) that throw you up to ledges no jump reaches.
///   6 loose stones   52.6 to 62.4: stones that drop a moment after you land (Piece.loose), then the summit.
///
/// A step up is 1.1 or so for a jump (1.4), up to 1.9 for a double jump (2.5). Kicking off the spire itself works once per
/// ledge (PlayerController.wallAgainHeight), about 4.9 in all with both jumps: keep whatever must not be skipped higher.
/// Ledges have upright sides: one that leans out over you pushes you down again as you jump up past its rim.
/// Beside every ledge there is a stone over a gap in q, so the side view always has something to jump (Beds.cs).
/// </summary>
public static class Spire
{
    const double Radius = 4.4;      // the spire's
    const double Way = 6.2;         // how far from the middle you walk
    const double Outer = 8;         // where ledges end
    const double Foot = 4, Summit = 62.4;
    const double SummitRadius = 5.4; // inside the way, or its rim is over your head on the last jump
    const double SpireTop = Summit - 1.1; // the summit's ground stands right on it, bare rock (the look "spire" has no grass)

    static readonly Color rock = Beds.rock, cap = new Color(0.16f, 0.78f, 0.74f), capSpots = new Color(0.86f, 1f, 0.94f),
        looseRock = new Color(1f, 0.8f, 0.5f), cloud = new Color(1f, 0.84f, 0.86f);

    // ------------------------------------------------------------------ places and outlines

    static double Rad(double a) { return a * Math.PI / 180; }

    internal static Vec4 At(double a, double r, double y, double q = 0) { return new Vec4(r * Math.Sin(Rad(a)), y, -r * Math.Cos(Rad(a)), q); }

    static Vector4 Spot(double a, double y, double q, double r = Way)
    {
        Vec4 p = At(a, r, y);
        return new Vector4((float)p.x, (float)y, (float)p.z, (float)q);
    }

    // a ledge's outline: from inside the spire out to 'outer', 'half' degrees to either side of a, its outer edge round
    static double[] Arc(double a, double half, double outer = Outer)
    {
        var o = new List<double>();
        int n = Math.Max(2, (int)Math.Ceiling(half / 5));
        for (int i = 0; i <= n; i++) { Vec4 p = At(a - half + 2 * half * i / n, outer, 0); o.Add(p.x); o.Add(p.z); }
        foreach (int s in new[] { 1, -1 }) { Vec4 p = At(a + s * half, 3.7, 0); o.Add(p.x); o.Add(p.z); }
        return o.ToArray();
    }

    // a rectangle at angle a: from u0 to u1 along the way round, from r0 to r1 outwards. Its sides are straight, for kicking off
    static double[] Slab(double a, double u0, double u1, double r0, double r1)
    {
        double s = Math.Sin(Rad(a)), c = Math.Cos(Rad(a));
        Func<double, double, double[]> p = (u, r) => new[] { u * c + r * s, u * s - r * c };
        var o = new List<double>();
        o.AddRange(p(u0, r1)); o.AddRange(p(u1, r1)); o.AddRange(p(u1, r0)); o.AddRange(p(u0, r0));
        return o.ToArray();
    }

    // ------------------------------------------------------------------ pieces

    // grass changes on the way up: green at the foot, golden in the middle, pale and frosty near the stars
    static Color Grass(double y)
    {
        float t = (float)((y - Foot) / (Summit - Foot));
        var gold = new Color(0.93f, 0.8f, 0.4f); var frost = new Color(0.74f, 0.95f, 0.98f);
        return t < 0.5f ? Color.Lerp(Dusk.grass, gold, t * 2) : Color.Lerp(gold, frost, t * 2 - 1);
    }

    static string Isle(double top) { return "isle@" + top.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }

    static Levels.Piece Solid(string name, string kind, double[] outline, double y0, double top, double q0, double q1, double taper = 1, double inset = 0)
    {
        return new Levels.Piece { name = name, kind = kind, look = Isle(top), color = Grass(top),
            shape = () => Decor4.Shelf(outline, y0, top, q0, q1, taper, inset) };
    }

    static Levels.Piece Decor(string name, string kind, string look, Color color, Func<Mesh4> shape, bool solid = false)
    {
        return new Levels.Piece { name = name, kind = kind, look = look, color = color, solid = solid, decoration = true, shape = shape };
    }

    // a ledge at angle a, its top at y, there from q0 to q1, with a lump of rock hanging under it
    static void Ledge(List<Levels.Piece> list, string name, double a, double half, double y, double q0, double q1)
    {
        list.Add(Solid(name, "ledge", Arc(a, half), y - 0.8, y, q0, q1));
        double r = Math.Min(1.25, half * 0.1), mid = 0.5;
        list.Add(Decor(name + " (rocky root)", "root", Isle(y), Grass(y), () => Decor4.Underside(At(a, Way, y - 0.9), r, 1.5,
            Decor4.Along(q0 + mid, q1 - mid, 7, null, t => 0.3 + 0.7 * Math.Sin(Math.PI * (0.12 + 0.76 * t))), (int)a)).Rock());
    }

    // a stone over a gap in q beside a ledge, as far round as the ledge itself: something to jump in the side view
    static void Beside(List<Levels.Piece> list, double a, double half, double y, double q0, double q1)
    {
        list.Add(Solid("Stone beside it", "ledge", Arc(a, half), y - 0.7, y, q0, q1));
    }

    // the raised end of a ledge in q: something to jump where a stone beside it would look like the way on
    static void RaisedEnd(List<Levels.Piece> list, double a, double half, double y, double q0, double q1)
    {
        list.Add(Solid("Raised end of the ledge", "ledge", Arc(a, half), y - 0.3, y + 0.45, q0, q1));
    }

    static void Loose(List<Levels.Piece> list, double a, double y, double q0, double q1)
    {
        list.Add(new Levels.Piece { name = "Loose stone", kind = "loose-stone", color = looseRock, loose = true,
            shape = () => Decor4.Shelf(Arc(a, 10.5, 7.7), y - 0.5, y, q0, q1, 1, 0) });
    }

    const double springHigh = 4.5, capTall = 0.5;

    // a bounce cap: a fat springy mushroom cap, round in q too, whose top is at height y
    static void Cap(List<Levels.Piece> list, double a, double y, double q)
    {
        Vec4 at = At(a, Way, y - capTall);
        var p = new Vector4((float)at.x, (float)at.y, (float)at.z, (float)q);
        list.Add(new Levels.Piece { name = "Bounce cap", kind = "bounce-cap", color = cap, decoration = true, spring = (float)springHigh, position = p,
            shape = () => Decor4.Loft(new Vec4(0, 0, 0, 0), new[] { 0, 0.14, 0.36, capTall }, new[] { 1.0, 1.35, 1.2, 0.8 }, Decor4.Round(0, 1.35, 9, 0.5, 0, false), 14) });
        list.Add(new Levels.Piece { name = "Bounce cap's crown", kind = "bounce-cap", color = capSpots, decoration = true, solid = false, position = p,
            shape = () => Decor4.Loft(new Vec4(0, capTall - 0.03, 0, 0), new[] { 0, 0.05 }, new[] { 0.62, 0.55 }, Decor4.Round(0, 0.62, 7, 0.4, 0, false), 14) });
        list.Add(new Levels.Piece { name = "Bounce cap's stalk", kind = "bounce-cap", look = "bark", color = Dusk.bark, decoration = true, solid = false, position = p,
            shape = () => Decor4.Loft(new Vec4(0, 0, 0, 0), new[] { -1.5, -0.6, 0.05 }, new[] { 0.12, 0.3, 0.55 }, Decor4.Round(0, 0.5, 6, 0.4, 0, false), 8) });
    }

    // ------------------------------------------------------------------ the climb

    // the carrying stone: where its middle is at q
    const double carryA0 = 290, carryA1 = 387, carryY0 = 23.4, carryY1 = 30.2, carryQ0 = 4.6, carryQ1 = 16.6, carryRadius = 2.0;

    internal static Vec4 Carry(double q)
    {
        double t = Math.Max(0, Math.Min(1, (q - carryQ0) / (carryQ1 - carryQ0)));
        return At(carryA0 + (carryA1 - carryA0) * t, 6.4, carryY0 + (carryY1 - carryY0) * t, q);
    }

    static void CarryingStone(List<Levels.Piece> list)
    {
        var qs = new List<double> { 1.2 };
        for (int i = 0; i <= 8; i++) qs.Add(carryQ0 + (carryQ1 - carryQ0) * i / 8);
        qs.Add(19.0);
        for (int i = 0; i + 1 < qs.Count; i++)
        {
            Vec4 from = Carry(qs[i]) + new Vec4(0, -0.7, 0, 0), to = Carry(qs[i + 1]) + new Vec4(0, -0.7, 0, 0);
            list.Add(new Levels.Piece { name = "Carrying stone", kind = "carrying-stone", look = "rune", color = Dusk.moss, drift = Drift(from, to),
                shape = () => Shapes4.SweptPlatform(from, to, 0.7, carryRadius * 0.75, carryRadius, 12) });
        }
        foreach (double w in new[] { 5.2, 9.2, 13.2, 17.4 }) // as it turns away along q, one is always in sight; the last stops you at its end
        {
            Vec4 from = Carry(w), to = Carry(w + 0.55);
            list.Add(Beds.Wall("Low wall on the carrying stone", from.x, from.z, carryRadius, w, w + 0.55, from.y, 0.55, 12, Drift(from, to)));
        }
    }

    static V3 Drift(Vec4 from, Vec4 to)
    {
        double dq = to.q - from.q;
        return new V3((float)((to.x - from.x) / dq), (float)((to.y - from.y) / dq), (float)((to.z - from.z) / dq));
    }

    const double cleft = 118; // the angle of the cleft, stretch 4

    static Levels.Piece[] Pieces()
    {
        var list = new List<Levels.Piece>();
        const double low = -8, high = 32; // the q range of the spire and the scenery
        const double summitQ = 18.6;      // where the summit begins

        list.Add(new Levels.Piece { name = "The spire", kind = "spire", look = "spire", color = rock,
            shape = () => Decor4.Loft(new Vec4(0, 0, 0, 0), new[] { -14, SpireTop }, new[] { Radius, Radius }, Decor4.Along(summitQ, high, 2), 24) });
        // before the summit's q it goes on up: its top would be one long flat stretch in the side view, and a way round the end
        list.Add(new Levels.Piece { name = "The spire", kind = "spire", look = "spire", color = rock,
            shape = () => Decor4.Loft(new Vec4(0, 0, 0, 0), new[] { -14, Summit + 22 }, new[] { Radius, Radius }, Decor4.Along(low, summitQ, 2), 24) });

        // ---- the foot: a round meadow, in beds along q
        foreach (double[] b in new[] { new[] { -7.6, -5.6, 5.4 }, new[] { -5.6, -3.4, 4.8 }, new[] { -2.4, 1.8, 4 }, new[] { 2.9, 5.2, 4.8 }, new[] { 5.2, 8, 5.4 } })
        {
            var o = new List<double>();
            for (int k = 0; k < 20; k++) { Vec4 p = At(18 * k, 10.5, 0); o.Add(p.x); o.Add(p.z); }
            double[] round = o.ToArray();
            list.Add(Solid("Foot of the spire", "island", round, b[2] - 3.4, b[2], b[0], b[1], 0.86));
            list.Add(Decor("Foot of the spire (rocky root)", "root", Isle(b[2]), Grass(4), () => Decor4.Underside(new Vec4(0, b[2] - 3.4, 0, 0), 8.6, 9,
                Decor4.Along(b[0] + 0.2, b[1] - 0.2, 7, null, t => 0.35 + 0.65 * Math.Sin(Math.PI * (0.12 + 0.76 * t))), 7)).Rock());
        }

        // In the side view you see about 3.6 of q to each side. So a ledge is some 4 long in q, and past both its ends there is a
        // stone over a gap of about 1, or the end itself is raised: from every spot on it there is something to jump in sight

        // ---- 1: round steps
        Ledge(list, "Round step", 34, 13, 5.1, -2.2, 2.0); RaisedEnd(list, 34, 13, 5.1, -2.2, -1.5); RaisedEnd(list, 34, 13, 5.1, 1.3, 2.0);
        Ledge(list, "Round step", 72, 13, 6.2, -2.2, 2.0); RaisedEnd(list, 72, 13, 6.2, -2.2, -1.5); RaisedEnd(list, 72, 13, 6.2, 1.3, 2.0);
        Ledge(list, "Last step here", 112, 19, 7.3, -2.4, 2.1); RaisedEnd(list, 112, 19, 7.3, -2.4, -1.6);
        list.Add(Solid("Stone further along the 4th dimension", "ledge", Arc(112, 17), 7.4, 8.2, 3.5, 7.4)); RaisedEnd(list, 112, 17, 8.2, 6.6, 7.4);
        Ledge(list, "Round step", 155, 13, 9.3, 3.0, 7.0); Beside(list, 155, 13, 10.1, -0.1, 1.9); Beside(list, 155, 13, 8.5, 8.1, 10.1);
        Ledge(list, "Round step", 195, 13, 10.4, 3.0, 7.0); Beside(list, 195, 13, 11.2, -0.1, 1.9); Beside(list, 195, 13, 11.2, 8.1, 10.1);
        const double side = 238; // stretch 2 goes straight up here
        Ledge(list, "Lantern ledge 1", side, 20, 11.5, 3.4, 7.4); Beside(list, side, 20, 12.3, 0.2, 2.3);

        // ---- 2: the side climb, to the right, back to the left, and up between two walls
        Ledge(list, "Side step", side, 13, 12.6, 8.6, 11.0);
        Ledge(list, "Side step", side, 13, 13.8, 12.3, 14.8);
        list.Add(Solid("Side step", "ledge", Arc(side, 13), 14.5, 15.3, 9.2, 11.2)); // no root: it hangs over the first one
        list.Add(Solid("Floor of the shaft", "ledge", Arc(side, 13), 16.1, 16.9, 4.6, 8.3));
        list.Add(Solid("Shaft wall (left)", "tall-rock", Arc(side, 18), 15.6, 22.9, 1.2, 4.6));
        list.Add(Solid("Shaft wall (right)", "tall-rock", Arc(side, 18), 18.2, 24.3, 6.5, 7.2));
        Beside(list, side, 18, 23.7, -2.0, 0.1);

        // ---- 3: the carrying stone, then a rest
        CarryingStone(list); Beside(list, carryA0, 13, 24.2, -2.0, 0.1); Beside(list, carryA1, 13, 31.0, 20.0, 21.8);
        Ledge(list, "Lantern ledge 3", 436, 18, 31.0, 15.6, 19.6); Beside(list, 436, 18, 31.8, 12.4, 14.5); Beside(list, 436, 18, 31.8, 20.7, 22.8);

        // ---- 4: the cleft
        list.Add(Solid("Floor of the cleft", "ledge", Slab(cleft, -1.95, 0.8, 3.6, 7.8), 31.2, 32.0, 15.6, 19.6));
        list.Add(Solid("Cleft wall (left)", "tall-rock", Slab(cleft, -1.95, -0.88, 3.6, 7.8), 33.4, 40.2, 15.6, 19.6));
        list.Add(Solid("Cleft wall (right)", "tall-rock", Slab(cleft, 0.72, 4.9, 3.6, 7.8), 30.4, 38.6, 15.6, 19.6));
        foreach (double[] s in new[] { new[] { 12.4, 14.5 }, new[] { 20.7, 22.8 } })
        {
            list.Add(Solid("Stone beside it", "ledge", Slab(cleft, -1.95, 0.7, 3.6, 7.8), 32.1, 32.8, s[0], s[1]));
            list.Add(Solid("Stone beside it", "ledge", Slab(cleft, 0.72, 4.9, 3.6, 7.8), 38.7, 39.4, s[0], s[1]));
        }

        // ---- 5: bounce caps, the second one straight up in the side view
        Cap(list, 176, 38.4, 17.6);
        Ledge(list, "Cap ledge", 212, 14, 42.0, 15.9, 18.9); Beside(list, 212, 14, 42.8, 12.7, 14.8);
        Cap(list, 212, 42.0, 21.7);
        Ledge(list, "Cap ledge", 212, 14, 45.6, 24.2, 27.1); Beside(list, 212, 14, 46.4, 27.8, 29.9);
        Cap(list, 247, 45.4, 26.4);
        Cap(list, 281, 48.9, 26.4);
        Ledge(list, "Lantern ledge 5", 328, 19, 52.4, 24.2, 28.2); Beside(list, 328, 19, 53.2, 21.0, 23.1); Beside(list, 328, 19, 53.2, 29.3, 31.4);

        // ---- 6: loose stones, two hops along q among them. The ones beside them lie lower: no way on from there
        Loose(list, 366, 53.5, 24.4, 27.8); Loose(list, 366, 52.7, 21.3, 23.3); Loose(list, 366, 52.7, 28.9, 30.9);
        Loose(list, 400, 54.6, 24.4, 27.8); Loose(list, 400, 53.8, 28.9, 30.9);
        Loose(list, 400, 55.6, 20.4, 23.2); Loose(list, 400, 54.8, 17.3, 19.3);
        Loose(list, 434, 56.7, 20.4, 23.6); Loose(list, 434, 55.9, 17.3, 19.3); Loose(list, 434, 55.9, 24.7, 26.7);
        Loose(list, 468, 57.8, 20.4, 23.6); Loose(list, 468, 57.0, 17.3, 19.3); Loose(list, 468, 57.0, 24.7, 26.7);
        Loose(list, 502, 58.9, 20.4, 23.4); Loose(list, 502, 58.1, 17.3, 19.3);
        Loose(list, 502, 60.1, 24.6, 27.6); Loose(list, 502, 59.3, 28.7, 30.7);
        Loose(list, 536, 61.2, 24.4, 27.8); Loose(list, 536, 60.4, 21.3, 23.3); Loose(list, 536, 60.4, 28.9, 30.9);

        // ---- the summit, in beds along q
        foreach (double[] b in new[] { new[] { summitQ, 20.6, Summit + 1.6 }, new[] { 20.6, 22.9, Summit + 0.8 }, new[] { 24.0, 28.0, Summit }, new[] { 29.1, 30.6, Summit + 0.8 }, new[] { 30.6, 32, Summit + 1.6 } })
        {
            var o = new List<double>();
            for (int k = 0; k < 20; k++) { Vec4 p = At(18 * k, SummitRadius, 0); o.Add(p.x); o.Add(p.z); }
            double[] round = o.ToArray();
            list.Add(Solid("The summit", "island", round, SpireTop, b[2], b[0], b[1]));
        }
        Dress(list);
        return list.ToArray();
    }

    // ------------------------------------------------------------------ dressing: what grows on the spire, and the sky round it

    static Color Leaves(double y)
    {
        float t = (float)((y - Foot) / (Summit - Foot));
        var autumn = new Color(0.95f, 0.56f, 0.3f); var frost = new Color(0.6f, 0.82f, 0.95f);
        return t < 0.5f ? Color.Lerp(Dusk.leaves, autumn, t * 2) : Color.Lerp(autumn, frost, t * 2 - 1);
    }

    static Decor4.Station[] Lasting(double q0, double q1, int n = 2) { return Decor4.Along(q0, q1, n); }

    // a tree at angle a, r from the middle, on ground at y that is there from q0 to q1
    static void Tree(List<Levels.Piece> list, double a, double r, double y, double q0, double q1, double s)
    {
        Vec4 p = At(a, r, y);
        list.Add(Decor("Tree (trunk)", "tree", "bark", Dusk.bark, () => Decor4.Trunk(p, 2.2 * s, 0.22 * s, 0.08, 0, Lasting(q0, q1)), true));
        list.Add(Decor("Tree", "tree", "foliage", Leaves(y), () => Mesh4.Combine(
            Decor4.Ball(p + new Vec4(0.2 * s, 2.8 * s, 0, 0), 1.0 * s, 9, 6, 0, Lasting(q0, q1)),
            Decor4.Ball(p + new Vec4(-0.5 * s, 2.3 * s, 0.3 * s, 0), 0.7 * s, 8, 5, 0, Lasting(q0, q1)),
            Decor4.Ball(p + new Vec4(0.7 * s, 2.3 * s, -0.4 * s, 0), 0.6 * s, 8, 5, 0, Lasting(q0, q1))), true));
    }

    static void Pine(List<Levels.Piece> list, double a, double r, double y, double q0, double q1, double s)
    {
        Vec4 p = At(a, r, y);
        list.Add(Decor("Pine tree (trunk)", "tree", "bark", Dusk.bark, () => Decor4.Trunk(p, 1.0 * s, 0.17 * s, 0, 0, Lasting(q0, q1)), true));
        list.Add(Decor("Pine tree", "tree", "foliage", Leaves(y), () => Mesh4.Combine(
            Decor4.PineCrown(p, 0.5 * s, 1.7 * s, 0.85 * s, Lasting(q0, q1)), Decor4.PineCrown(p, 1.4 * s, 1.5 * s, 0.62 * s, Lasting(q0, q1))), true));
    }

    static void Flower(List<Levels.Piece> list, double a, double r, double y, double q0, double q1, double h, Color head)
    {
        Vec4 p = At(a, r, y);
        list.Add(Decor("Flower (stem)", "flower", "foliage", Dusk.blade, () => Decor4.Loft(p, new[] { 0, h }, new[] { 0.05, 0.035 }, Lasting(q0, q1), 5, 0.08)));
        list.Add(Decor("Glowing flower", "flower", "glow", head, () => Decor4.Ball(p + new Vec4(0.08 * h, h + 0.12, 0, 0), 0.2, 7, 4, 0,
            Decor4.Along(q0, q1, 7, null, t => 0.8 + 0.25 * Math.Sin(t * 14 + a)))));
    }

    static void Crystals(List<Levels.Piece> list, double a, double r, double y, double q0, double q1, double s, Color c)
    {
        Vec4 p = At(a, r, y);
        list.Add(Decor("Crystals", "crystal", "glow", c, () => Mesh4.Combine(
            Decor4.Crystal(p, 1.7 * s, 0.3 * s, 1, 0, 0.1, 0.06, 0, Decor4.Along(q0, q1, 5, null, t => 0.75 + 0.25 * Math.Sin(7 * t + a))),
            Decor4.Crystal(p + At(a + 90, 0.45 * s, 0), 1.0 * s, 0.22 * s, 1, 0, -0.2, 0.1, 0, Decor4.Along(q0, q1, 5, null, t => 0.75 + 0.25 * Math.Cos(6 * t + a)))), true));
    }

    static void Dress(List<Levels.Piece> list)
    {
        const double low = -8, high = 32;
        // the foot (no tree between a 0 and 180: the camera looks past there at the first steps)
        Tree(list, -38, 7.6, Foot, -2.4, 1.8, 1.15); Tree(list, 286, 8.8, Foot, -2.4, 1.8, 0.9); Tree(list, 200, 8.6, Foot, -2.4, 1.8, 1);
        Pine(list, 262, 7.4, Foot, -2.4, 1.8, 1.2); Tree(list, 20, 8.8, 4.8, 2.9, 5.2, 1);
        double[][] flowers = { new[] { -14, 9.4, 0.55 }, new[] { 14, 9.0, 0.7 }, new[] { -26, 6.2, 0.6 }, new[] { 26, 5.6, 0.5 }, new[] { 300, 9.3, 0.7 } };
        for (int i = 0; i < flowers.Length; i++) Flower(list, flowers[i][0], flowers[i][1], Foot, -2.4, 1.8, flowers[i][2], i % 2 == 0 ? Dusk.violet : Dusk.amber);

        // on the ledges, close to the rock and out of the way
        Flower(list, 118, 7.5, 7.3, -1.6, 2.1, 0.5, Dusk.amber);
        Crystals(list, 160, 4.9, 9.3, 3.0, 7.0, 0.7, Dusk.cyan);
        Pine(list, 252, 5.0, 11.5, 3.4, 7.4, 0.6);
        Pine(list, 251, 5.0, 22.9, 1.2, 4.6, 0.7);
        Crystals(list, 448, 4.9, 31, 15.6, 19.6, 0.8, Dusk.violet);
        Crystals(list, 151, 5.0, 38.6, 15.6, 19.6, 0.7, Dusk.cyan);
        Pine(list, 220, 4.95, 42, 15.9, 18.9, 0.6);
        Crystals(list, 341, 4.9, 52.4, 24.2, 28.2, 0.8, Dusk.cyan);

        // leafy cushions growing on the spire all the way up, fuller at some q than at others
        var rnd = new Random(5);
        for (int i = 0; i < 34; i++)
        {
            double a = 137.5 * i + 20 * rnd.NextDouble(), y = 5.5 + 54.5 * i / 34, size = 0.55 + 0.5 * rnd.NextDouble(), turn = 6 * rnd.NextDouble();
            list.Add(Decor("Leaves growing on the spire", "ivy", "foliage", Leaves(y), () =>
            {
                Func<double, double> full = t => 0.75 + 0.25 * Math.Sin(16 * t + turn);
                return Mesh4.Combine(
                    Decor4.Ball(At(a, Radius - 0.12 * size, y), size, 9, 5, 0, Decor4.Along(low, high, 13, null, full)),
                    Decor4.Ball(At(a + 11 * size, Radius - 0.1 * size, y - 0.75 * size), 0.72 * size, 8, 5, 0, Decor4.Along(low, high, 13, null, full)),
                    Decor4.Ball(At(a - 9 * size, Radius - 0.1 * size, y - 1.1 * size), 0.6 * size, 8, 5, 0, Decor4.Along(low, high, 13, null, full)),
                    Decor4.Ball(At(a + 2 * size, Radius - 0.1 * size, y - 1.9 * size), 0.42 * size, 7, 4, 0, Decor4.Along(low, high, 13, null, full)));
            }));
        }

        // a ring of clouds you climb through, and more of them higher up and lower down, always beyond the camera's way round
        for (int i = 0; i < 22; i++)
        {
            double a = 360.0 / 11 * i + 14 * rnd.NextDouble(), r = 24 + 16 * rnd.NextDouble(), y = i < 13 ? 17 + 13 * rnd.NextDouble() : i < 17 ? -6 + 12 * rnd.NextDouble() : 36 + 16 * rnd.NextDouble();
            double s = 1.7 + 1.5 * rnd.NextDouble();
            list.Add(Decor("Cloud", "cloud", null, cloud, () =>
            {
                Vec4 p = At(a, r, y);
                Decor4.Station[] st = Decor4.Along(low, high, 5, t => new Vec4(3 * (t - 0.5), 0, 0, 0), t => 0.85 + 0.15 * Math.Sin(9 * t + a));
                Func<double, double, double, Mesh4> puff = (along, up, big) => Decor4.Ball(p + At(a + 90, along * s, up * s), big * s, 10, 6, 0, st);
                return Mesh4.Combine(puff(0, 0.25, 1), puff(1.15, 0, 0.75), puff(-1.2, 0.02, 0.8), puff(2.0, -0.2, 0.48), puff(-2.05, -0.18, 0.5), puff(0.5, -0.2, 0.7));
            }));
        }

        // small islands far off, each rising or sinking as you move through q
        double[][] isles = { new double[] { 40, 30, 2, 3, 4 }, new double[] { 130, 34, 9, 3.4, -5 }, new double[] { 215, 28, 16, 2.6, 5 }, new double[] { 305, 36, 24, 3.6, -5 },
            new double[] { 70, 32, 33, 3, 5 }, new double[] { 165, 30, 41, 2.8, -4 }, new double[] { 260, 34, 47, 3.4, 5 }, new double[] { 350, 38, 55, 4, -4 } };
        for (int i = 0; i < isles.Length; i++)
        {
            double[] s = isles[i];
            Func<Decor4.Station[]> st = () => Decor4.Along(low, high, 5, t => new Vec4(0, s[4] * (t - 0.5), 0, 0));
            list.Add(Decor("Sky island, rising and sinking along the 4th dimension", "sky-island", "farisle", Grass(s[2]), () => Decor4.SkyIsle(At(s[0], s[1], s[2]), s[3], st(), 60 + i)).Rock(s[4] / (high - low)));
            list.Add(Decor("Pine tree on a sky island", "tree", "foliage", Leaves(s[2]), () => Decor4.PineCrown(At(s[0], s[1], s[2]), 0.2, 1.3 * s[3], 0.42 * s[3], st())));
        }

        // up where it is night: shards that glow, each round its own q, and a big moon
        for (int i = 0; i < 14; i++)
        {
            double a = 51 * i, r = 21 + 9 * rnd.NextDouble(), y = 40 + 26 * rnd.NextDouble(), q = 16 + 14 * rnd.NextDouble();
            Color c = i % 3 == 0 ? Dusk.cyan : i % 3 == 1 ? Dusk.violet : Dusk.amber;
            list.Add(Decor("Floating shard, there only near one place in the 4th dimension", "shard", "shard", c, () =>
                Decor4.Shard(At(a, r, y), 1.8, 0.45, Decor4.Round(q, 6, 7, 0.1, 2.5))));
        }
        list.Add(Decor("A 4D moon", "moon", "moon", Dusk.moon, () => Decor4.Ball(At(150, 110, 84), 11, 16, 10, 0, Decor4.Along(low, high, 9, null, t => 0.6 + 0.4 * Math.Sin(Math.PI * t)))));

        // the summit: trees and crystals along its rim, away from where you come up (a 176) and from the camera's way in
        Tree(list, 318, 4.5, Summit, 24.0, 28.0, 0.8); Pine(list, 352, 4.7, Summit, 24.0, 28.0, 0.9); Tree(list, 28, 4.4, Summit, 24.0, 28.0, 0.7);
        Crystals(list, 62, 4.6, Summit, 24.0, 28.0, 1.1, Dusk.violet); Crystals(list, 284, 4.6, Summit, 24.0, 28.0, 1.0, Dusk.cyan);
        Flower(list, 100, 4.8, Summit, 24.0, 28.0, 0.6, Dusk.amber); Flower(list, 246, 4.8, Summit, 24.0, 28.0, 0.6, Dusk.amber); Flower(list, 124, 4.2, Summit, 24.0, 28.0, 0.45, Dusk.violet);
    }

    // ------------------------------------------------------------------ lanterns, tips, arrows

    static Levels.Checkpoint Lantern(int n, double a, double y, double q, double q0, double q1, double lampA, string tip)
    {
        Vec4 lamp = At(lampA, 5.0, 0);
        return new Levels.Checkpoint { name = "Lantern " + n, ledge = true, at = Spot(a, y + 2, q), q0 = (float)q0, q1 = (float)q1,
            lamp = new V2((float)lamp.x, (float)lamp.z), tip = tip };
    }

    static WayArrow Arrow(double q, double ground, double yMin, double yMax, bool left = false)
    {
        return new WayArrow(q, ground) { yMin = (float)yMin, yMax = (float)yMax, left = left };
    }

    static Levels.Tip Tip(double a, double y, double tall, string title, string text, bool stays = false)
    {
        Vec4 p = At(a, Way, y);
        return new Levels.Tip { x = (float)p.x, z = (float)p.z, y = (float)y, tall = (float)tall, stays = stays, radius = 1.8f, title = title, text = text };
    }

    public static readonly Levels.Level level = new Levels.Level
    {
        name = "The spire",
        hint = "Climb! D takes you round the spire, Space jumps. Press Space again in the air for more",
        start = Spot(0, 6, 0, 7.4),
        sky = "dusk",
        fallLimit = -4,
        pieces = Pieces(),
        checkpoints = new[]
        {
            Lantern(1, 238, 11.5, 5, 3.4, 7.4, 226, "Now climb in the right-hand view: X to the right, Z to the left"),
            Lantern(2, 238, 22.9, 2.9, 1.2, 4.6, 226, "Step onto the violet stone and hold X: it carries you up. Jump its low walls"),
            Lantern(3, 436, 31.0, 17.6, 15.6, 19.6, 424, "Up between the rocks: push into one with A or D and jump, then the other"),
            Lantern(4, 146, 38.6, 17.6, 15.6, 19.6, 143, "Land on the bounce caps: they throw you higher than you can jump"),
            Lantern(5, 328, 52.4, 26.2, 24.2, 28.2, 316, "The loose stones drop when you stand on them. Keep moving, all the way up"),
        },
        tips = new[]
        {
            Tip(112, 7.6, 3, "No ledge ahead?", "It goes on further along the 4th dimension: hop over the gap with X"),
            Tip(212, 42.3, 3, "The next cap is over the gap", "Hop onto it with X, and hold X as it throws you up"),
            // these two stay until you are up. They end below the lantern above them: its own words are for what comes next
            Tip(238, 19.4, 3, "Kick from wall to wall", "Push into a wall with Z or X and press Space, then the other wall", true),
            Tip(cleft, 34.6, 3.3, "Kick from rock to rock", "Push into a rock with A or D and press Space, then the other rock", true),
        },
        arrows = new[]
        {
            Arrow(1.4, 7.3, 6.8, 9.2),
            // off the start's stretch of q the first steps are not there: back
            new WayArrow(4.1, 4.8) { left = true, qMin = 2.6f, yMax = 7 }, new WayArrow(-4.5, 4.8) { qMax = -3.1f, yMax = 7 },
            new WayArrow(5.55, 16.9) { up = true, yMin = 16.5f, yMax = 22.5f, qMin = 3, qMax = 9 },
            new WayArrow(6.6, 11.5) { yMin = 11, yMax = 13, qMax = 8.4f }, Arrow(10.2, 11.35, 12.4, 13.9), // that one below the step above it
            Arrow(12.9, 13.8, 13.7, 15.3, true), Arrow(9.2, 15.3, 15.2, 16.9, true),
            Arrow(3.2, 22.9, 22.8, 24.6),
            Arrow(18.3, 42, 41.8, 43.5),
        },
        climb = new Levels.Climb
        {
            bottom = (float)Foot, top = (float)Summit, fellTo = 5.5f, fellFrom = 6,
            views = new[]
            {
                new Levels.Climb.View(5, 15, 9.5f, 26), new Levels.Climb.View(11, 15, 9.5f, 26),
                new Levels.Climb.View(13, 12, 9.5f, 0), new Levels.Climb.View(22, 12, 9.5f, 4),
                new Levels.Climb.View(24, 16, 10.5f, 26), new Levels.Climb.View(31, 16, 10.5f, 22),
                new Levels.Climb.View(33, 10, 9.5f, 4), new Levels.Climb.View(39.5f, 10, 10, 20),
                new Levels.Climb.View(52, 12, 10.5f, 26), new Levels.Climb.View(61, 16, 10, 22),
                new Levels.Climb.View(63, 16, 9.5f, 0),
            },
            way = new[]
            {
                Spot(0, 4.2, 0, 7.4), Spot(34, 5.3, 0), Spot(72, 6.4, 0), Spot(112, 7.5, 0), Spot(112, 8.4, 5), Spot(155, 9.5, 5), Spot(195, 10.6, 5),
                Spot(238, 11.7, 5), Spot(238, 12.8, 10), Spot(238, 14, 13.4), Spot(238, 15.5, 10), Spot(238, 17.1, 6), Spot(238, 23.1, 2.9), Spot(carryA0, 23.6, 3), Spot(carryA1, 30.4, 17.6),
                Spot(436, 31.2, 17.6), Spot(cleft, 32.2, 17.6), Spot(146, 38.8, 17.6), Spot(212, 42.2, 17.6), Spot(212, 45.8, 26.4), Spot(328, 52.6, 26.2), Spot(366, 53.7, 26), Spot(400, 54.8, 26), Spot(400, 55.8, 22), Spot(434, 56.9, 22), Spot(468, 58, 22), Spot(502, 59.1, 22), Spot(502, 60.3, 26), Spot(536, 61.4, 26),
                Spot(0, Summit + 0.2, 26, 3),
            },
        },
        finish = new Levels.Finish { from = new Vec4(0, Summit, 0, 24.0), to = new Vec4(0, Summit, 0, 28.0), radius = 1.9, viewPitch = 11, viewDistance = 9.5f, rideDistance = 12 },
    };
}
