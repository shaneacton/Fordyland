using System.Collections.Generic;
using UnityEngine;

/// <summary>A closed 3D surface cut from a 4D shape. Triangles share points by index.</summary>
public class Slice
{
    public readonly List<Vector3> points = new List<Vector3>();
    public readonly List<int> triangles = new List<int>();       // three indices each, facing out
    public readonly List<Vector3> normals = new List<Vector3>(); // one per triangle, outward

    public bool IsEmpty { get { return triangles.Count == 0; } }

    internal void Clear() { points.Clear(); triangles.Clear(); normals.Clear(); }

    internal void AddTriangle(int a, int b, int c, Vector3 normal)
    {
        triangles.Add(a); triangles.Add(b); triangles.Add(c);
        normals.Add(normal);
    }
}

/// <summary>
/// Cuts 4D shapes. How the pieces of a slice join is decided only by which side of the cut each 4D vertex is on and
/// by vertex indices: a point of the slice is named by the 4D edge (or triangle) it lies on and computed once.
/// Rounding can move a point slightly, but never open a hole. Nothing here asks whether two computed points are the
/// same, and nothing should: no tolerances, no welding, no rounding.
/// Keep one Slicer and reuse it; it holds its working memory.
/// </summary>
public class Slicer
{
    public const float SideDepth = 0.5f; // how thick the side view's flat slice is made

    // Points where the shape's edges meet the first cut, named by edge.
    readonly Dictionary<long, int> cutIds = new Dictionary<long, int>();
    readonly List<Vec4> cutPoints = new List<Vec4>();

    // The polygon where one tetrahedron meets the cut: its points, and the 4D triangle each side lies on
    // (side i runs from point i to point i+1).
    readonly int[] polygon = new int[4];
    readonly long[] polygonSides = new long[4];

    // Side view: points where the 4D triangles meet both cuts, and which point follows which around the outline.
    readonly Dictionary<long, int> outlineIds = new Dictionary<long, int>();
    readonly List<Vector2> outline = new List<Vector2>();
    readonly List<int> next = new List<int>();
    readonly List<int> loop = new List<int>();
    readonly List<bool> used = new List<bool>();

    /// <summary>The 3D slice at q, in (x, y, z).</summary>
    public void SliceQ(Mesh4 mesh, double q, Slice result)
    {
        result.Clear();
        int band = mesh.BandAt(q);
        if (band < 0) return;
        Mesh4.BandCut known = mesh.CutOf(band);
        if (known != null)
        {
            for (int i = 0; i < known.edges.Length; i += 2)
            {
                Vec4 from = mesh.verts[known.edges[i]], to = mesh.verts[known.edges[i + 1]];
                Vec4 p = from + (to - from) * ((q - from.q) / (to.q - from.q));
                result.points.Add(new Vector3((float)p.x, (float)p.y, (float)p.z));
            }
            result.triangles.AddRange(known.triangles);
            result.normals.AddRange(known.normals);
            return;
        }
        cutIds.Clear();
        cutPoints.Clear();
        foreach (int t in mesh.BandTets(band))
        {
            int n = CutTet(mesh, t, 3, q);
            if (n == 0) continue;
            Vec4 n4 = mesh.normals[t];
            Vector3 normal = Direction(n4.x, n4.y, n4.z);
            // dropping q (the last dimension) mirrors the polygon, so it is taken backwards
            for (int i = 1; i + 1 < n; i++) result.AddTriangle(polygon[0], polygon[i + 1], polygon[i], normal);
        }
        foreach (Vec4 p in cutPoints) result.points.Add(new Vector3((float)p.x, (float)p.y, (float)p.z));
        var edges = new int[2 * cutPoints.Count];
        foreach (KeyValuePair<long, int> cut in cutIds) { edges[2 * cut.Value] = (int)(cut.Key >> 32); edges[2 * cut.Value + 1] = (int)(uint)cut.Key; }
        mesh.KeepCut(band, new Mesh4.BandCut { edges = edges, triangles = result.triangles.ToArray(), normals = result.normals.ToArray() });
    }

