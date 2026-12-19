using System;

/// <summary>
/// 4D decorations: crystals, trees, rocks, furniture, people. Every one is a real 4D solid, so it shows in the 3D view
/// (its slice at the player's q) and in the side view (its slice at the player's x and z), and changes as you move.
///
/// Two ways of making them:
/// - Round ones (Loft): a stack of rings, upright along y, given at a few stations along q. Between stations the
///   rings blend. A station's scale shrinks the rings towards the ends of its q range, so the shape is round in q as
///   well: a crystal grows and shrinks as you slide past it, and in the side view it is a diamond.
/// - Built ones (furniture, the arch, people): a 3D object that spans a little range of q, joined to its "flat twin",
///   the same object drawn in q and y, standing on the object's own x and z. The 3D view shows the 3D object; standing
///   in it, the side view shows the flat twin. In 4D both are one object (a table has legs in x, z and q).
/// All positions are world coordinates; 'at' is the point the decoration stands on (its base centre).
/// </summary>
public static class Decor4
{
    /// <summary>The rings' shape at one q: their scale (1 = as given), how tall, a turn, and a shift in x and z.</summary>
    public struct Station
    {
        public double q, scale, height, twist, dx, dz;
    }

    /// <summary>
    /// n stations from q-half to q+half, spaced so the scale follows a circle: the shape is round in q.
    /// The ends get minScale (a ring cannot shrink to a point). 'twist' is the whole turn (radians) across them.
    /// </summary>
    public static Station[] Round(double q, double half, int n, double minScale, double twist = 0, bool scaleHeight = true)
    {
        var st = new Station[n];
        for (int s = 0; s < n; s++)
        {
            double t = (double)s / (n - 1);
            double scale = Math.Max(minScale, Math.Sin(Math.PI * t));
            st[s] = new Station { q = q - half * Math.Cos(Math.PI * t), scale = scale, height = scaleHeight ? scale : 1, twist = twist * (t - 0.5) };
        }
        return st;
    }

    /// <summary>
    /// A stack of rings (heights ys above 'at', radii rs; radii must not be 0) swept through the stations. 'lean'
    /// shifts each ring by its height times (leanX, leanZ, leanQ), so it can tilt in any direction, the 4th too.
    /// jitter[j, k], if given, scales corner k of ring j (rocks).
    /// </summary>
    public static Mesh4 Loft(Vec4 at, double[] ys, double[] rs, Station[] st, int sides,
                             double leanX = 0, double leanZ = 0, double leanQ = 0, double[,] jitter = null)
    {
        int rings = ys.Length, n = st.Length;
        var b = new Mesh4.Builder();
        var v = new int[n, rings, sides];
        var c = new int[n, rings]; // the centre of each ring
        for (int s = 0; s < n; s++)
        {
            for (int j = 0; j < rings; j++)
            {
                double y = ys[j] * st[s].height;
                var centre = new Vec4(at.x + st[s].dx + leanX * y, at.y + y, at.z + st[s].dz + leanZ * y, st[s].q + leanQ * y);
                for (int k = 0; k < sides; k++)
                {
                    double angle = 2 * Math.PI * k / sides + st[s].twist;
                    double r = rs[j] * st[s].scale * (jitter != null ? jitter[j, k] : 1);
                    v[s, j, k] = b.AddVertex(centre + new Vec4(Math.Cos(angle) * r, 0, Math.Sin(angle) * r, 0));
                }
                c[s, j] = b.AddVertex(centre);
            }
        }
        for (int s = 0; s + 1 < n; s++)
        {
            for (int k = 0; k < sides; k++)
            {
                int next = (k + 1) % sides;
                for (int j = 0; j + 1 < rings; j++)
                {
                    // the side between two rings, swept from this station to the next
                    b.AddCube(new[]
                    {
                        v[s, j, k], v[s, j, next], v[s, j + 1, k], v[s, j + 1, next],
                        v[s + 1, j, k], v[s + 1, j, next], v[s + 1, j + 1, k], v[s + 1, j + 1, next]
                    });
                }
                // the bottom and the top, swept likewise
                foreach (int j in new[] { 0, rings - 1 })
                    b.AddPrism(c[s, j], v[s, j, k], v[s, j, next], c[s + 1, j], v[s + 1, j, k], v[s + 1, j, next]);
            }
        }
        // the whole 3D shape at the first and the last station closes it
        foreach (int s in new[] { 0, n - 1 })
        {
            for (int j = 0; j + 1 < rings; j++)
            {
                for (int k = 0; k < sides; k++)
                {
                    int next = (k + 1) % sides;
                    b.AddPrism(c[s, j], v[s, j, k], v[s, j, next], c[s, j + 1], v[s, j + 1, k], v[s, j + 1, next]);
                }
            }
        }
        return b.Build();
    }

