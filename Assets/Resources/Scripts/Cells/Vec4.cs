/// <summary>A point in 4D. Immutable, and never used as a key: points are identified by index, not by value.</summary>
public struct Vec4
{
    public readonly double x, y, z, q;

    public Vec4(double x, double y, double z, double q)
    {
        this.x = x; this.y = y; this.z = z; this.q = q;
    }

    public double this[int dim]
    {
        get { return dim == 0 ? x : dim == 1 ? y : dim == 2 ? z : q; }
    }

    public static Vec4 operator +(Vec4 a, Vec4 b) { return new Vec4(a.x + b.x, a.y + b.y, a.z + b.z, a.q + b.q); }
    public static Vec4 operator -(Vec4 a, Vec4 b) { return new Vec4(a.x - b.x, a.y - b.y, a.z - b.z, a.q - b.q); }
    public static Vec4 operator *(Vec4 a, double s) { return new Vec4(a.x * s, a.y * s, a.z * s, a.q * s); }

    public static double Dot(Vec4 a, Vec4 b) { return a.x * b.x + a.y * b.y + a.z * b.z + a.q * b.q; }

    /// <summary>The vector n with Dot(m, n) == det(m, u, v, w) for every m: perpendicular to all three.</summary>
    public static Vec4 Cross(Vec4 u, Vec4 v, Vec4 w)
    {
        return new Vec4(
             Det3(u.y, u.z, u.q, v.y, v.z, v.q, w.y, w.z, w.q),
            -Det3(u.x, u.z, u.q, v.x, v.z, v.q, w.x, w.z, w.q),
             Det3(u.x, u.y, u.q, v.x, v.y, v.q, w.x, w.y, w.q),
            -Det3(u.x, u.y, u.z, v.x, v.y, v.z, w.x, w.y, w.z));
    }

    static double Det3(double a, double b, double c, double d, double e, double f, double g, double h, double i)
    {
        return a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g);
    }

    public override string ToString() { return "Vec4(" + x + ", " + y + ", " + z + ", " + q + ")"; }
}