    /// <summary>The 2D slice at (x, z), with q across and y up, made SideDepth thick along the view.</summary>
    public void SliceXZ(Mesh4 mesh, double x, double z, Slice result)
    {
        TraceOutline(mesh, x, z);
        result.Clear();
        int n = outline.Count;
        for (int i = 0; i < n; i++) result.points.Add(new Vector3(outline[i].x, outline[i].y, 0));
        for (int i = 0; i < n; i++) result.points.Add(new Vector3(outline[i].x, outline[i].y, SideDepth));

        used.Clear();
        for (int i = 0; i < n; i++)
        {
            int j = next[i];
            Vector2 along = outline[j] - outline[i];
            Vector3 normal = Direction(along.y, -along.x, 0);
            result.AddTriangle(i, j, j + n, normal);
            result.AddTriangle(i, j + n, i + n, normal);
            used.Add(false);
        }
        for (int i = 0; i < n; i++)
        {
            if (used[i]) continue;
            loop.Clear();
            for (int j = i; !used[j]; j = next[j]) { used[j] = true; loop.Add(j); }
            FillLoop(n, result);
        }
    }

    void TraceOutline(Mesh4 mesh, double x, double z)
    {
        cutIds.Clear();
        cutPoints.Clear();
        outlineIds.Clear();
        outline.Clear();
        next.Clear();
        if (!mesh.MayMeet(x, z)) return;
        for (int t = 0; t < mesh.TetCount; t++)
        {
            int n = CutTet(mesh, t, 2, z);
            for (int i = 0; i < n; i++)
            {
                if (Above(i, x) || !Above((i + 1) % n, x)) continue;
                // the polygon crosses x on side i; the outline runs from there to the side where it crosses back
                int k = (i + 1) % n;
                while (Above((k + 1) % n, x)) k = (k + 1) % n;
                int from = OutlinePoint(i, n, x), to = OutlinePoint(k, n, x);
                next[from] = to;
            }
        }
    }

    bool Above(int corner, double x) { return cutPoints[polygon[corner]].x >= x; }

    int OutlinePoint(int side, int n, double x)
    {
        int id;
        if (outlineIds.TryGetValue(polygonSides[side], out id)) return id;
        Vec4 a = cutPoints[polygon[side]], b = cutPoints[polygon[(side + 1) % n]];
        Vec4 p = a + (b - a) * ((x - a.x) / (b.x - a.x));
        id = outline.Count;
        outline.Add(new Vector2((float)p.q, (float)p.y));
        next.Add(-1);
        outlineIds.Add(polygonSides[side], id);
        return id;
    }

    /// <summary>
    /// Fills 'polygon' with where tetrahedron t meets the cut and returns how many points it has (0, 3 or 4).
    /// A vertex exactly on the cut counts as above it, so there are no special cases.
    /// </summary>
    int CutTet(Mesh4 mesh, int t, int dim, double at)
    {
        int v0 = mesh.tets[4 * t], v1 = mesh.tets[4 * t + 1], v2 = mesh.tets[4 * t + 2], v3 = mesh.tets[4 * t + 3];
        int above = (mesh.verts[v0][dim] >= at ? 1 : 0) | (mesh.verts[v1][dim] >= at ? 2 : 0)
                  | (mesh.verts[v2][dim] >= at ? 4 : 0) | (mesh.verts[v3][dim] >= at ? 8 : 0);
        // Reorder the corners without changing the tetrahedron's orientation (an even number of swaps), so that the
        // lone corner, or the two above, come first.
        switch (above)
        {
            case 1: return CutCorner(mesh, dim, at, v0, v1, v2, v3);
            case 2: return CutCorner(mesh, dim, at, v1, v0, v3, v2);
            case 4: return CutCorner(mesh, dim, at, v2, v3, v0, v1);
            case 8: return CutCorner(mesh, dim, at, v3, v2, v1, v0);
            // one corner below: the same cut seen from the other side, so its last two corners swap
            case 14: return CutCorner(mesh, dim, at, v0, v1, v3, v2);
            case 13: return CutCorner(mesh, dim, at, v1, v0, v2, v3);
            case 11: return CutCorner(mesh, dim, at, v2, v3, v1, v0);
            case 7: return CutCorner(mesh, dim, at, v3, v2, v0, v1);
            case 3: return CutMiddle(mesh, dim, at, v0, v1, v2, v3);
            case 5: return CutMiddle(mesh, dim, at, v0, v2, v3, v1);
            case 9: return CutMiddle(mesh, dim, at, v0, v3, v1, v2);
            case 6: return CutMiddle(mesh, dim, at, v1, v2, v0, v3);
            case 10: return CutMiddle(mesh, dim, at, v1, v3, v2, v0);
            case 12: return CutMiddle(mesh, dim, at, v2, v3, v0, v1);
            default: return 0;
        }
    }

