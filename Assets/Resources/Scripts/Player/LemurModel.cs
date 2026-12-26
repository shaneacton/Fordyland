using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The shapes of the lemur (Lemur.cs moves them), made in code from flat facets in vertex colours after its painting:
/// a wedge of a head with broad flat cheeks, eyes cut off by the brows, a lopsided open grin and huge ears; a thin torso;
/// two-part limbs; big mitts, one open and one a fist; long boots with a cuff and a thick sole.
/// Each part stands on its own joint. Limb bones run along +z from their joint; everything else faces +z.
/// The tail is one bending mesh, made anew every frame by LemurRig.
/// </summary>
public static class LemurModel
{
    // ------------------------------------------------------------------ colours
    static readonly Color fur = new Color(0.62f, 0.54f, 0.59f);
    static readonly Color furLight = new Color(0.78f, 0.7f, 0.71f);
    static readonly Color crown = new Color(0.66f, 0.59f, 0.64f);
    static readonly Color cream = new Color(0.98f, 0.87f, 0.78f);
    static readonly Color creamShade = new Color(0.86f, 0.74f, 0.69f);
    static readonly Color plum = new Color(0.22f, 0.11f, 0.24f);
    static readonly Color mask = new Color(0.4f, 0.27f, 0.36f);
    static readonly Color amber = new Color(1f, 0.68f, 0.1f);
    static readonly Color amberDark = new Color(0.97f, 0.6f, 0.08f);
    static readonly Color white = new Color(1f, 0.99f, 0.96f);
    static readonly Color magenta = new Color(0.58f, 0.14f, 0.56f);
    static readonly Color magentaDark = new Color(0.44f, 0.09f, 0.44f);
    static readonly Color earInside = new Color(0.68f, 0.32f, 0.49f);
    static readonly Color earDeep = new Color(0.52f, 0.21f, 0.39f);
    static readonly Color tongue = new Color(0.72f, 0.28f, 0.4f);
    public static readonly Color ringLight = cream, ringDark = plum;

    // ------------------------------------------------------------------ sizes the rig needs
    public const float height = 1.1f;                    // as he stands, to the tips of his ears
    public const float upperArm = 0.145f, foreArm = 0.14f, thigh = 0.2f, shin = 0.19f;
    public const float ankle = 0.13f;                    // of his ankle above the ground
    public static readonly Vector3 handSize = new Vector3(1.3f, 1.3f, 1.25f), bootSize = new Vector3(1.4f, 1, 1.12f); // oversized against thin limbs
    public static readonly Vector3 shoulder = new Vector3(0.08f, 0.195f, 0); // in the torso
    public static readonly Vector3 neck = new Vector3(0, 0.235f, 0.01f);

    public static Mesh Torso, Head, UpperArm, ForeArm, Thigh, Shin, OpenHand, Fist, Boot;
    public static Material Material;

    public static void Build()
    {
        if (Torso != null) return;
        Material = new Material(Shader.Find("Fordyland/Lemur") ?? Shader.Find("Unlit/Color")) { name = "Lemur" };
        Torso = MakeTorso();
        Head = MakeHead();
        UpperArm = Limb("Lemur upper arm", fur, fur, new Vector2(-0.02f, 0.03f), new Vector2(0.03f, 0.042f), new Vector2(upperArm, 0.031f), new Vector2(upperArm + 0.015f, 0.02f));
        ForeArm = Limb("Lemur forearm", fur, creamShade, new Vector2(-0.02f, 0.022f), new Vector2(0.02f, 0.036f), new Vector2(foreArm + 0.02f, 0.04f));
        Thigh = Limb("Lemur thigh", fur, fur, new Vector2(-0.035f, 0.035f), new Vector2(0.03f, 0.062f), new Vector2(0.12f, 0.055f), new Vector2(thigh, 0.042f), new Vector2(thigh + 0.025f, 0.026f));
        Shin = Limb("Lemur shin", fur, cream, new Vector2(-0.025f, 0.026f), new Vector2(0.02f, 0.045f), new Vector2(0.1f, 0.043f), new Vector2(shin, 0.034f));
        OpenHand = MakeOpenHand();
        Fist = MakeFist();
        Boot = MakeBoot();
    }

