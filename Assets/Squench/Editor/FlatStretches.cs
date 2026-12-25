using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// The owner's word: no long flat stretches in the side view, there is always a gap or something to jump over. This
/// measures it: in every level, at every x and z where there is ground, how far you could walk along q without a gap or
/// a step or wall of 'step' or more. Longer than Beds.longest is wrong. Decorations don't count as something to jump.
/// Without a window: Unity.exe -batchmode -nographics -projectPath . -executeMethod FlatStretches.Check -quit
/// </summary>
public static class FlatStretches
{
    const double step = 0.4, dq = 0.1, grid = 0.8;

    public static void Check()
    {
        string wrong = Report();
        UnityEngine.Debug.Log(wrong == "" ? "FLAT STRETCHES: none" : "FLAT STRETCHES:\n" + wrong);
        UnityEngine.Debug.Log("IN SIGHT:\n" + SightAlongTheWay.Report());
        string hanging = HangingOverGaps.Report();
        UnityEngine.Debug.Log(hanging == "" ? "HANGING OVER GAPS: none" : "HANGING OVER GAPS:\n" + hanging);
        if (wrong != "" || hanging != "") UnityEditor.EditorApplication.Exit(1);
    }

    /// <summary>The longest flat stretch of each level that has one that is too long; "" when none has.</summary>
    public static string Report(bool all = false)
    {
        var sb = new StringBuilder();
        foreach (Levels.Level level in Levels.all)
        {
            var solids = new List<Mesh4>();
            var walked = new HashSet<Mesh4>(); // the ghost doors and the spire are too tall to stand on: they only stand in the way
            foreach (Levels.Piece p in level.pieces)
            {
                if (!p.solid || p.decoration) continue;
                Mesh4 m = p.shape();
                solids.Add(m);
                if (p.kind != "ghost-wall" && p.kind != "spire") walked.Add(m);
            }
            double x0 = 1e9, x1 = -1e9, z0 = 1e9, z1 = -1e9, q0 = 1e9, q1 = -1e9;
            foreach (Mesh4 m in solids) foreach (Vec4 v in m.verts)
            {
                x0 = Math.Min(x0, v.x); x1 = Math.Max(x1, v.x); z0 = Math.Min(z0, v.z); z1 = Math.Max(z1, v.z);
                q0 = Math.Min(q0, v.q); q1 = Math.Max(q1, v.q);
            }
            int n = (int)Math.Ceiling((q1 - q0) / dq);
            double worst = 0; string where = "";
            for (double x = x0 + 0.13; x < x1; x += grid)
                for (double z = z0 + 0.13; z < z1; z += grid)
                {
                    var at = new List<double[][]>(); var ground = new List<double[][]>();
                    foreach (Mesh4 m in solids) { double[][] p = Across(m, x, z, q0, n); if (p == null) continue; at.Add(p); if (walked.Contains(m)) ground.Add(p); }
                    foreach (double[][] piece in ground)
                        for (int i = 0; i < n; i++)
                        {
                            if (double.IsNaN(piece[1][i]) || (i > 0 && !double.IsNaN(piece[1][i - 1]))) continue; // where this piece starts
                            double h = piece[1][i]; int j = i;
                            if (Blocked(at, i, h)) { while (j + 1 < n && !double.IsNaN(piece[1][j + 1]) && Blocked(at, j, piece[1][j])) j++; h = piece[1][j]; }
                            int from = j;
                            for (; j < n; j++)
                            {
                                double next = j + 1 < n ? Ground(at, j + 1, h) : double.NaN;
                                bool stop = double.IsNaN(next) || Blocked(at, j + 1, next);
                                if (!stop) { h = next; continue; }
                                double run = (j - from + 1) * dq;
                                if (run > worst) { worst = run; where = "x " + x.ToString("0.0") + ", z " + z.ToString("0.0") + ", q " + (q0 + from * dq).ToString("0.0") + " to " + (q0 + (j + 1) * dq).ToString("0.0") + ", height " + h.ToString("0.0"); }
                                // on past a wall that stands on this same piece
                                while (j + 1 < n && !double.IsNaN(piece[1][j + 1]) && Blocked(at, j + 1, piece[1][j + 1])) j++;
                                if (j + 1 >= n || double.IsNaN(piece[1][j + 1])) break;
                                from = j + 1; h = piece[1][j + 1];
                            }
                        }
                }
            if (all || worst > Beds.longest + 0.15) sb.AppendLine(level.name + ": " + worst.ToString("0.0") + " flat at " + where);
        }
        return sb.ToString();
    }

    // the ground that goes on from height h: a top that is less than a step away
    static double Ground(List<double[][]> at, int i, double h)
    {
        double best = double.NaN;
        foreach (double[][] p in at)
            if (!double.IsNaN(p[1][i]) && Math.Abs(p[1][i] - h) < step && (double.IsNaN(best) || p[1][i] > best)) best = p[1][i];
        return best;
    }

    static bool Blocked(List<double[][]> at, int i, double h)
    {
        foreach (double[][] p in at) if (!double.IsNaN(p[1][i]) && p[0][i] < h + 0.3 && p[1][i] > h + step) return true;
        return false;
    }

    static readonly Slicer slicer = new Slicer();
    static readonly Slice slice = new Slice();

    // a piece's lowest and highest point at every q, at this x and z; null where it is not
    public static double[][] Across(Mesh4 m, double x, double z, double q0, int n)
    {
        slicer.SliceXZ(m, (float)x, (float)z, slice);
        if (slice.IsEmpty) return null;
        var lo = new double[n]; var hi = new double[n];
        for (int i = 0; i < n; i++) lo[i] = hi[i] = double.NaN;
        for (int t = 0; t < slice.triangles.Count; t += 3)
            for (int e = 0; e < 3; e++)
            {
                UnityEngine.Vector3 a = slice.points[slice.triangles[t + e]], b = slice.points[slice.triangles[t + (e + 1) % 3]];
                if (a.x > b.x) { UnityEngine.Vector3 s = a; a = b; b = s; }
                for (int i = Math.Max(0, (int)Math.Ceiling((a.x - q0) / dq - 0.5)); i < n; i++)
                {
                    double q = q0 + (i + 0.5) * dq;
                    if (q > b.x) break;
                    double y = b.x - a.x < 1e-6 ? a.y : a.y + (b.y - a.y) * (q - a.x) / (b.x - a.x);
                    if (double.IsNaN(lo[i]) || y < lo[i]) lo[i] = y;
                    if (double.IsNaN(hi[i]) || y > hi[i]) hi[i] = y;
                }
            }
        return new[] { lo, hi };
    }
}
