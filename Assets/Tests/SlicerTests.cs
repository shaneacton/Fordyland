using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class SlicerTests
{
    static Mesh4 Shape(string name)
    {
        switch (name)
        {
            case "cube": return Shapes4.Box(2, 2, 2, 2);
            case "block": return Shapes4.Box(150, 10, 100, 70);
            case "path": return Shapes4.SweptPlatform(new Vec4(0, 0, 0, -5), new Vec4(25, 0, 5, 10), 5, 5, 7.5, 12);
            default: // tapered: its cells are not flat
                return Shapes4.Box(30, 10, 30, 30).Transformed(
                    p => new Vec4(p.x * (0.8 - p.y / 50), p.y, p.z * (0.7 + p.q / 60) * (1 - p.y / 60), p.q));
        }
    }

    readonly Slicer slicer = new Slicer();
    readonly Slice slice = new Slice();

    // Every edge is used once in each direction: no holes, no loose ends, all triangles agree on the outside.
    static void AssertClosed(Slice s, string where)
    {
        var edges = new HashSet<long>();
        bool twice = false, open = false, bad = false;
        for (int i = 0; i < s.triangles.Count; i += 3)
            for (int e = 0; e < 3; e++)
            {
                long a = s.triangles[i + e], b = s.triangles[i + (e + 1) % 3];
                twice |= !edges.Add(a << 32 | b);
            }
        foreach (long e in edges) open |= !edges.Contains((e & 0xffffffffL) << 32 | e >> 32);
        foreach (Vector3 p in s.points) bad |= float.IsNaN(p.x + p.y + p.z) || float.IsInfinity(p.x + p.y + p.z);
        if (twice || open || bad) Assert.Fail("edge used twice: " + twice + ", open edge: " + open + ", bad point: " + bad + ", at " + where);
    }

    static double Volume(Slice s)
    {
        double v = 0;
        for (int i = 0; i < s.triangles.Count; i += 3)
        {
            Vector3 a = s.points[s.triangles[i]], b = s.points[s.triangles[i + 1]], c = s.points[s.triangles[i + 2]];
            v += (double)a.x * ((double)b.y * c.z - (double)b.z * c.y) + (double)a.y * ((double)b.z * c.x - (double)b.x * c.z)
               + (double)a.z * ((double)b.x * c.y - (double)b.y * c.x);
        }
        return v / 6;
    }

    static void AssertNormalsMatchWinding(Slice s, string where)
    {
        for (int i = 0; i < s.triangles.Count; i += 3)
        {
            Vector3 a = s.points[s.triangles[i]], b = s.points[s.triangles[i + 1]], c = s.points[s.triangles[i + 2]];
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.magnitude < 0.01f) continue; // a sliver: its direction is only rounding
            Assert.Greater(Vector3.Dot(n.normalized, s.normals[i / 3]), 0.9f, "normal against winding, " + where);
        }
    }

    [Test]
    public void BoxHasItsVolume()
    {
        Assert.AreEqual(2 * 3 * 4 * 5, Shapes4.Box(2, 3, 4, 5).Volume(), 1e-9);
    }

    [Test]
    public void OpenShapeIsRefused()
    {
        var b = new Mesh4.Builder();
        for (int i = 0; i < 8; i++) b.AddVertex(new Vec4(i & 1, (i >> 1) & 1, i >> 2, 0));
        b.AddCube(new[] { 0, 1, 2, 3, 4, 5, 6, 7 });
        Assert.Throws<Exception>(() => b.Build());
    }

    [Test]
    public void BoxSlicesAreTheRightSize()
    {
        Mesh4 box = Shapes4.Box(2, 3, 4, 5);
        foreach (double at in new[] { -0.9, -0.3, 0, 0.123, 0.99 })
        {
            slicer.SliceQ(box, at, slice);
            Assert.AreEqual(24, Volume(slice), 1e-4);
            slicer.SliceXZ(box, at, at, slice);
            Assert.AreEqual(15 * Slicer.SideDepth, Volume(slice), 1e-4);
        }
        slicer.SliceQ(box, 2.6, slice);
        Assert.IsTrue(slice.IsEmpty);
        slicer.SliceXZ(box, 1.1, 0, slice);
        Assert.IsTrue(slice.IsEmpty);
        slicer.SliceXZ(box, 0, -2.1, slice);
        Assert.IsTrue(slice.IsEmpty);
    }

    [Test]
    public void SlicesAreClosed([Values("cube", "block", "path", "tapered")] string name)
    {
        Mesh4 mesh = Shape(name);
        var random = new System.Random(1);
        for (int i = 0; i < 400; i++)
        {
            Vec4 p = Inside(mesh, random);
            slicer.SliceQ(mesh, p.q, slice);
            CheckSolid("q=" + p.q);
            slicer.SliceXZ(mesh, p.x, p.z, slice);
            CheckSolid("x=" + p.x + " z=" + p.z);
        }
    }

    // A shape remembers how its slices go together (Mesh4.BandCut): what comes out must be what a first cut there gives.
    [Test]
    public void SlicesCutAgainAreTheSame([Values("cube", "path", "tapered", "skyisle", "shelf", "carpet")] string name)
    {
        Func<Mesh4> make = () => name == "cube" || name == "path" || name == "tapered" ? Shape(name) : Decoration(name);
        Mesh4 mesh = make();
        var random = new System.Random(3);
        var fresh = new Slice();
        for (int i = 0; i < 60; i++)
        {
            double q = i % 6 == 5 ? mesh.verts[random.Next(mesh.verts.Length)].q : Inside(mesh, random).q;
            slicer.SliceQ(mesh, q, slice);
            new Slicer().SliceQ(make(), q, fresh);
            CollectionAssert.AreEqual(fresh.triangles, slice.triangles, "triangles at q=" + q);
            CollectionAssert.AreEqual(fresh.points, slice.points, "points at q=" + q);
            CollectionAssert.AreEqual(fresh.normals, slice.normals, "normals at q=" + q);
            if (mesh.BandIsStill(mesh.BandAt(q)) && !slice.IsEmpty)
            {
                double other = q + 1e-3 * (mesh.BandAt(q + 1e-3) == mesh.BandAt(q) ? 1 : 0);
                slicer.SliceQ(mesh, other, slice);
                for (int k = 0; k < slice.points.Count; k++) Assert.Less(Vector3.Dot(slice.normals[0], slice.points[k] - fresh.points[k]), 1e-3f, "a still band moved at q=" + q);
            }
        }
    }

    void CheckSolid(string where)
    {
        Assert.IsFalse(slice.IsEmpty, "nothing at " + where);
        AssertClosed(slice, where);
        AssertNormalsMatchWinding(slice, where);
        Assert.Greater(Volume(slice), 0, "inside out at " + where);
    }

    static Mesh4 Decoration(string name)
    {
        var at = new Vec4(1, 4, 2, 0.5);
        switch (name)
        {
            case "crystal": return Decor4.Crystal(at, 3, 0.5, 1, 1.4, 0.3, -0.2, 0.4);
            case "rock": return Decor4.Rock(at, 1.5, 7);
            case "pine": return Mesh4.Combine(Decor4.Trunk(at, 2, 0.3, -0.3), Decor4.PineCrown(at, 1.2, 4, 2));
            case "ball": return Decor4.Ball(at, 2);
            case "cap": return Decor4.Cap(at, 0.5, 0.6);
            case "table": return Decor4.Table(at, 1, 1.1, 1);
            case "chair": return Decor4.Chair(at, 1, -1);
            // the ledges of The spire (Spire.cs)
            case "shelf": return Decor4.Shelf(new[] { 0, 0, 3, 0, 4, 2, 2, 4, 0.0, 3 }, 1, 2, -2, 3, 0.8, 0.3);
            case "arch": return Decor4.Arch(at, 2.2, 3.4);
            // level 1's dusk dressing (Dusk.cs): stations that ride along z, bob in y and change height along q
            case "underside": return Decor4.Underside(at, 3, 5.5, Decor4.Along(-10, 10, 9, t => new Vec4(0, 0, 20 * t, 0), t => 0.8 + 0.3 * Math.Sin(t * 7)), 2);
            case "carpet": return Decor4.Carpet(at, 3.5, 0.4, Decor4.Along(-10, 10, 41, null, t => 0.3 + 0.7 * Math.Abs(Math.Sin(t * 60))), 3);
            case "shard": return Decor4.Shard(at, 1.6, 0.4, Decor4.Round(0, 2.8, 7, 0.1, 2.5));
            case "skyisle": return Decor4.SkyIsle(at, 3, Decor4.Along(-10, 10, 5, t => new Vec4(0, 5 * (t - 0.5), 0, 0)), 4);
            case "grow": return Decor4.Crystal(at, 2, 0.3, 1, 1.2, 0.1, 0.1, 0, Decor4.Grow(2, 10, 6, 0.1, 1.2));
            // the balloon at every finish (Balloon.cs)
            case "revolve": return Decor4.Revolve(new[] { 0, 0.5, 1.6, 2.4, 3 }, new[] { 0.3, 0.8, 1.4, 0.9, 0.05 }, 12, 9);
            case "walls": return Decor4.Walls(0.42, 0.06, 0, 0.34, 0.86);
            case "ropes": return Decor4.Ropes(0, 1.5, 1.3, 0.6, 0.02);
            default: // person
                Decor4.Person p = Decor4.MakePerson(at, 1.5, 1.4, true, true);
                return Mesh4.Combine(p.legs, p.body, p.head, p.hat);
        }
    }

    // Decorations are many shapes, some apart and some overlapping, with cells that are not flat: every slice of
    // each must still be closed and the right way out.
    [Test]
    public void DecorationSlicesAreClosed([Values("crystal", "rock", "pine", "ball", "cap", "table", "chair", "arch", "shelf", "person", "underside", "carpet", "shard", "skyisle", "grow", "revolve", "walls", "ropes")] string name)
    {
        Mesh4 mesh = Decoration(name);
        double x0 = double.MaxValue, x1 = double.MinValue, z0 = x0, z1 = x1, q0 = x0, q1 = x1;
        foreach (Vec4 v in mesh.verts)
        {
            x0 = Math.Min(x0, v.x); x1 = Math.Max(x1, v.x); z0 = Math.Min(z0, v.z); z1 = Math.Max(z1, v.z);
            q0 = Math.Min(q0, v.q); q1 = Math.Max(q1, v.q);
        }
        var random = new System.Random(4);
        int full = 0;
        for (int i = 0; i < 400; i++)
        {
            double q = q0 + (q1 - q0) * random.NextDouble();
            slicer.SliceQ(mesh, q, slice);
            AssertClosed(slice, "q=" + q);
            if (!slice.IsEmpty) { full++; Assert.Greater(Volume(slice), 0, "inside out at q=" + q); }
            double x = x0 + (x1 - x0) * random.NextDouble(), z = z0 + (z1 - z0) * random.NextDouble();
            slicer.SliceXZ(mesh, x, z, slice);
            AssertClosed(slice, "x=" + x + " z=" + z);
        }
        Assert.Greater(full, 100, "the 3D view hardly ever shows it");
    }

    // A solid decoration gets one collider per separate part, so Parts must give back exactly the pieces combined.
    [Test]
    public void PartsAreTheCombinedPieces()
    {
        Mesh4 a = Decor4.Block(0, 1, 0, 2, 0, 3, 0, 4), b = Decor4.Block(5, 6, 0, 1, 0, 1, 0, 1), c = Decor4.Crystal(new Vec4(9, 0, 0, 0), 2, 0.4, 1);
        Mesh4[] parts = Mesh4.Combine(a, b, c).Parts();
        Assert.AreEqual(3, parts.Length);
        Assert.AreEqual(a.Volume(), parts[0].Volume(), 1e-9);
        Assert.AreEqual(b.Volume(), parts[1].Volume(), 1e-9);
        Assert.AreEqual(c.Volume(), parts[2].Volume(), 1e-9);
        Assert.AreEqual(1, a.Parts().Length);
    }

    // The case the old engine broke on: the cut goes exactly through vertices.
    [Test]
    public void ExactHitsAreClosed([Values("cube", "block", "path", "tapered")] string name)
    {
        Mesh4 mesh = Shape(name);
        foreach (Vec4 v in mesh.verts)
        {
            slicer.SliceQ(mesh, v.q, slice);
            AssertClosed(slice, "q=" + v.q);
            foreach (Vec4 w in mesh.verts)
            {
                slicer.SliceXZ(mesh, v.x, w.z, slice);
                AssertClosed(slice, "x=" + v.x + " z=" + w.z);
            }
        }
    }

    [Test]
    public void TurnedShapesAreClosed([Values("cube", "block", "path", "tapered")] string name)
    {
        Mesh4 mesh = Shape(name);
        var random = new System.Random(2);
        for (int turn = 0; turn < 200; turn++)
        {
            Mesh4 turned = mesh;
            for (int a = 0; a < 4; a++)
                for (int b = a + 1; b < 4; b++)
                {
                    int da = a, db = b;
                    // every third turn uses right angles, which put many vertices almost exactly on one plane
                    double angle = turn % 3 == 0 ? random.Next(4) * Math.PI / 2 : random.NextDouble() * 2 * Math.PI;
                    double cos = Math.Cos(angle), sin = Math.Sin(angle);
                    turned = turned.Transformed(p =>
                    {
                        var v = new[] { p.x, p.y, p.z, p.q };
                        double va = v[da], vb = v[db];
                        v[da] = va * cos - vb * sin;
                        v[db] = va * sin + vb * cos;
                        return new Vec4(v[0], v[1], v[2], v[3]);
                    });
                }
            for (int i = 0; i < 50; i++)
            {
                // at vertices first, where the cut grazes, then anywhere
                Vec4 p = i < 25 ? turned.verts[random.Next(turned.verts.Length)] : Inside(turned, random);
                slicer.SliceQ(turned, p.q, slice);
                AssertClosed(slice, "turn " + turn + " q=" + p.q);
                slicer.SliceXZ(turned, p.x, p.z, slice);
                AssertClosed(slice, "turn " + turn + " x=" + p.x + " z=" + p.z);
            }
        }
    }

    // Both views show the same object: the height range above a point is the same read from either slice.
    [Test]
    public void ViewsAgreeOnHeight([Values("cube", "block", "path", "tapered")] string name)
    {
        Mesh4 mesh = Shape(name);
        var random = new System.Random(3);
        for (int i = 0; i < 200; i++)
        {
            Vec4 p = Inside(mesh, random);
            float low3, high3, low2, high2;
            slicer.SliceQ(mesh, p.q, slice);
            Assert.IsTrue(HeightRange(slice, (float)p.x, (float)p.z, out low3, out high3));
            slicer.SliceXZ(mesh, p.x, p.z, slice);
            Assert.IsTrue(HeightRange(slice, (float)p.q, 0.2f, out low2, out high2));
            Assert.AreEqual(low3, low2, 2e-3, "bottom at " + p);
            Assert.AreEqual(high3, high2, 2e-3, "top at " + p);
        }
    }

    // A point well inside: the middle of the shape, moved most of the way to a random mix of its vertices.
    static Vec4 Inside(Mesh4 mesh, System.Random random)
    {
        var centre = new Vec4();
        var mix = new Vec4();
        double total = 0;
        foreach (Vec4 v in mesh.verts)
        {
            double w = Math.Pow(random.NextDouble(), 8);
            centre += v * (1.0 / mesh.verts.Length);
            mix += v * w;
            total += w;
        }
        return centre + (mix * (1 / total) - centre) * 0.9;
    }

    // Where a vertical line at (x, z) enters and leaves the surface.
    static bool HeightRange(Slice s, float x, float z, out float low, out float high)
    {
        low = float.MaxValue; high = float.MinValue;
        for (int i = 0; i < s.triangles.Count; i += 3)
        {
            Vector3 a = s.points[s.triangles[i]], b = s.points[s.triangles[i + 1]], c = s.points[s.triangles[i + 2]];
            double d = ((double)b.z - c.z) * ((double)a.x - c.x) + ((double)c.x - b.x) * ((double)a.z - c.z);
            if (Math.Abs(d) < 1e-3) continue; // seen edge on
            double u = (((double)b.z - c.z) * ((double)x - c.x) + ((double)c.x - b.x) * ((double)z - c.z)) / d;
            double v = (((double)c.z - a.z) * ((double)x - c.x) + ((double)a.x - c.x) * ((double)z - c.z)) / d;
            if (u < -1e-6 || v < -1e-6 || u + v > 1 + 1e-6) continue;
            float y = (float)(u * a.y + v * b.y + (1 - u - v) * c.y);
            low = Mathf.Min(low, y); high = Mathf.Max(high, y);
        }
        return high > float.MinValue;
    }
}
