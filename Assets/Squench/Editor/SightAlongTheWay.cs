using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary>
/// The other half of the owner's word on the side view: standing on the way, there is something to jump in sight. For
/// every level, along its camera route: a wall, a step, or a gap with its far side showing, within 'view' of q on either
/// side. Lists the places without one. A few are fine: in mid-ride, in mid-fall, inside a ghost door, or next to a walker.
/// FlatStretches.Check logs it.
/// </summary>
public static class SightAlongTheWay
{
    const double dq = 0.1, view = 3.6; // the side view shows about 3.7 of q to each side of you
    const int half = 60;               // looked at to each side, in steps of dq

    public static string Report()
    {
        var sb = new StringBuilder();
        foreach (Levels.Level level in Levels.all)
        {
            var solids = new List<Mesh4>();
            foreach (Levels.Piece p in level.pieces)
                if (p.solid && !p.decoration && p.kind != "ghost-wall" && p.kind != "squeeze-wall") solids.Add(p.shape());

            var places = new List<float[]> { new[] { level.start.x, level.start.z, level.start.q, level.start.y } };
            CameraRoutes.Point[] r = CameraRoutes.Route(level);
            if (level.climb != null)
            {
                // a climb passes over the same x and z at many heights, so it lists its places with theirs (Levels.Climb.way)
                foreach (Vector4 w in level.climb.way) places.Add(new[] { w.x, w.z, w.q, w.y });
                r = new CameraRoutes.Point[0];
            }
            for (int i = 0; i + 1 < r.Length; i++)
            {
                float dx = r[i + 1].x - r[i].x, dz = r[i + 1].z - r[i].z, d = r[i + 1].q - r[i].q;
                int n = Math.Max(1, (int)(Math.Sqrt(dx * dx + dz * dz + d * d) / 0.5));
                for (int k = 0; k <= n; k++) places.Add(new[] { r[i].x + dx * k / n, r[i].z + dz * k / n, r[i].q + d * k / n, float.MaxValue });
            }

            var none = new List<string>();
            int on = 0;
            foreach (float[] at in places)
            {
                var pieces = new List<double[][]>();
                foreach (Mesh4 m in solids)
                {
                    double[][] a = FlatStretches.Across(m, at[0], at[1], at[2] - half * dq, 2 * half);
                    if (a != null) pieces.Add(a);
                }
                double ground = double.NaN;
                foreach (double[][] p in pieces)
                    if (p[1][half] < at[3] && !(p[1][half] <= ground)) ground = p[1][half];
                if (double.IsNaN(ground)) continue; // over a gap
                on++;
                if (!Sees(pieces, 1, ground) && !Sees(pieces, -1, ground))
                    none.Add(string.Format(CultureInfo.InvariantCulture, "x {0:0.0} z {1:0.0} q {2:0.0}", at[0], at[1], at[2]));
            }
            sb.AppendLine(level.name + ": something to jump in sight at " + (on - none.Count) + " of " + on + " places" +
                          (none.Count > 0 ? ". None at " + string.Join("; ", none.ToArray()) : ""));
        }
        return sb.ToString();
    }

    // is there a wall, a step up or down, or a gap with its far side in view, going 'dir' along q from the middle at height h
    static bool Sees(List<double[][]> pieces, int dir, double h)
    {
        bool gap = false;
        for (int k = 1; k <= (int)(view / dq); k++)
        {
            int j = half + dir * k;
            double ground = double.NaN;
            foreach (double[][] p in pieces)
            {
                double lo = p[0][j], hi = p[1][j];
                if (double.IsNaN(hi)) continue;
                if (hi > h + 0.4 && hi < h + 5 && lo < h + 1.5) return true;        // a wall or a step up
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