    // ------------------------------------------------------------------ torso: a thin wedge, pinched at the waist
    // Its joint is between the hips. The cream is the front facet of the surface itself.
    static Mesh MakeTorso()
    {
        var b = new Solids();
        // height, half width, half depth
        var r = new[] {
            new Vector3(-0.065f, 0.04f, 0.035f), new Vector3(-0.015f, 0.078f, 0.056f), new Vector3(0.08f, 0.05f, 0.042f),
            new Vector3(0.18f, 0.088f, 0.06f), new Vector3(0.225f, 0.062f, 0.045f), new Vector3(0.29f, 0.036f, 0.036f) };
        const int sides = 8;
        for (int i = 0; i + 1 < r.Length; i++)
            for (int k = 0; k < sides; k++)
            {
                Func<int, int, Vector3> P = (row, j) =>
                {
                    float a = (j + 0.5f) * 2 * Mathf.PI / sides;
                    return new Vector3(Mathf.Sin(a) * r[row].y, r[row].x, Mathf.Cos(a) * r[row].z);
                };
                b.Quad(P(i, k), P(i, k + 1), P(i + 1, k + 1), P(i + 1, k), new Vector3(0, (r[i].x + r[i + 1].x) / 2, 0), k == sides - 1 ? cream : fur);
            }
        return b.ToMesh("Lemur torso");
    }

    // ------------------------------------------------------------------ head
    // Its joint is the neck, under it. `up` lifts everything over that.
    static readonly Vector3 up = new Vector3(0, 0.185f, 0.02f);

    // a spot on one of the two flat cheeks: s which (+1 his right), u out from the middle, v up, o off the surface
    static Vector3 Face(float s, float u, float v, float o = 0)
    {
        return up + new Vector3(s * (0.02f + 0.92f * u + 0.39f * o), 0.98f * v + 0.13f * o, 0.215f - 0.392f * u - 0.15f * v + 0.91f * o);
    }

    static Vector3[] Face(float s, float o, params float[] uv)
    {
        var p = new Vector3[uv.Length / 2];
        for (int i = 0; i < p.Length; i++) p[i] = Face(s, uv[2 * i], uv[2 * i + 1], o);
        return p;
    }

