using System;
using System.Collections.Generic;

/// <summary>
/// A solid 4D shape, held as its closed 3D boundary: tetrahedra that share vertices by index.
/// Every triangle belongs to exactly two tetrahedra, and every tetrahedron (a,b,c,d) is ordered so that
/// Vec4.Cross(b-a, c-a, d-a) points out of the shape. Slicer relies on both, so its slices come out closed
/// and the right way round without comparing any computed point.
/// </summary>
public class Mesh4
{
    const int MaxVertices = 1 << 21; // three indices are packed into one long

    public readonly Vec4[] verts;
    public readonly int[] tets;       // four indices per tetrahedron
    public readonly Vec4[] normals;   // outward, one per tetrahedron (not unit length)

    public int TetCount { get { return tets.Length / 4; } }

    Mesh4(Vec4[] verts, int[] tets)
    {
        this.verts = verts;
        this.tets = tets;
        OrientTets();
        normals = new Vec4[TetCount];
        for (int t = 0; t < TetCount; t++) normals[t] = TetNormal(t);
    }

    // ------------------------------------------------------------------ what a slice at q has to look at
    // Between two neighbouring q's where vertices lie (a band), the same tetrahedra are cut wherever the slice is taken. Each
    // band's list is made the first time it is needed, so a slice looks at its own few tetrahedra instead of all of them.

    double[] bandEnds;     // the q's where vertices lie, in order
    int[][] bandTets;      // the tetrahedra that reach across band i, from bandEnds[i] (not in it) to bandEnds[i + 1] (in it)
    bool[] bandStill;      // whether the slice is the same everywhere in band i
    static readonly int[] none = new int[0];

    /// <summary>The band q lies in; -1 when the shape is not there at q.</summary>
    public int BandAt(double q)
    {
        if (bandEnds == null)
        {
            var ends = new double[verts.Length];
            for (int i = 0; i < ends.Length; i++) ends[i] = verts[i].q;
            Array.Sort(ends);
            int n = 0;
            for (int i = 0; i < ends.Length; i++) if (n == 0 || ends[i] != ends[n - 1]) ends[n++] = ends[i];
            Array.Resize(ref ends, n);
            bandTets = new int[Math.Max(0, n - 1)][];
            bandStill = new bool[Math.Max(0, n - 1)];
            bandEnds = ends;
        }
        int last = bandEnds.Length - 1;
        if (last < 1 || !(q > bandEnds[0]) || q > bandEnds[last]) return -1;
        int lo = 0, hi = last; // bandEnds[lo] < q <= bandEnds[hi]
        while (hi - lo > 1) { int mid = (lo + hi) / 2; if (bandEnds[mid] < q) lo = mid; else hi = mid; }
        return lo;
    }

    /// <summary>The tetrahedra that a slice in this band cuts, in their order.</summary>
    public int[] BandTets(int band)
    {
        if (band < 0) return none;
        if (bandTets[band] == null)
        {
            var list = new List<int>();
            double from = bandEnds[band], to = bandEnds[band + 1];
            bool still = true;
            for (int t = 0; t < TetCount; t++)
            {
                double a = verts[tets[4 * t]].q, b = verts[tets[4 * t + 1]].q, c = verts[tets[4 * t + 2]].q, d = verts[tets[4 * t + 3]].q;
                if (Math.Min(Math.Min(a, b), Math.Min(c, d)) > from || Math.Max(Math.Max(a, b), Math.Max(c, d)) < to) continue;
                list.Add(t);
                // a boundary that does not lean in q stays where it is as q changes
                Vec4 m = normals[t];
                if (Math.Abs(m.q) > 1e-9 * (Math.Abs(m.x) + Math.Abs(m.y) + Math.Abs(m.z))) still = false;
            }
            bandStill[band] = still;
            bandTets[band] = list.ToArray();
        }
        return bandTets[band];
    }

    /// <summary>Whether the slice looks the same at every q in this band, so that it need not be cut again in it.</summary>
    public bool BandIsStill(int band)
    {
        if (band < 0) return true;
        BandTets(band);
        return bandStill[band];
    }

    // How a slice in band i is put together, once it has been cut there (Slicer.SliceQ): the edge each point lies on, two vertices
    // each, and its triangles. In one band only the points move, so the next slice in it takes no cutting at all.
    internal class BandCut { public int[] edges, triangles; public UnityEngine.Vector3[] normals; }
    BandCut[] bandCuts;

    internal BandCut CutOf(int band) { return bandCuts == null ? null : bandCuts[band]; }

    internal void KeepCut(int band, BandCut cut)
    {
        if (bandCuts == null) bandCuts = new BandCut[bandTets.Length];
        bandCuts[band] = cut;
    }

    double[] box; // x0, x1, z0, z1