    /// <summary>A 4D box from corner to corner (x0..x1, y0..y1, z0..z1, q0..q1).</summary>
    public static Mesh4 Block(double x0, double x1, double y0, double y1, double z0, double z1, double q0, double q1)
    {
        Vec4 centre = new Vec4((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2, (q0 + q1) / 2);
        return Shapes4.Box(x1 - x0, y1 - y0, z1 - z0, q1 - q0).Transformed(p => p + centre);
    }

    // ------------------------------------------------------------------ round things

    /// <summary>A 4D ball (a glome, cut into rings): a ball in the 3D view that grows and shrinks, a disc in the side view.</summary>
    public static Mesh4 Ball(Vec4 centre, double radius, int sides = 9, int rings = 6, int stations = 7)
    {
        var ys = new double[rings]; var rs = new double[rings];
        for (int j = 0; j < rings; j++)
        {
            double a = Math.PI * (j + 0.5) / rings;
            ys[j] = -radius * Math.Cos(a);
            rs[j] = radius * Math.Sin(a);
        }
        return Loft(centre, ys, rs, Round(centre.q, radius, stations, 0.12), sides);
    }

    /// <summary>
    /// A crystal: a six-sided spike that turns as you move through q, leaning any way. It grows out of the ground
    /// in the middle of its q range and sinks back in towards the ends.
    /// </summary>
    public static Mesh4 Crystal(Vec4 at, double height, double radius, double qHalf, double twist = 1.2,
                                double leanX = 0, double leanZ = 0, double leanQ = 0)
    {
        return Loft(at, new[] { 0, 0.22 * height, 0.7 * height, height }, new[] { 0.7 * radius, radius, 0.75 * radius, 0.03 },
                    Round(at.q, qHalf, 7, 0.1, twist), 6, leanX, leanZ, leanQ);
    }

    /// <summary>A rough boulder: seven lumpy sides, a different lump at every corner, turning slowly through q.</summary>
    public static Mesh4 Rock(Vec4 at, double size, int seed)
    {
        var rnd = new Random(seed);
        const int sides = 7;
        var jitter = new double[4, sides];
        for (int j = 0; j < 4; j++) for (int k = 0; k < sides; k++) jitter[j, k] = 0.7 + 0.5 * rnd.NextDouble();
        return Loft(at, new[] { 0, 0.35 * size, 0.7 * size, 0.95 * size }, new[] { 0.85 * size, size, 0.75 * size, 0.3 * size },
                    Round(at.q, size * 1.1, 6, 0.2, 0.9, true), sides, 0, 0, 0, jitter);
    }

    /// <summary>A trunk or post: a tapering cylinder, round in q too (it is as thick in q as in x and z).</summary>
    public static Mesh4 Trunk(Vec4 at, double height, double radius, double leanX = 0, double leanQ = 0)
    {
        return Loft(at, new[] { 0, height }, new[] { radius * 1.25, radius * 0.8 },
                    Round(at.q, radius * 1.1, 5, 0.35, 0, false), 7, leanX, 0, leanQ);
    }

    /// <summary>A pine tree's crown: three tiers of cones, smaller towards the top, starting 'from' above 'at'.</summary>
    public static Mesh4 PineCrown(Vec4 at, double from, double height, double width)
    {
        double h = height;
        var ys = new[] { 0, 0.36 * h, 0.38 * h, 0.66 * h, 0.68 * h, h };
        var rs = new[] { width, 0.42 * width, 0.78 * width, 0.3 * width, 0.55 * width, 0.03 };
        return Loft(new Vec4(at.x, at.y + from, at.z, at.q), ys, rs, Round(at.q, width, 6, 0.12, 0.5, false), 8);
    }

    /// <summary>A mushroom's cap: a dome, round in q, standing 'from' above 'at'.</summary>
    public static Mesh4 Cap(Vec4 at, double from, double radius)
    {
        var ys = new[] { 0, 0.05 * radius, 0.45 * radius, 0.8 * radius };
        var rs = new[] { 0.35 * radius, radius, 0.8 * radius, 0.3 * radius };
        return Loft(new Vec4(at.x, at.y + from, at.z, at.q), ys, rs, Round(at.q, radius, 6, 0.15, 0, true), 9);
    }

    // ------------------------------------------------------------------ built things (a 3D object and its flat twin)

    /// <summary>
    /// A table: a top that is a slab in x, z and q, four legs under its corners in the 3D view (they run through the
    /// whole of its q range), and two more legs at either end of q, standing on its middle, for the side view.
    /// </summary>
    public static Mesh4 Table(Vec4 at, double half, double height, double qHalf, double twinHalf = 0.3)
    {
        double x = at.x, y = at.y, z = at.z, q = at.q, leg = 0.09, inset = half - 0.15, top = 0.14;
        var parts = new System.Collections.Generic.List<Mesh4>
        {
            Block(x - half, x + half, y + height - top, y + height, z - half, z + half, q - qHalf, q + qHalf)
        };
        foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
                parts.Add(Block(x + sx * inset - leg, x + sx * inset + leg, y, y + height - top, z + sz * inset - leg, z + sz * inset + leg, q - qHalf, q + qHalf));
        double qIn = qHalf - 0.15;
        foreach (int sq in new[] { -1, 1 })
            parts.Add(Block(x - twinHalf, x + twinHalf, y, y + height - top, z - twinHalf, z + twinHalf, q + sq * qIn - leg, q + sq * qIn + leg));
        return Mesh4.Combine(parts.ToArray());
    }

    /// <summary>
    /// A chair facing along z (backZ = +1: its back is on the +z side), with its flat twin's back on the q side given
    /// by backQ, and the twin's legs at either end of its q range.
    /// </summary>
    public static Mesh4 Chair(Vec4 at, int backZ, int backQ, double half = 0.42, double seat = 0.85, double back = 1.0, double twinHalf = 0.28)
    {
        double x = at.x, y = at.y, z = at.z, q = at.q, leg = 0.07, inset = half - 0.06, t = 0.1;
        var parts = new System.Collections.Generic.List<Mesh4>
        {
            Block(x - half, x + half, y + seat - t, y + seat, z - half, z + half, q - half, q + half),
            // the back, in 3D
            Block(x - half, x + half, y + seat, y + seat + back, z + backZ * inset - leg, z + backZ * inset + leg, q - half, q + half),
            // the twin's back, in q
            Block(x - twinHalf, x + twinHalf, y + seat, y + seat + back, z - twinHalf, z + twinHalf, q + backQ * inset - leg, q + backQ * inset + leg),
        };
        foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
                parts.Add(Block(x + sx * inset - leg, x + sx * inset + leg, y, y + seat - t, z + sz * inset - leg, z + sz * inset + leg, q - half, q + half));
        foreach (int sq in new[] { -1, 1 })
            parts.Add(Block(x - twinHalf, x + twinHalf, y, y + seat - t, z - twinHalf, z + twinHalf, q + sq * inset - leg, q + sq * inset + leg));
        return Mesh4.Combine(parts.ToArray());
    }

    /// <summary>
    /// A gateway over a path that runs along z: two posts at x = ±span in the 3D view, two more at q = ±span on the
    /// path's middle for the side view, and a lintel over all four. Walk under it to see the side view's arch.
    /// </summary>
    public static Mesh4 Arch(Vec4 at, double span, double height, double post = 0.3)
    {
        double x = at.x, y = at.y, z = at.z, q = at.q, depth = 0.45, beam = 0.55;
        return Mesh4.Combine(
            Block(x - span - post, x - span + post, y, y + height, z - post, z + post, q - span - post, q + span + post),
            Block(x + span - post, x + span + post, y, y + height, z - post, z + post, q - span - post, q + span + post),
            Block(x - post, x + post, y, y + height, z - post, z + post, q - span - post, q - span + post),
            Block(x - post, x + post, y, y + height, z - post, z + post, q + span - post, q + span + post),
            Block(x - span - 0.6, x + span + 0.6, y + height, y + height + beam, z - depth, z + depth, q - span - 0.6, q + span + 0.6));
    }

    /// <summary>The parts of a 4D person, each its own colour.</summary>
    public struct Person
    {
        public Mesh4 legs, body, head, hat; // hat is null unless asked for
    }

    /// <summary>
    /// A 4D person, 'size' tall-ish units (1 is about 2 units tall). In the 3D view: two legs, two arms (one waving),
    /// a body and a head. Standing in their middle, the side view shows their flat twin: two more legs and arms, out
    /// along q. In 4D that is one person with four legs and four arms, set out like a plus sign. 'spread' widens the
    /// stance (a giant you can walk between).
    /// </summary>
    public static Person MakePerson(Vec4 at, double size, double spread = 1, bool wave = true, bool hat = false)
    {
        double s = size, x = at.x, y = at.y, z = at.z, q = at.q;
        double legR = 0.13 * s, legH = 0.9 * s, legOff = 0.17 * s * spread, bodyQ = 0.28 * s;
        var legs = new System.Collections.Generic.List<Mesh4>();
        foreach (int side in new[] { -1, 1 })
        {
            // 3D legs, through the body's q range
            legs.Add(Loft(new Vec4(x + side * legOff, y, z, q), new[] { 0, legH }, new[] { legR * 0.85, legR },
                          Round(q, bodyQ * 0.9, 5, 0.4, 0, false), 7));
            // the twin's legs, out in q
            legs.Add(Loft(new Vec4(x, y, z, q + side * legOff), new[] { 0, legH }, new[] { legR * 0.85, legR },
                          Round(q + side * legOff, legR, 4, 0.5, 0, false), 7));
        }

        double bodyY = y + legH * 0.92, bodyH = 0.75 * s;
        var body = new System.Collections.Generic.List<Mesh4>
        {
            Loft(new Vec4(x, bodyY, z, q), new[] { 0, 0.45 * bodyH, bodyH }, new[] { 0.24 * s * spread, 0.27 * s, 0.25 * s },
                 Round(q, bodyQ * Math.Max(1, spread * 0.8), 6, 0.35, 0, false), 8)
        };
        double armR = 0.075 * s, armOff = 0.33 * s, shoulder = bodyY + bodyH * 0.92, armL = 0.62 * s;
        foreach (int side in new[] { -1, 1 })
        {
            bool up = wave && side == 1;
            // 3D arms hang from the shoulders, the waving one goes up and out
            double lean = up ? 0.75 : -0.25;
            double from = up ? shoulder - 0.1 * s : shoulder - armL;
            body.Add(Loft(new Vec4(x + side * (up ? armOff : armOff + 0.15 * s), from, z, q), new[] { 0, armL }, new[] { armR, armR * 0.9 },
                          Round(q, armR * 1.4, 4, 0.5, 0, false), 6, up ? lean : -side * 0.25));
            // the twin's arms, out in q, hanging the same way
            body.Add(Loft(new Vec4(x, shoulder - armL, z, q + side * (armOff + 0.15 * s)), new[] { 0, armL }, new[] { armR, armR * 0.9 },
                          Round(q + side * (armOff + 0.15 * s), armR, 4, 0.5, 0, false), 6, 0, 0, -side * 0.25));
        }

        double headR = 0.2 * s, headY = bodyY + bodyH + headR * 0.85;
        var person = new Person
        {
            legs = Mesh4.Combine(legs.ToArray()),
            body = Mesh4.Combine(body.ToArray()),
            head = Ball(new Vec4(x, headY, z, q), headR, 8, 5, 6),
        };
        if (hat) person.hat = Crystal(new Vec4(x, headY + headR * 0.6, z, q), 0.55 * s, 0.17 * s, headR * 0.9, 0.6);
        return person;
    }
}