    static Mesh MakeHead()
    {
        var b = new Solids();
        // the skull: a wedge, broad at the cheeks
        var skull = new List<Vector3>();
        foreach (float s in new[] { -1f, 1f })
        {
            skull.AddRange(Face(s, 0, 0, 0.085f, 0.24f, 0.125f, 0.265f, -0.055f, 0.21f, -0.15f, 0.12f, -0.19f, 0.02f, -0.195f));
            foreach (var p in new[] { new Vector3(0.262f, -0.05f, 0.0f), new Vector3(0.13f, 0.205f, 0.0f), new Vector3(0.17f, 0.15f, -0.08f),
                new Vector3(0.16f, 0, -0.14f), new Vector3(0.12f, -0.16f, -0.04f), new Vector3(0.09f, 0.14f, -0.16f), new Vector3(0.03f, 0.235f, 0.0f) })
                skull.Add(up + new Vector3(p.x * s, p.y, p.z));
        }
        b.Hull(skull, (n, c) => n.y > 0.25f || n.z < -0.25f ? crown : n.z > 0.2f ? cream : creamShade);

        // the muzzle: small and pointed
        var muzzle = new List<Vector3> { new Vector3(0, -0.01f, 0.218f), new Vector3(0, -0.09f, 0.274f), new Vector3(0, -0.208f, 0.24f) };
        foreach (float s in new[] { -1f, 1f })
            foreach (var p in new[] { new Vector3(0.032f, -0.025f, 0.206f), new Vector3(0.024f, -0.06f, 0.27f), new Vector3(0.115f, -0.1f, 0.206f), new Vector3(0.095f, -0.178f, 0.206f), new Vector3(0.066f, -0.206f, 0.226f) })
                muzzle.Add(new Vector3(p.x * s, p.y, p.z));
        for (int i = 0; i < muzzle.Count; i++) muzzle[i] += up;
        b.Hull(muzzle, (n, c) => n.y < -0.75f ? creamShade : cream);
        var nose = new List<Vector3>();
        foreach (var p in new[] { new Vector3(0.042f, -0.066f, 0.298f), new Vector3(-0.042f, -0.066f, 0.298f), new Vector3(0.024f, -0.056f, 0.33f), new Vector3(-0.024f, -0.056f, 0.33f),
            new Vector3(0, -0.075f, 0.346f), new Vector3(0, -0.112f, 0.322f), new Vector3(0, -0.055f, 0.285f) }) nose.Add(up + p + Vector3.back * 0.036f);
        b.Hull(nose, (n, c) => n.y > 0.5f ? new Color(0.36f, 0.2f, 0.36f) : plum);

        // the grin: small and open, right under the nose, pulled up into his right cheek; one band of teeth
        Grin(b, 1, plum, 0.018f, 0, 0.14f, 0.45f, 0.1f, 0.98f, -0.1f, 0.94f, 0.14f, 0.66f, 0.5f, 0.3f, 0.7f, 0, 0.72f);
        Grin(b, -1, plum, 0.018f, 0, 0.14f, 0.26f, 0.2f, 0.2f, 0.5f, 0, 0.72f);
        Grin(b, 1, white, 0.022f, 0.1f, 0.15f, 0.45f, 0.12f, 0.86f, -0.01f, 0.76f, 0.17f, 0.45f, 0.29f, 0.14f, 0.3f);
        Grin(b, 1, tongue, 0.022f, 0.02f, 0.6f, 0.3f, 0.5f, 0.55f, 0.49f, 0.3f, 0.65f, 0.04f, 0.67f);

        foreach (float s in new[] { -1f, 1f })
        {
            // the crown comes down to a point between the brows
            b.Flat(Face(s, 0.004f, -0.027f, 0.086f, 0, 0.087f, 0.07f, 0.098f, 0, 0.02f), Vector3.forward, crown);
            // eye mask, eye, pupil: all in the flat of the cheek, cut off along the top by the brow
            Vector3 n = new Vector3(0.39f * s, 0.13f, 0.91f);
            b.Flat(Face(s, 0.004f, 0.018f, 0.02f, 0.03f, -0.045f, 0.062f, -0.1f, 0.115f, -0.14f, 0.185f, -0.135f, 0.236f, -0.075f, 0.25f, 0.01f, 0.232f, 0.115f, 0.19f, 0.11f), n, mask);
            b.Flat(Face(s, 0.008f, 0.036f, 0.01f, 0.046f, -0.036f, 0.083f, -0.07f, 0.138f, -0.068f, 0.18f, -0.026f, 0.196f, 0.035f, 0.186f, 0.087f), n, amber);
            b.Flat(Face(s, 0.01f, 0.036f, 0.01f, 0.07f, 0.0f, 0.194f, 0.056f, 0.186f, 0.087f), n, amberDark);
            b.Flat(Face(s, 0.013f, 0.082f, 0.034f, 0.078f, -0.018f, 0.096f, -0.053f, 0.118f, -0.053f, 0.137f, -0.016f, 0.137f, 0.062f), n, plum);
            float g = s > 0 ? 0.128f : 0.08f; // the light is on the same side of both
            b.Flat(Face(s, 0.017f, g - 0.014f, 0.02f, g + 0.012f, 0.028f, g + 0.016f, 0.004f, g - 0.01f, -0.004f), n, white);
            // the brow, lying on it
            b.Slab(Face(s, 0, 0.0f, 0.0f, 0.2f, 0.09f, 0.222f, 0.138f, 0.02f, 0.06f), n * 0.034f, plum);

            // ears: huge broad triangles
            Quaternion turn = Quaternion.Euler(0, 20 * s, 0) * Quaternion.Euler(0, 0, -20 * s); // splayed out sideways
            Vector3 root = new Vector3(0.145f * s, 0.105f, -0.03f);
            Func<float, float, float, Vector3> E = (x, y, z) => up + root + turn * new Vector3(1.2f * x * s, 1.2f * y, z);
            var ear = new List<Vector3> { E(-0.05f, 0.09f, 0.025f), E(0.05f, 0.215f, 0.02f), E(0.17f, 0.27f, 0.015f), E(0.235f, 0.15f, 0.015f), E(0.2f, 0.0f, 0.015f), E(0.07f, -0.08f, 0.025f),
                E(0.03f, 0.1f, -0.045f), E(0.14f, 0.17f, -0.03f), E(0.13f, 0.02f, -0.04f) };
            b.Hull(ear, (m, c) => m.z < -0.1f ? creamShade : cream);
            Vector3 face = turn * Vector3.forward;
            b.Flat(new[] { E(-0.01f, 0.075f, 0.03f), E(0.07f, 0.185f, 0.026f), E(0.155f, 0.232f, 0.022f), E(0.11f, 0.09f, 0.025f), E(0.07f, -0.03f, 0.031f) }, face, earDeep);
            b.Flat(new[] { E(0.155f, 0.232f, 0.022f), E(0.2f, 0.145f, 0.022f), E(0.175f, 0.03f, 0.022f), E(0.07f, -0.03f, 0.031f), E(0.11f, 0.09f, 0.025f) }, face, earInside);
        }

        // a low tuft in three points, swept back and to his left
        b.Hull(Up(-0.05f, 0.2f, 0.07f, 0.07f, 0.205f, 0.07f, 0.06f, 0.2f, -0.09f, -0.05f, 0.2f, -0.09f, -0.025f, 0.292f, -0.1f), (n, c) => n.x > 0.35f ? furLight : crown);
        b.Hull(Up(-0.12f, 0.18f, 0.04f, -0.02f, 0.2f, 0.06f, -0.03f, 0.19f, -0.1f, -0.11f, 0.17f, -0.09f, -0.12f, 0.262f, -0.11f), (n, c) => crown);
        b.Hull(Up(0.03f, 0.2f, -0.01f, 0.1f, 0.19f, 0.0f, 0.09f, 0.18f, -0.12f, 0.02f, 0.18f, -0.12f, 0.045f, 0.265f, -0.17f), (n, c) => crown);
        return b.ToMesh("Lemur head");
    }

