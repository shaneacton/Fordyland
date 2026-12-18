using System;

/// <summary>The 4D solids the game is made of.</summary>
public static class Shapes4
{
    /// <summary>A 4D box centred on the origin.</summary>
    public static Mesh4 Box(double xWid, double yWid, double zWid, double qWid)
    {
        var b = new Mesh4.Builder();
        for (int i = 0; i < 16; i++) // bit d of i: which side in dimension d
        {
            b.AddVertex(new Vec4(Side(i, 0) * xWid, Side(i, 1) * yWid, Side(i, 2) * zWid, Side(i, 3) * qWid));
        }
        for (int dim = 0; dim < 4; dim++)
        {
            for (int side = 0; side < 2; side++) // the cell at one end of one dimension
            {
                var corners = new int[8];
                int n = 0;
                for (int i = 0; i < 16; i++) if (((i >> dim) & 1) == side) corners[n++] = i;
                b.AddCube(corners);
            }
        }
        return b.Build();
    }

    static double Side(int corner, int dim) { return ((corner >> dim) & 1) - 0.5; }

    /// <summary>
    /// A round platform (flat bottom and top, with their own radii, upright along y) swept in a straight line from
    /// 'from' to 'to', which must differ in q. At each q in between it is a platform; before and after, nothing.
    /// </summary>
    public static Mesh4 SweptPlatform(Vec4 from, Vec4 to, double height, double bottomRadius, double topRadius, int sides)
    {
        if (from.q == to.q) throw new Exception("a swept platform must move in q");
        var b = new Mesh4.Builder();
        var v = new int[2, 2, sides + 1]; // end, level (bottom, top), corner; the last corner is the centre
        for (int end = 0; end < 2; end++)
        {
            for (int level = 0; level < 2; level++)
            {
                double radius = level == 0 ? bottomRadius : topRadius;
                Vec4 centre = (end == 0 ? from : to) + new Vec4(0, level * height, 0, 0);
                for (int k = 0; k < sides; k++)
                {
                    double angle = 2 * Math.PI * k / sides;
                    v[end, level, k] = b.AddVertex(centre + new Vec4(Math.Cos(angle) * radius, 0, Math.Sin(angle) * radius, 0));
                }
                v[end, level, sides] = b.AddVertex(centre);
            }
        }
        for (int k = 0; k < sides; k++)
        {
            int next = (k + 1) % sides;
            b.AddCube(new[]
            {
                v[0, 0, k], v[0, 0, next], v[0, 1, k], v[0, 1, next],
                v[1, 0, k], v[1, 0, next], v[1, 1, k], v[1, 1, next]
            });
            for (int i = 0; i < 2; i++)
            {
                // the bottom and the top, swept along q
                b.AddPrism(v[0, i, sides], v[0, i, k], v[0, i, next], v[1, i, sides], v[1, i, k], v[1, i, next]);
                // the whole platform at each end
                b.AddPrism(v[i, 0, sides], v[i, 0, k], v[i, 0, next], v[i, 1, sides], v[i, 1, k], v[i, 1, next]);
            }
        }
        return b.Build();
    }
}