    /// <summary>Whether a line upright through (x, z) can meet the shape at all.</summary>
    public bool MayMeet(double x, double z)
    {
        if (box == null)
        {
            var b = new[] { double.MaxValue, double.MinValue, double.MaxValue, double.MinValue };
            foreach (Vec4 v in verts)
            {
                b[0] = Math.Min(b[0], v.x); b[1] = Math.Max(b[1], v.x);
                b[2] = Math.Min(b[2], v.z); b[3] = Math.Max(b[3], v.z);
            }
            box = b;
        }
        return x >= box[0] && x <= box[1] && z >= box[2] && z <= box[3];
    }

    Vec4 TetNormal(int t)
    {
        Vec4 a = verts[tets[4 * t]];
        return Vec4.Cross(verts[tets[4 * t + 1]] - a, verts[tets[4 * t + 2]] - a, verts[tets[4 * t + 3]] - a);
    }

    /// <summary>The same shape with every vertex moved.</summary>
    public Mesh4 Transformed(Func<Vec4, Vec4> move)
    {
        var moved = new Vec4[verts.Length];
        for (int i = 0; i < moved.Length; i++) moved[i] = move(verts[i]);
        return new Mesh4(moved, (int[])tets.Clone());
    }

    /// <summary>One shape made of several (they may overlap or lie apart): their boundaries side by side.</summary>
    public static Mesh4 Combine(params Mesh4[] parts)
    {
        var verts = new List<Vec4>();
        var tets = new List<int>();
        foreach (Mesh4 part in parts)
        {
            int offset = verts.Count;
            verts.AddRange(part.verts);
            foreach (int v in part.tets) tets.Add(v + offset);
        }
        if (verts.Count > MaxVertices) throw new Exception("too many vertices in a 4D shape");
        return new Mesh4(verts.ToArray(), tets.ToArray());
    }

    /// <summary>
    /// The separate pieces this shape is made of (tetrahedra joined by shared vertices), each its own shape. A shape
    /// in one piece comes back as itself. Used to give every part of a solid decoration its own (convex) collider.
    /// </summary>
    public Mesh4[] Parts()
    {
        var root = new int[verts.Length];
        for (int i = 0; i < root.Length; i++) root[i] = i;
        Func<int, int> find = null;
        find = v => { while (root[v] != v) { root[v] = root[root[v]]; v = root[v]; } return v; };
        for (int t = 0; t < TetCount; t++)
            for (int k = 1; k < 4; k++)
            {
                int a = find(tets[4 * t]), b = find(tets[4 * t + k]);
                if (a != b) root[b] = a;
            }
        var groups = new Dictionary<int, List<int>>(); // by root vertex index (an index, not a position)
        var order = new List<int>();
        for (int t = 0; t < TetCount; t++)
        {
            int r = find(tets[4 * t]);
            List<int> g;
            if (!groups.TryGetValue(r, out g)) { g = new List<int>(); groups[r] = g; order.Add(r); }
            g.Add(t);
        }
        if (order.Count == 1) return new[] { this };
        var parts = new Mesh4[order.Count];
        var map = new int[verts.Length];
        for (int p = 0; p < order.Count; p++)
        {
            for (int i = 0; i < map.Length; i++) map[i] = -1;
            var pv = new List<Vec4>();
            var pt = new List<int>();
            foreach (int t in groups[order[p]])
                for (int k = 0; k < 4; k++)
                {
                    int v = tets[4 * t + k];
                    if (map[v] < 0) { map[v] = pv.Count; pv.Add(verts[v]); }
                    pt.Add(map[v]);
                }
            parts[p] = new Mesh4(pv.ToArray(), pt.ToArray());
        }
        return parts;
    }

    /// <summary>4D volume.</summary>
    public double Volume()
    {
        double sum = 0;
        for (int t = 0; t < TetCount; t++) sum += Vec4.Dot(verts[tets[4 * t]], normals[t]);
        return sum / 24;
    }

    /// <summary>One key for three vertex indices, whatever their order.</summary>
    public static long FaceKey(int a, int b, int c)
    {
        int swap;
        if (a > b) { swap = a; a = b; b = swap; }
        if (b > c) { swap = b; b = c; c = swap; }
        if (a > b) { swap = a; a = b; b = swap; }
        return ((long)a << 42) | ((long)b << 21) | (long)c;
    }

    static bool IsOddOrder(int a, int b, int c) { return (a > b) ^ (b > c) ^ (a > c); }

    struct FaceUse { public int tetA, tetB, count; public bool oddA, oddB; }

