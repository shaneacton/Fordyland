using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary>
/// Nothing hangs in the air over a gap: every decoration that stands on the ground anywhere has ground under it at every
/// q it is at (trees, posts, crystals, chairs, the garden's gateway). Lists each separate part of a decoration that
/// reaches out over a gap, or past the end of the ground, and how far. Things in the sky, with no ground under them at any q,
/// don't count. Cut a decoration at its bed's edge with Beds.Cut, or move it. FlatStretches.Check logs it.
/// </summary>
public static class HangingOverGaps
{
    const double dq = 0.1, reach = 7, slack = 0.12; // how far under a part its ground may be; how much may stick out

    public static string Report()
    {
        var sb = new StringBuilder();
        foreach (Levels.Level level in Levels.all)
        {
            var solids = new List<Mesh4>();
            foreach (Levels.Piece p in level.pieces) if (p.solid && !p.decoration) solids.Add(p.shape());
            foreach (Levels.Piece p in level.pieces)
            {
                if (!p.decoration || p.kind == "ivy" || p.kind == "root") continue; // leaves grow on the spire, roots hang under the ground
                foreach (Mesh4 part in p.shape().Parts())
                {
                    string over = Over(part, solids);
                    if (over != null) sb.AppendLine(level.name + ": " + p.name + over);
                }
            }
        }
        return sb.ToString();
    }

    static string Over(Mesh4 part, List<Mesh4> solids)
    {
        // where the middle of the part is, and its lowest point, at each q it has corners at
        var at = new SortedDictionary<double, double[]>(); // q -> x, z, how many, lowest
        foreach (Vec4 v in part.verts)
        {
            double q = Math.Round(v.q, 2); double[] a;
            if (!at.TryGetValue(q, out a)) at[q] = a = new[] { 0, 0, 0, 1e9 };
            a[0] += v.x; a[1] += v.z; a[2]++; a[3] = Math.Min(a[3], v.y);
        }
        var qs = new List<double>(at.Keys);
        double q0 = qs[0], q1 = qs[qs.Count - 1];
        int n = Math.Max(1, (int)Math.Round((q1 - q0) / dq)), under = 0; double first = double.NaN, last = 0, most = 0, run = 0;
        double[] middle = null;
        for (int i = 0; i < n; i++)
        {
            double q = q0 + (i + 0.5) * (q1 - q0) / n; int k = 0;
            while (k + 2 < qs.Count && qs[k + 1] < q) k++;
            double[] a = at[qs[k]], b = at[qs[Math.Min(k + 1, qs.Count - 1)]];
            double t = qs.Count > 1 ? (q - qs[k]) / (qs[k + 1] - qs[k]) : 0;
            double x = a[0] / a[2] + (b[0] / b[2] - a[0] / a[2]) * t, z = a[1] / a[2] + (b[1] / b[2] - a[1] / a[2]) * t, y = a[3] + (b[3] - a[3]) * t;
            if (i == n / 2) middle = new[] { x, z };
            bool ground = false;
            foreach (Mesh4 m in solids)
            {
                double[][] g = FlatStretches.Across(m, x + 0.013, z + 0.017, q - dq / 2, 1);
                if (g != null && !double.IsNaN(g[1][0]) && g[1][0] < y + 1.2 && g[1][0] > y - reach) { ground = true; break; }
            }
            if (ground) { under++; run = 0; continue; }
            run += (q1 - q0) / n; most = Math.Max(most, run);
            if (double.IsNaN(first)) first = q;
            last = q;
        }
        if (under == 0 || most < slack) return null;
        return string.Format(CultureInfo.InvariantCulture, " at x {0:0.0}, z {1:0.0}: there from q {2:0.0} to {3:0.0}, over nothing for {4:0.0} (between q {5:0.0} and {6:0.0})",
            middle[0], middle[1], q0, q1, most, first, last);
    }
}
