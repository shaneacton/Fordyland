using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// The other half of the owner's word on the side view: wherever you stand, there is something to jump in sight. For
/// every level, all over its ground (every 'step' in x and z, right up to the rims; on a climb, along its way and to both
/// sides of it) and at every q where there is ground there: a wall, a step, or a gap with its far side showing, within
/// 'view' of q on either side. Lists the stretches of q without one, and where.
/// FlatStretches.Check logs it.
/// </summary>
public static class SightAlongTheWay
{
    const double dq = 0.1, view = 4.1; // the side view shows 4.2 of q to each side of you, in any window (SceneRenderer)
    const int half = 60;               // looked at to each side, in steps of dq

    const double step = 0.5;

    public static string Report() { return Report(null); }

    public static string Report(string only)
    {
        var sb = new StringBuilder();
        foreach (Levels.Level level in Levels.all)
        {
            if (only != null && level.name != only) continue;
            var solids = new List<Mesh4>(); var tall = new List<Mesh4>();
            foreach (Levels.Piece p in level.pieces)
                if (p.solid && !p.decoration) (p.kind != "ghost-wall" && p.kind != "squeeze-wall" && p.kind != "spire" ? solids : tall).Add(p.shape());

            var ways = new List<float[]>(); // every x, z of the way, once
            if (level.climb != null)
            {
                // a climb goes round and up: the places of its way (Levels.Climb.way), and to both sides of each, near and far
                foreach (Vector4 w in level.climb.way)
                    foreach (float turn in new[] { 0f, -8f, 8f })
                        foreach (float reach in new[] { 1f, 0.87f, 1.13f })
                        {
                            Vector3 v = Quaternion.Euler(0, turn, 0) * new Vector3(w.x, 0, w.z) * reach;
                            if (!ways.Exists(o => Math.Abs(o[0] - v.x) + Math.Abs(o[1] - v.z) < 0.3f)) ways.Add(new[] { v.x, v.z });
                        }
            }
            else
            {
                double x0 = 1e9, x1 = -1e9, z0 = 1e9, z1 = -1e9;
                foreach (Mesh4 m in solids) foreach (Vec4 v in m.verts)
                {
                    x0 = Math.Min(x0, v.x); x1 = Math.Max(x1, v.x); z0 = Math.Min(z0, v.z); z1 = Math.Max(z1, v.z);
                }
                for (double x = x0 + 0.1; x < x1; x += step) for (double z = z0 + 0.1; z < z1; z += step) ways.Add(new[] { (float)x, (float)z });
            }

            double q0 = 1e9, q1 = -1e9;
            foreach (Mesh4 m in solids) foreach (Vec4 v in m.verts) { q0 = Math.Min(q0, v.q); q1 = Math.Max(q1, v.q); }
            int count = (int)Math.Ceiling((q1 - q0) / dq) + 2 * half; q0 -= half * dq;

            var none = new Dictionary<string, List<string>>(); // the stretch of q -> where
            int on = 0, bare = 0;
            foreach (float[] at in ways)
            {
                var pieces = new List<double[][]>(); var blocks = new List<double[][]>();
                foreach (Mesh4 m in solids) { double[][] a = FlatStretches.Across(m, at[0], at[1], q0, count); if (a != null) pieces.Add(a); }
                foreach (Mesh4 m in tall) { double[][] a = FlatStretches.Across(m, at[0], at[1], q0, count); if (a != null) blocks.Add(a); }
                var tops = new List<double[][]>(pieces); // each piece's own top, where nothing lies on it
                foreach (Levels.Piece p in level.pieces) // a bounce cap is something to jump onto, not to stand on
                    if (p.spring > 0)
                    {
                        double[][] a = FlatStretches.Across(p.shape(), at[0] - p.position.x, at[1] - p.position.z, q0 - p.position.q, count);
                        if (a == null) continue;
                        for (int i = 0; i < count; i++) { a[0][i] += p.position.y; a[1][i] += p.position.y; }
                        pieces.Add(a);
                    }
                foreach (double[][] own in tops)
                {
                    int from = -1;
                    for (int i = half; i <= count - half; i++)
                    {
                        double ground = i < count - half ? own[1][i] : double.NaN;
                        bool stand = !double.IsNaN(ground);
                        if (stand) foreach (double[][] p in pieces) if (p != own && p[0][i] < ground + 0.3 && p[1][i] > ground + 0.02) stand = false;
                        if (stand) foreach (double[][] p in blocks) if (p[0][i] < ground + 0.3 && p[1][i] > ground) stand = false;
                        if (stand && Post(blocks, i, 1, ground) && Post(blocks, i, -1, ground)) stand = false; // in a doorway you see its posts
                        bool blind = stand && !Sees(pieces, i, 1, ground) && !Sees(pieces, i, -1, ground);
                        if (stand) on++;
                        if (blind) { bare++; if (from < 0) from = i; }
                        else if (from >= 0)
                        {
                            string q = string.Format(CultureInfo.InvariantCulture, "q {0:0.0}..{1:0.0}", q0 + from * dq, q0 + i * dq);
                            if (!none.ContainsKey(q)) none[q] = new List<string>();
                            if (level.climb != null) none[q].Add(string.Format(CultureInfo.InvariantCulture, "angle {0:0} height {1:0.0} radius {2:0.0}",
                                (Math.Atan2(at[0], -at[1]) * 180 / Math.PI + 360) % 360, own[1][i - 1], Math.Sqrt(at[0] * at[0] + at[1] * at[1])));
                            else none[q].Add(string.Format(CultureInfo.InvariantCulture, "x {0:0.0} z {1:0.0}", at[0], at[1]));
                            from = -1;
                        }
                    }
                }
            }
            sb.AppendLine(level.name + ": something to jump in sight at " + (on - bare) + " of " + on + " places");
            foreach (KeyValuePair<string, List<string>> n in none)
                sb.AppendLine("    none at " + n.Key + ", " + n.Value[0] + (n.Value.Count > 1 ? " to " + n.Value[n.Value.Count - 1] + " (" + n.Value.Count + " spots)" : ""));
        }
        return sb.ToString();
    }

    // is there something too tall to jump within view, going 'dir' along q from column i at height h
    static bool Post(List<double[][]> blocks, int i, int dir, double h)
    {
        for (int k = 1; k <= (int)(view / dq); k++)
            foreach (double[][] p in blocks) if (p[0][i + dir * k] < h + 0.3 && p[1][i + dir * k] > h + 3) return true;
        return false;
    }

    // is there a wall, a step up or down, or a gap with its far side in view, going 'dir' along q from column i at height h
    static bool Sees(List<double[][]> pieces, int i, int dir, double h)
    {
        bool gap = false;
        for (int k = 1; k <= (int)(view / dq); k++)
        {
            int j = i + dir * k;
            double ground = double.NaN;
            foreach (double[][] p in pieces)
            {
                double lo = p[0][j], hi = p[1][j];
                if (double.IsNaN(hi)) continue;
                if (hi > h + 0.4 && hi < h + 5 && lo < h + 3) return true;          // a wall or a step up
                if (hi < h - 0.4 && hi > h - (gap ? 8 : 2.5)) return true;          // a step down, or lower ground over a gap
                if (Math.Abs(hi - h) <= 0.4 && !(hi <= ground)) ground = hi;
            }
            if (double.IsNaN(ground)) gap = true;
            else if (gap) return true;                                             // the far side of a gap
            else h = ground;
        }
        return false;
    }
}