    /// <summary>
    /// Checks that the boundary is closed, then makes neighbouring tetrahedra agree on which side is out.
    /// This goes from neighbour to neighbour by index; only the final inside/outside choice uses the volume.
    /// </summary>
    void OrientTets()
    {
        var faces = new Dictionary<long, FaceUse>();
        for (int t = 0; t < TetCount; t++)
        {
            for (int skip = 0; skip < 4; skip++)
            {
                int a, b, c; bool odd;
                Face(t, skip, out a, out b, out c, out odd);
                if (a == b || b == c || a == c) throw new Exception("tetrahedron " + t + " uses a vertex twice");
                long key = FaceKey(a, b, c);
                FaceUse use;
                faces.TryGetValue(key, out use);
                if (use.count == 0) { use.tetA = t; use.oddA = odd; }
                else if (use.count == 1) { use.tetB = t; use.oddB = odd; }
                use.count++;
                faces[key] = use;
            }
        }
        foreach (FaceUse use in faces.Values)
        {
            if (use.count != 2)
                throw new Exception("not a closed 4D shape: a triangle of tetrahedron " + use.tetA + " is used " + use.count + " times, not twice");
        }

        var done = new bool[TetCount];
        var flip = new bool[TetCount];
        var part = new List<int>();
        for (int seed = 0; seed < TetCount; seed++)
        {
            if (done[seed]) continue;
            part.Clear();
            part.Add(seed);
            done[seed] = true;
            for (int i = 0; i < part.Count; i++)
            {
                int t = part[i];
                for (int skip = 0; skip < 4; skip++)
                {
                    int a, b, c; bool odd;
                    Face(t, skip, out a, out b, out c, out odd);
                    FaceUse use = faces[FaceKey(a, b, c)];
                    int other = use.tetA == t ? use.tetB : use.tetA;
                    // neighbours must run around their shared triangle in opposite directions
                    bool otherFlip = flip[t] ^ (use.oddA == use.oddB);
                    if (!done[other])
                    {
                        done[other] = true;
                        flip[other] = otherFlip;
                        part.Add(other);
                    }
                    else if (flip[other] != otherFlip) throw new Exception("4D shape has no consistent outside");
                }
            }
            double volume = 0;
            foreach (int t in part) volume += (flip[t] ? -1 : 1) * Vec4.Dot(verts[tets[4 * t]], TetNormal(t));
            bool inward = volume < 0;
            foreach (int t in part)
            {
                if (flip[t] == inward) continue;
                int swap = tets[4 * t + 2];
                tets[4 * t + 2] = tets[4 * t + 3];
                tets[4 * t + 3] = swap;
            }
        }
    }

    // The triangle opposite corner 'skip', and whether it runs against the order of its indices.
    void Face(int t, int skip, out int a, out int b, out int c, out bool odd)
    {
        a = tets[4 * t + (skip == 0 ? 1 : 0)];
        b = tets[4 * t + (skip <= 1 ? 2 : 1)];
        c = tets[4 * t + (skip <= 2 ? 3 : 2)];
        odd = IsOddOrder(a, b, c) ^ (skip % 2 == 1);
    }

    /// <summary>Collects vertices and convex 3D cells, and cuts the cells into tetrahedra.</summary>
    public class Builder
    {
        readonly List<Vec4> verts = new List<Vec4>();
        readonly List<int> tets = new List<int>();

        public int AddVertex(Vec4 v)
        {
            if (verts.Count == MaxVertices) throw new Exception("too many vertices in a 4D shape");
            verts.Add(v);
            return verts.Count - 1;
        }

        /// <summary>
        /// Adds a convex cell given its faces, each a list of vertices in order around it.
        /// Every face is split by diagonals from its lowest vertex, so two cells always agree on the face they share.
        /// </summary>
        public void AddCell(params int[][] faces)
        {
            int apex = int.MaxValue;
            foreach (int[] face in faces) apex = Math.Min(apex, Lowest(face));
            foreach (int[] face in faces)
            {
                if (Array.IndexOf(face, apex) >= 0) continue;
                int n = face.Length, first = Array.IndexOf(face, Lowest(face));
                for (int i = 1; i + 1 < n; i++)
                {
                    tets.Add(apex);
                    tets.Add(face[first]);
                    tets.Add(face[(first + i) % n]);
                    tets.Add(face[(first + i + 1) % n]);
                }
            }
        }

        static int Lowest(int[] face)
        {
            int lowest = int.MaxValue;
            foreach (int v in face) lowest = Math.Min(lowest, v);
            return lowest;
        }

        /// <summary>A cube-like cell: bit 0, 1 and 2 of a corner's place in c say which side it is on.</summary>
        public void AddCube(int[] c)
        {
            AddCell(
                new[] { c[0], c[2], c[6], c[4] }, new[] { c[1], c[3], c[7], c[5] },
                new[] { c[0], c[1], c[5], c[4] }, new[] { c[2], c[3], c[7], c[6] },
                new[] { c[0], c[1], c[3], c[2] }, new[] { c[4], c[5], c[7], c[6] });
        }

        /// <summary>A prism from triangle a,b,c to triangle d,e,f.</summary>
        public void AddPrism(int a, int b, int c, int d, int e, int f)
        {
            AddCell(new[] { a, b, c }, new[] { d, e, f },
                new[] { a, b, e, d }, new[] { b, c, f, e }, new[] { c, a, d, f });
        }

        public Mesh4 Build() { return new Mesh4(verts.ToArray(), tets.ToArray()); }
    }
}