    // a alone on its side of the cut
    int CutCorner(Mesh4 mesh, int dim, double at, int a, int b, int c, int d)
    {
        polygon[0] = CutPoint(mesh, dim, at, a, b); polygonSides[0] = Mesh4.FaceKey(a, b, c);
        polygon[1] = CutPoint(mesh, dim, at, a, c); polygonSides[1] = Mesh4.FaceKey(a, c, d);
        polygon[2] = CutPoint(mesh, dim, at, a, d); polygonSides[2] = Mesh4.FaceKey(a, d, b);
        return 3;
    }

    // a and b above the cut, c and d below
    int CutMiddle(Mesh4 mesh, int dim, double at, int a, int b, int c, int d)
    {
        polygon[0] = CutPoint(mesh, dim, at, a, c); polygonSides[0] = Mesh4.FaceKey(a, c, d);
        polygon[1] = CutPoint(mesh, dim, at, a, d); polygonSides[1] = Mesh4.FaceKey(a, b, d);
        polygon[2] = CutPoint(mesh, dim, at, b, d); polygonSides[2] = Mesh4.FaceKey(b, c, d);
        polygon[3] = CutPoint(mesh, dim, at, b, c); polygonSides[3] = Mesh4.FaceKey(a, b, c);
        return 4;
    }

    int CutPoint(Mesh4 mesh, int dim, double at, int a, int b)
    {
        if (a > b) { int swap = a; a = b; b = swap; }
        long key = ((long)a << 32) | (uint)b;
        int id;
        if (cutIds.TryGetValue(key, out id)) return id;
        Vec4 from = mesh.verts[a], to = mesh.verts[b];
        id = cutPoints.Count;
        cutPoints.Add(from + (to - from) * ((at - from[dim]) / (to[dim] - from[dim])));
        cutIds.Add(key, id);
        return id;
    }

    /// <summary>
    /// Fills one outline loop, front and back, by cutting off ears. It always makes loop.Count - 2 triangles, so the
    /// result is closed whatever rounding did to the outline. A loop that is a hole in another is not supported.
    /// </summary>
    void FillLoop(int n, Slice result)
    {
        while (loop.Count > 2)
        {
            int best = 0;
            float bestArea = float.MaxValue;
            for (int i = 0; i < loop.Count; i++)
            {
                Vector2 a = outline[loop[(i + loop.Count - 1) % loop.Count]], b = outline[loop[i]], c = outline[loop[(i + 1) % loop.Count]];
                float area = Cross(b - a, c - b);
                if (area > 0 && IsEar(a, b, c)) { best = i; break; }
                if (Mathf.Abs(area) < bestArea) { best = i; bestArea = Mathf.Abs(area); }
            }
            int before = loop[(best + loop.Count - 1) % loop.Count], tip = loop[best], after = loop[(best + 1) % loop.Count];
            result.AddTriangle(before, after, tip, Vector3.back); // z = 0, towards the side view's camera
            result.AddTriangle(before + n, tip + n, after + n, Vector3.forward);
            loop.RemoveAt(best);
        }
    }

    bool IsEar(Vector2 a, Vector2 b, Vector2 c)
    {
        foreach (int i in loop)
        {
            Vector2 p = outline[i];
            if (Cross(b - a, p - a) > 0 && Cross(c - b, p - b) > 0 && Cross(a - c, p - c) > 0) return false;
        }
        return true;
    }

    static float Cross(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }

    static Vector3 Direction(double x, double y, double z)
    {
        double length = System.Math.Sqrt(x * x + y * y + z * z);
        return length > 0 ? new Vector3((float)(x / length), (float)(y / length), (float)(z / length)) : Vector3.up;
    }
}
