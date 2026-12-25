using System;
using System.Collections.Generic;
using Color = UnityEngine.Color;

/// <summary>
/// The ground of a level along q. The owner's word: no long flat stretches in the side view, there is always a gap or
/// something to jump over. So ground is laid as beds: stretches along q, each with its own top, with gaps, steps and
/// low walls between them. The side view shows 4.2 of q to each side of you, in any window (SceneRenderer.camera2Sees), so nothing flat may be longer than 'longest'
/// (Assets/Squench/Editor/FlatStretches.cs measures every level).
/// </summary>
public static class Beds
{
    public const double longest = 6.6;
    public static readonly Color rock = new Color(0.8f, 0.68f, 0.62f); // every low wall is this rock, as in Bounce meadow

    /// <summary>One stretch of ground from q0 to q1, its top at height 'top'.</summary>
    public struct Bed
    {
        public double q0, q1, top;
        public Bed(double q0, double q1, double top) { this.q0 = q0; this.q1 = q1; this.top = top; }
    }

    /// <summary>Beds from numbers, three each: from q, to q, top.</summary>
    public static Bed[] Of(params double[] n)
    {
        var beds = new Bed[n.Length / 3];
        for (int i = 0; i < beds.Length; i++) beds[i] = new Bed(n[3 * i], n[3 * i + 1], n[3 * i + 2]);
        return beds;
    }

    /// <summary>
    /// A decoration that stands on these beds: made once for each, from the part of its stations over it ('make' gets
    /// the bed too, for its top), so nothing hangs over a gap. Stations that miss a bed give nothing there.
    /// </summary>
    public static Mesh4 Cut(Bed[] beds, Decor4.Station[] st, Func<Bed, Decor4.Station[], Mesh4> make)
    {
        var parts = new List<Mesh4>();
        double lo = st[0].q, hi = st[st.Length - 1].q;
        foreach (Bed b in beds)
        {
            double q0 = Math.Max(lo, b.q0), q1 = Math.Min(hi, b.q1);
            if (q1 - q0 > 0.05) parts.Add(make(b, Decor4.Within(st, q0, q1)));
        }
        return Mesh4.Combine(parts.ToArray());
    }

    /// <summary>A low wall across a round island at (x, z), 'height' over its top, there from q0 to q1. Jump over it
    /// in the side view. If the island drifts, 'drift' is how far it moves in x, y, z for each step in q, and (x, top, z)
    /// is where it is at q0.</summary>
    public static Levels.Piece Wall(string name, double x, double z, double radius, double q0, double q1, double top,
                                    double height, int sides, UnityEngine.Vector3 drift = default(UnityEngine.Vector3))
    {
        double dq = q1 - q0;
        Vec4 from = new Vec4(x, top - 0.2, z, q0), to = new Vec4(x + drift.x * dq, top - 0.2 + drift.y * dq, z + drift.z * dq, q1);
        return new Levels.Piece { name = name, kind = "wall", look = "farisle", color = rock, drift = drift,
            shape = () => Shapes4.SweptPlatform(from, to, height + 0.2, radius, radius, sides) };
    }
}