    static List<Vector3> Up(params float[] xyz)
    {
        var p = new List<Vector3>();
        for (int i = 0; i < xyz.Length; i += 3) p.Add(up + new Vector3(xyz[i], xyz[i + 1], xyz[i + 2]));
        return p;
    }

    // a flat shape on the front of the muzzle, on one side of its middle: s out to the cheek 0..1, t down to the chin 0..1
    static void Grin(Solids b, float side, Color col, float off, params float[] st)
    {
        var p = new Vector3[st.Length / 2];
        for (int i = 0; i < p.Length; i++)
        {
            float s = st[2 * i], t = st[2 * i + 1];
            Vector3 top = Vector3.LerpUnclamped(new Vector3(0, -0.108f, 0.27f), new Vector3(0.112f, -0.1f, 0.208f), s);
            Vector3 low = Vector3.LerpUnclamped(new Vector3(0, -0.205f, 0.244f), new Vector3(0.095f, -0.178f, 0.21f), s);
            p[i] = Vector3.LerpUnclamped(top, low, t) + new Vector3(0.7f * Mathf.Min(1, s * 3), -0.25f, 0.8f) * off;
            p[i].x *= side;
            p[i] += up;
        }
        b.Flat(p, new Vector3(0.4f * side, -0.2f, 0.9f), col);
    }

    // ------------------------------------------------------------------ limbs, hands, boots
    // z along the bone and how thick it is there; the last stretch in a colour of its own
    static Mesh Limb(string name, Color col, Color end, params Vector2[] r)
    {
        var b = new Solids();
        for (int i = 0; i + 1 < r.Length; i++)
            b.Ring(new Vector3(0, 0, r[i].x), new Vector3(0, 0, r[i + 1].x), r[i].y, r[i + 1].y, 6, i == r.Length - 2 ? end : col);
        return b.ToMesh(name);
    }

    static void Chunk(Solids b, Vector3 from, Vector3 to, float r0, float r1, Color col)
    {
        // a thick finger: square, a little rounded at its end
        Vector3 d = (to - from).normalized;
        Vector3 mid = Vector3.Lerp(from, to, 0.72f);
        b.Ring(from, mid, r0, r1, 5, col);
        b.Ring(mid, to, r1, r1 * 0.62f, 5, col);
    }

    static Mesh MakeOpenHand()
    {
        var b = new Solids();
        b.Ring(new Vector3(0, 0, -0.02f), new Vector3(0, 0, 0.03f), 0.05f, 0.058f, 6, magentaDark);
        b.Hull(Box(0.055f, 0.05f, 0.02f, 0.075f, 0.055f, 0.12f), (n, c) => magenta);
        Chunk(b, new Vector3(0.035f, 0, 0.1f), new Vector3(0.085f, -0.01f, 0.235f), 0.05f, 0.056f, magenta);
        Chunk(b, new Vector3(-0.035f, 0, 0.1f), new Vector3(-0.07f, -0.03f, 0.225f), 0.05f, 0.056f, magenta);
        Chunk(b, new Vector3(-0.01f, 0.03f, 0.06f), new Vector3(-0.035f, 0.185f, 0.11f), 0.046f, 0.054f, magenta); // thumb, up
        return b.ToMesh("Lemur open hand");
    }

    static Mesh MakeFist()
    {
        var b = new Solids();
        b.Ring(new Vector3(0, 0, -0.02f), new Vector3(0, 0, 0.03f), 0.05f, 0.058f, 6, magentaDark);
        b.Hull(Box(0.055f, 0.055f, 0.02f, 0.08f, 0.075f, 0.09f), (n, c) => magenta);
        for (int i = 0; i < 2; i++) // two fat fingers, folded
        {
            float y = 0.037f - 0.074f * i;
            b.Hull(new List<Vector3> {
                new Vector3(0.08f, y + 0.035f, 0.085f), new Vector3(0.08f, y - 0.035f, 0.085f), new Vector3(-0.08f, y + 0.035f, 0.085f), new Vector3(-0.08f, y - 0.035f, 0.085f),
                new Vector3(0.062f, y + 0.026f, 0.15f), new Vector3(0.062f, y - 0.026f, 0.15f), new Vector3(-0.062f, y + 0.026f, 0.15f), new Vector3(-0.062f, y - 0.026f, 0.15f) }, (n, c) => magenta);
        }
        Chunk(b, new Vector3(0.07f, 0.055f, 0.05f), new Vector3(-0.045f, 0.075f, 0.13f), 0.03f, 0.034f, magenta);  // thumb, across
        return b.ToMesh("Lemur fist");
    }

    static List<Vector3> Box(float x0, float y0, float z0, float x1, float y1, float z1)
    {
        var p = new List<Vector3>();
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sy in new[] { -1f, 1f }) { p.Add(new Vector3(sx * x0, sy * y0, z0)); p.Add(new Vector3(sx * x1, sy * y1, z1)); }
        return p;
    }

    static Mesh MakeBoot()
    {
        var b = new Solids();
        var shoe = new List<Vector3>();
        var sole = new List<Vector3>();
        var cuff = new List<Vector3>();
        foreach (float s in new[] { -1f, 1f })
        {
            shoe.AddRange(new[] { new Vector3(0.048f * s, 0.01f, -0.05f), new Vector3(0.046f * s, 0.01f, 0.05f), new Vector3(0.064f * s, -0.09f, -0.075f), new Vector3(0.082f * s, -0.09f, 0.09f),
                new Vector3(0.08f * s, -0.09f, 0.15f), new Vector3(0.05f * s, -0.09f, 0.195f), new Vector3(0.068f * s, -0.02f, 0.09f), new Vector3(0.058f * s, -0.03f, 0.15f), new Vector3(0.036f * s, -0.05f, 0.19f) });
            foreach (float y in new[] { -0.13f, -0.088f })
                sole.AddRange(new[] { new Vector3(0.068f * s, y, -0.083f), new Vector3(0.09f * s, y, 0.09f), new Vector3(0.088f * s, y, 0.158f), new Vector3(0.056f * s, y, 0.21f) });
            cuff.AddRange(new[] { new Vector3(0.062f * s, 0.045f, -0.03f), new Vector3(0.062f * s, 0.045f, 0.03f), new Vector3(0.034f * s, 0.045f, 0.062f), new Vector3(0.034f * s, 0.045f, -0.062f),
                new Vector3(0.056f * s, -0.005f, -0.03f), new Vector3(0.056f * s, -0.005f, 0.03f), new Vector3(0.03f * s, -0.005f, 0.058f), new Vector3(0.03f * s, -0.005f, -0.056f) });
        }
        b.Hull(shoe, (n, c) => magenta);
        b.Hull(cuff, (n, c) => magentaDark);
        b.Hull(sole, (n, c) => cream);
        return b.ToMesh("Lemur boot");
    }

    /// <summary>Flat-shaded solids and shapes in vertex colours.</summary>
    class Solids
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Color> c = new List<Color>();
        readonly List<int> t = new List<int>();

        void Tri(Vector3 a, Vector3 b, Vector3 d, Vector3 outward, Color col)
        {
            Vector3 nrm = Vector3.Cross(b - a, d - a);
            if (nrm.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(nrm, outward) < 0) { var tmp = b; b = d; d = tmp; nrm = -nrm; }
            nrm.Normalize();
            foreach (var p in new[] { a, b, d }) { t.Add(v.Count); v.Add(p); n.Add(nrm); c.Add(col); }
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 inside, Color col)
        {
            Vector3 o = (a + b + d + e) / 4 - inside;
            Tri(a, b, d, o, col);
            Tri(a, d, e, o, col);
        }

        /// <summary>A flat shape, seen as if it all faced `outward`.</summary>
        public void Flat(Vector3[] p, Vector3 outward, Color col)
        {
            Vector3 m = Vector3.zero;
            foreach (var q in p) m += q / p.Length;
            for (int i = 0; i < p.Length; i++) Tri(m, p[i], p[(i + 1) % p.Length], outward, col);
        }

        public void Slab(Vector3[] p, Vector3 thick, Color col)
        {
            var all = new List<Vector3>(p);
            foreach (var q in p) all.Add(q + thick);
            Hull(all, (m, k) => col);
        }

        /// <summary>The solid stretched over these points; the colour of a facet goes by its normal and middle.</summary>
        public void Hull(List<Vector3> p, Func<Vector3, Vector3, Color> col)
        {
            const float eps = 1e-4f;
            var done = new List<Plane>();
            for (int i = 0; i < p.Count; i++)
                for (int j = i + 1; j < p.Count; j++)
                    for (int k = j + 1; k < p.Count; k++)
                    {
                        Vector3 m = Vector3.Cross(p[j] - p[i], p[k] - p[i]);
                        if (m.sqrMagnitude < 1e-12f) continue;
                        m.Normalize();
                        float lo = 0, hi = 0;
                        foreach (var q in p) { float d = Vector3.Dot(q - p[i], m); lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d); }
                        if (hi > eps && lo < -eps) continue;
                        if (hi > eps) m = -m;
                        float at = Vector3.Dot(p[i], m);
                        if (done.Exists(o => Vector3.Dot(o.normal, m) > 0.99999f && Mathf.Abs(o.distance - at) < 2 * eps)) continue;
                        done.Add(new Plane { normal = m, distance = at });
                        var on = p.FindAll(q => Mathf.Abs(Vector3.Dot(q, m) - at) < eps);
                        Vector3 mid = Vector3.zero;
                        foreach (var q in on) mid += q / on.Count;
                        Vector3 x = (on[0] - mid).normalized, y = Vector3.Cross(m, x);
                        on.Sort((a, b) => Mathf.Atan2(Vector3.Dot(a - mid, y), Vector3.Dot(a - mid, x)).CompareTo(Mathf.Atan2(Vector3.Dot(b - mid, y), Vector3.Dot(b - mid, x))));
                        Color k0 = col(m, mid);
                        for (int q = 1; q + 1 < on.Count; q++) Tri(on[0], on[q], on[q + 1], m, k0);
                    }
        }

        struct Plane { public Vector3 normal; public float distance; }

        /// <summary>A stretch of tube from a to b, closed at both ends.</summary>
        public void Ring(Vector3 a, Vector3 b, float r0, float r1, int sides, Color col)
        {
            Vector3 axis = (b - a).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 w = Vector3.Cross(axis, u);
            Vector3 mid = (a + b) / 2;
            for (int k = 0; k < sides; k++)
            {
                float g0 = 2 * Mathf.PI * k / sides, g1 = 2 * Mathf.PI * (k + 1) / sides;
                Vector3 d0 = u * Mathf.Cos(g0) + w * Mathf.Sin(g0), d1 = u * Mathf.Cos(g1) + w * Mathf.Sin(g1);
                Quad(a + d0 * r0, a + d1 * r0, b + d1 * r1, b + d0 * r1, mid, col);
                Tri(a, a + d0 * r0, a + d1 * r0, -axis, col);
                Tri(b, b + d0 * r1, b + d1 * r1, axis, col);
            }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
