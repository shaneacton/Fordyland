using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The player's look: a silver-grey lemur with amber eyes, purple gloves and shoes and a very long ringed tail.
/// Looks only (PlayerFeel owns one per view): the collider, the size of the cube and every rule stay as they were.
///
/// It is built in code from flat facets in vertex colours (shader Fordyland/Lemur): body, two arms, two legs and ten
/// tail segments. The model stands on y 0, faces +z and is about 1.1 tall; `fit` scales it to the cube's height.
/// What moves: it turns to face the way it goes (any way in the 3D view, left or right in the side view), leans into
/// a run, swings its legs and arms, holds its arms up in the air, and the tail follows through behind every
/// movement and cracks like a whip on jumps, wall kicks and double jumps. **Both views always show the same tail**
/// (the owner's word): its swing is one LemurTail that both rigs draw, never one per view.
/// </summary>
public class LemurRig
{
    // ------------------------------------------------------------------ colours
    static readonly Color fur = new Color(0.66f, 0.64f, 0.72f);
    static readonly Color furLight = new Color(0.84f, 0.8f, 0.8f);
    static readonly Color cream = new Color(0.96f, 0.9f, 0.82f);
    static readonly Color plum = new Color(0.22f, 0.13f, 0.25f);
    static readonly Color amber = new Color(1f, 0.62f, 0.08f);
    static readonly Color purple = new Color(0.56f, 0.14f, 0.66f);
    static readonly Color pink = new Color(0.84f, 0.42f, 0.7f);
    static readonly Color ringDark = new Color(0.17f, 0.11f, 0.2f);

    // ------------------------------------------------------------------ shape of the tail
    public const int tailSegments = 10;
    const float tailLength = 0.15f;
    const float tailCurl = 19f;        // degrees each segment turns up and over
    const float tailStart = 8f;        // the first segment points back and a little up
    static readonly Vector3 tailRoot = new Vector3(0, 0.37f, -0.1f);
    const float modelHeight = 1.1f;

    static Mesh bodyMesh, armMeshL, armMeshR, legMeshL, legMeshR;
    static Mesh[] tailMeshes;
    static Material material;

    // ------------------------------------------------------------------ one lemur in one view
    readonly Transform part;
    readonly bool side;
    readonly Transform root, armL, armR, legL, legR;
    readonly Transform[] tail = new Transform[tailSegments];
    readonly LemurTail swing;          // the one swing both views' tails show
    readonly List<MeshRenderer> renderers = new List<MeshRenderer>();

    float yaw, runAmount;
    Vector3 last, velocity;
    bool haveLast;

    public LemurRig(Transform part, bool side, LemurTail swing)
    {
        this.part = part;
        this.swing = swing;
        this.side = side;
        Build();
        int layer = part.gameObject.layer;
        root = new GameObject("Lemur").transform;
        root.gameObject.layer = layer;
        root.SetParent(part, false);
        MeshRenderer r;
        Piece("Body", bodyMesh, root, out r);
        armL = Piece("Arm (left)", armMeshL, root, out r).transform;
        armR = Piece("Arm (right)", armMeshR, root, out r).transform;
        legL = Piece("Leg (left)", legMeshL, root, out r).transform;
        legR = Piece("Leg (right)", legMeshR, root, out r).transform;
        armL.localPosition = new Vector3(-0.19f, 0.6f, 0.02f);
        armR.localPosition = new Vector3(0.19f, 0.6f, 0.02f);
        legL.localPosition = new Vector3(-0.1f, 0.38f, 0);
        legR.localPosition = new Vector3(0.1f, 0.38f, 0);
        for (int i = 0; i < tailSegments; i++) tail[i] = Piece("Tail " + i, tailMeshes[i], root, out r).transform;
        yaw = side ? 90f : 0f;
        Pose(0, Vector3.one, 1f);
    }

    GameObject Piece(string name, Mesh mesh, Transform parent, out MeshRenderer renderer)
    {
        var go = new GameObject(name) { layer = part.gameObject.layer };
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderers.Add(renderer);
        return go;
    }

    public void Destroy() { if (root != null) Object.Destroy(root.gameObject); }

    // ------------------------------------------------------------------ every frame
    /// <summary>How fast it goes in this view: x and z in the 3D view, q (as x) in the side view; y in both.</summary>
    public Vector3 Measure(float dt)
    {
        Vector3 at = part.position;
        if (dt <= 0) return velocity;
        if (haveLast)
        {
            Vector3 v = (at - last) / dt;
            if (v.magnitude < 40f) velocity = Vector3.Lerp(velocity, v, 1 - Mathf.Exp(-14 * dt));
            else velocity = Vector3.zero; // a teleport, a respawn
        }
        last = at;
        haveLast = true;
        return velocity;
    }

    /// <summary>After Measure of both views and LemurTail.Update.</summary>
    /// <param name="height">how far the cube is above ground (large when there is none)</param>
    public void Update(float dt, Vector3 squash, float height)
    {
        Mesh m = part.GetComponent<MeshFilter>() != null ? part.GetComponent<MeshFilter>().sharedMesh : null;
        if (m == null) return;
        float fit = m.bounds.size.y * 5.1f / modelHeight; // 50% larger again at the owner's word; feet on the cube's bottom
        if (dt > 0)
        {
            float horizontal = side ? Mathf.Abs(velocity.x) : new Vector2(velocity.x, velocity.z).magnitude;
            runAmount = Mathf.MoveTowards(runAmount, Mathf.Clamp01(horizontal / 4f), 8 * dt);

            // facing
            if (horizontal > 0.4f)
            {
                float target = side ? (velocity.x > 0 ? 90f : -90f) : Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, target, (side ? 620f : 760f) * dt);
            }
        }
        Pose(height, squash, fit);
    }

    /// <summary>In a tail whip: the tail has come round to this side (degrees, 0 is +z, 90 is +x) of him, or is about to.</summary>
    public bool TailPast(float side)
    {
        const float ahead = 40; // it is as wide as a waddler, so it touches one a little before it points at its middle
        return Mathf.Repeat(side - yaw - 180 + ahead, 360) - ahead <= swing.whirl;
    }

    /// <summary>On the ground, for how it holds itself: `height` above it, of a cube this tall.</summary>
    public static bool Grounded(float height, float cube) { return height < 0.06f * Mathf.Max(0.2f, cube * 5); }

    void Pose(float height, Vector3 squash, float fit)
    {
        Mesh m = part.GetComponent<MeshFilter>() != null ? part.GetComponent<MeshFilter>().sharedMesh : null;
        if (m == null) return;
        Bounds b = m.bounds;
        bool grounded = Grounded(height, b.size.y);
        float phase = swing.phase; // both views step in time

        float lean = LemurTail.Lean(runAmount, grounded, velocity.y);
        float bob = grounded ? Mathf.Abs(Mathf.Sin(phase)) * 0.035f * runAmount * fit : 0;
        root.localPosition = new Vector3(b.center.x, b.min.y + bob, b.center.z);
        // in a tail whip all of him spins in the 3D view; in the side view he keeps facing his way and only the tail goes round,
        // which seen from there lashes out in front of him and then back. The tail points the same way in both
        float whirl = swing.whirl, flat = swing.flat;
        Quaternion round = Quaternion.Euler(0, side ? whirl : 0, 0);
        root.rotation = Quaternion.Euler(0, side ? yaw : yaw + whirl, 0) * Quaternion.Euler(lean, 0, 0);
        root.localScale = new Vector3(squash.x, squash.y, side ? squash.x : squash.z) * fit;

        // legs and arms
        float stride = Mathf.Sin(phase) * 52f * runAmount;
        float legA, legB, armA, armB;
        if (grounded)
        {
            legA = stride; legB = -stride;
            armA = -stride * 0.9f - 10f; armB = stride * 0.9f - 10f;
        }
        else
        {
            float up = Mathf.Clamp01(velocity.y / 6f), down = Mathf.Clamp01(-velocity.y / 8f);
            legA = -34f + 12f * down; legB = 24f - 10f * up;
            float raise = Mathf.Lerp(-105f, -150f, up) + 45f * down;
            armA = raise; armB = raise + 18f;
        }
        armA = Mathf.Lerp(armA, -95f, flat); armB = Mathf.Lerp(armB, -95f, flat);
        legL.localRotation = Quaternion.Euler(legA, 0, 0);
        legR.localRotation = Quaternion.Euler(legB, 0, 0);
        armL.localRotation = Quaternion.Euler(armA, 0, 0);
        armR.localRotation = Quaternion.Euler(armB, 0, 0);

        // the tail, segment by segment, in the lemur's own space. The body leans into a run in the view it runs in; the
        // tail takes that lean out and the shared one in, so that it is at the same angle in both views
        float level = swing.lean - lean;
        Vector3 pos = round * tailRoot;
        float length = tailLength * (1 + 0.3f * flat);
        float yawSum = 0;
        for (int i = 0; i < tailSegments; i++)
        {
            float p = (tailStart + i * tailCurl + level + swing.pitch[i] * (0.35f + 0.65f * i / (tailSegments - 1f)));
            p = Mathf.Lerp(p, 5f + level + i * 1.5f, flat) * Mathf.Deg2Rad;
            yawSum = swing.yaw[i] * (0.35f + 0.65f * i / (tailSegments - 1f)) * (1 - flat) - 70f * flat * i / (tailSegments - 1f); // the tip trails
            Vector3 d = round * Quaternion.Euler(0, yawSum, 0) * new Vector3(0, Mathf.Sin(p), -Mathf.Cos(p));
            tail[i].localPosition = pos;
            tail[i].localRotation = Quaternion.LookRotation(d, Mathf.Abs(d.x) > 0.95f ? Vector3.up : Vector3.right);
            tail[i].localScale = new Vector3(1, 1, length / tailLength);
            pos += d * length;
        }
    }

    // ------------------------------------------------------------------ building the meshes (once)
    static void Build()
    {
        if (bodyMesh != null) return;
        material = new Material(Shader.Find("Fordyland/Lemur") ?? Shader.Find("Unlit/Color")) { name = "Lemur" };

        var b = new MeshBuilder();
        // torso, hips, belly
        b.Ellipsoid(new Vector3(0, 0.52f, 0), new Vector3(0.17f, 0.19f, 0.13f), fur);
        b.Ellipsoid(new Vector3(0, 0.4f, -0.01f), new Vector3(0.16f, 0.1f, 0.12f), fur);
        b.Ellipsoid(new Vector3(0, 0.51f, 0.06f), new Vector3(0.11f, 0.15f, 0.08f), cream);
        // head: pale face, grey crown, spikes
        b.Ellipsoid(new Vector3(0, 0.84f, 0.04f), new Vector3(0.25f, 0.2f, 0.21f), furLight, Quaternion.identity, 5, 9);
        b.Ellipsoid(new Vector3(0, 0.93f, -0.02f), new Vector3(0.2f, 0.12f, 0.18f), fur, Quaternion.identity, 4, 8);
        b.Cone(new Vector3(0, 1.0f, -0.03f), new Vector3(0, 1.12f, -0.07f), 0.045f, fur);
        b.Cone(new Vector3(0.07f, 0.99f, -0.03f), new Vector3(0.1f, 1.09f, -0.06f), 0.035f, fur);
        b.Cone(new Vector3(-0.07f, 0.99f, -0.03f), new Vector3(-0.1f, 1.09f, -0.06f), 0.035f, fur);
        // eye masks, amber eyes, pupils, thick angry brows
        foreach (float s in new[] { -1f, 1f })
        {
            b.Ellipsoid(new Vector3(0.1f * s, 0.86f, 0.17f), new Vector3(0.095f, 0.085f, 0.07f), plum, Quaternion.Euler(0, 0, -18 * s));
            b.Ellipsoid(new Vector3(0.1f * s, 0.86f, 0.215f), new Vector3(0.065f, 0.07f, 0.04f), amber);
            b.Ellipsoid(new Vector3(0.105f * s, 0.862f, 0.248f), new Vector3(0.034f, 0.046f, 0.02f), plum);
            b.Box(new Vector3(0.1f * s, 0.955f, 0.2f), new Vector3(0.08f, 0.02f, 0.03f), plum, Quaternion.Euler(0, 0, 24 * s));
            // ears: big, pale, pink inside
            b.Ellipsoid(new Vector3(0.24f * s, 1.0f, -0.03f), new Vector3(0.05f, 0.15f, 0.1f), furLight, Quaternion.Euler(0, 0, -14 * s));
            b.Ellipsoid(new Vector3(0.245f * s, 1.0f, 0.005f), new Vector3(0.045f, 0.11f, 0.07f), pink, Quaternion.Euler(0, 0, -14 * s));
        }
        // muzzle, nose, grin
        b.Ellipsoid(new Vector3(0, 0.77f, 0.22f), new Vector3(0.09f, 0.07f, 0.1f), cream);
        b.Ellipsoid(new Vector3(0, 0.785f, 0.315f), new Vector3(0.042f, 0.03f, 0.03f), plum);
        b.Box(new Vector3(0, 0.725f, 0.285f), new Vector3(0.05f, 0.012f, 0.012f), plum);
        bodyMesh = b.ToMesh("Lemur body");

        armMeshL = Arm(-1);
        armMeshR = Arm(1);
        legMeshL = Leg(-1);
        legMeshR = Leg(1);

        tailMeshes = new Mesh[tailSegments];
        for (int i = 0; i < tailSegments; i++)
        {
            var t = new MeshBuilder();
            float r0 = Mathf.Lerp(0.075f, 0.05f, i / (float)tailSegments), r1 = Mathf.Lerp(0.075f, 0.05f, (i + 1) / (float)tailSegments);
            bool dark = i % 2 == 1 || i == tailSegments - 1;
            bool last = i == tailSegments - 1;
            t.Prism(Vector3.zero, new Vector3(0, 0, tailLength * 1.04f), r0, last ? r1 * 0.55f : r1, 6, dark ? ringDark : cream);
            if (last) t.Ellipsoid(new Vector3(0, 0, tailLength * 1.04f), new Vector3(r1 * 0.6f, r1 * 0.6f, r1 * 0.8f), ringDark, Quaternion.identity, 3, 6);
            tailMeshes[i] = t.ToMesh("Lemur tail " + i);
        }
    }

    // a glove: bent forward from the shoulder (the pivot is the shoulder)
    static Mesh Arm(float s)
    {
        var b = new MeshBuilder();
        b.Prism(Vector3.zero, new Vector3(0.04f * s, -0.15f, 0.07f), 0.05f, 0.045f, 6, fur);
        b.Ellipsoid(new Vector3(0.06f * s, -0.22f, 0.12f), new Vector3(0.09f, 0.085f, 0.09f), purple, Quaternion.identity, 4, 7);
        b.Ellipsoid(new Vector3(0.0f * s, -0.2f, 0.16f), new Vector3(0.04f, 0.045f, 0.05f), purple, Quaternion.identity, 3, 6); // thumb
        return b.ToMesh("Lemur arm");
    }

    // a leg and a big purple shoe with a cream sole (the pivot is the hip)
    static Mesh Leg(float s)
    {
        var b = new MeshBuilder();
        b.Prism(Vector3.zero, new Vector3(0, -0.22f, 0.02f), 0.062f, 0.05f, 6, fur);
        b.Ellipsoid(new Vector3(0, -0.29f, 0.07f), new Vector3(0.1f, 0.065f, 0.15f), purple, Quaternion.identity, 4, 7);
        b.Ellipsoid(new Vector3(0, -0.345f, 0.07f), new Vector3(0.1f, 0.022f, 0.15f), cream, Quaternion.identity, 3, 7);
        return b.ToMesh("Lemur leg");
    }

    /// <summary>Flat-shaded convex solids in vertex colours.</summary>
    class MeshBuilder
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Color> c = new List<Color>();
        readonly List<int> t = new List<int>();

        // one triangle, wound so that it faces away from `inside`
        void Tri(Vector3 a, Vector3 b, Vector3 d, Vector3 inside, Color col)
        {
            Vector3 nrm = Vector3.Cross(b - a, d - a);
            if (nrm.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(nrm, (a + b + d) / 3 - inside) < 0) { var tmp = b; b = d; d = tmp; nrm = -nrm; }
            nrm.Normalize();
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(d);
            n.Add(nrm); n.Add(nrm); n.Add(nrm);
            c.Add(col); c.Add(col); c.Add(col);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 inside, Color col)
        {
            Tri(a, b, d, inside, col);
            Tri(a, d, e, inside, col);
        }

        public void Ellipsoid(Vector3 center, Vector3 radii, Color col, Quaternion? rot = null, int lat = 4, int lon = 7)
        {
            Quaternion q = rot ?? Quaternion.identity;
            System.Func<int, int, Vector3> P = (i, j) =>
            {
                float a = Mathf.PI * (-0.5f + (float)i / lat), g = 2 * Mathf.PI * j / lon;
                return center + q * new Vector3(Mathf.Cos(a) * Mathf.Cos(g) * radii.x, Mathf.Sin(a) * radii.y, Mathf.Cos(a) * Mathf.Sin(g) * radii.z);
            };
            for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                    Quad(P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j), center, col);
        }

        public void Box(Vector3 center, Vector3 half, Color col, Quaternion? rot = null)
        {
            Quaternion q = rot ?? Quaternion.identity;
            Vector3[] p = new Vector3[8];
            for (int i = 0; i < 8; i++)
                p[i] = center + q * new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
            int[,] faces = { { 0, 1, 3, 2 }, { 4, 5, 7, 6 }, { 0, 1, 5, 4 }, { 2, 3, 7, 6 }, { 0, 2, 6, 4 }, { 1, 3, 7, 5 } };
            for (int f = 0; f < 6; f++) Quad(p[faces[f, 0]], p[faces[f, 1]], p[faces[f, 2]], p[faces[f, 3]], center, col);
        }

        public void Cone(Vector3 from, Vector3 tip, float radius, Color col) { Prism(from, tip, radius, 0, 5, col); }

        public void Prism(Vector3 a, Vector3 b, float r0, float r1, int sides, Color col)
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
                Tri(a, a + d0 * r0, a + d1 * r0, mid, col);
                Tri(b, b + d0 * r1, b + d1 * r1, mid, col);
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

/// <summary>
/// The swing of the tail, one for both views, so that they are always in step. It is driven by the whole 4D movement: a run
/// in the 3D view and one along q pull it alike, in both views.
/// </summary>
public class LemurTail
{
    const int n = LemurRig.tailSegments;
    public readonly float[] pitch = new float[n], yaw = new float[n]; // degrees, each segment
    public float phase;                // of the stride, for the legs too
    public float lean;                 // degrees: how the whole tail leans with the body
    readonly float[] pitchV = new float[n], yawV = new float[n];
    float clock, runAmount, whipSide = 1;

    // the tail whip (PlayerController.Whipping): once round him, stretched out flat
    public const float whirlTime = 0.42f;
    public float whirl;                // degrees round him so far, 0 when he isn't at it
    public float flat;                 // 0..1: how far the tail is out of its curl and stretched for it
    float whirling = -1;               // seconds into it, -1: not at it
    public void Whirl() { whirling = 0; }

    public enum Kick { Jump, Air, Wall, Land }

    public static float Lean(float run, bool grounded, float vy)
    {
        return 13f * run + (grounded ? 0 : Mathf.Clamp(vy * -1.2f, -10f, 6f));
    }

    /// <summary>A crack of the tail. `amount` 0..1 for a landing.</summary>
    public void Whip(Kick kind, float amount = 1)
    {
        whipSide = -whipSide;
        switch (kind)
        {
            case Kick.Jump: yawV[0] += 650 * whipSide; pitchV[0] += 260; break;
            case Kick.Air: yawV[0] += 1500 * whipSide; pitchV[0] += 120; break;      // the special move: a spin of the tail
            case Kick.Wall: yawV[0] += 1000 * whipSide; pitchV[0] += 420; break;
            case Kick.Land: pitchV[0] += 300 + 500 * amount; yawV[0] += 200 * amount * whipSide; break;
        }
    }

    /// <param name="v3">the speed in the 3D view</param>
    /// <param name="v2">the speed in the side view, q as x</param>
    /// <param name="grounded">standing on something in either view</param>
    public void Update(float dt, Vector3 v3, Vector3 v2, bool grounded)
    {
        if (dt <= 0) return;
        float speed = new Vector3(v3.x, v3.z, v2.x).magnitude, vy = v3.y; // both views share their height
        clock += dt;
        if (whirling >= 0) whirling += dt;
        if (whirling >= whirlTime) { whirling = -1; Whip(Kick.Land, 0.3f); } // it swings out
        float u = whirling < 0 ? 0 : whirling / whirlTime;
        whirl = 360f * (u - 0.35f * Mathf.Sin(2 * Mathf.PI * u) / (2 * Mathf.PI));
        flat = whirling < 0 ? 0 : Mathf.SmoothStep(0, 1, u / 0.18f) * Mathf.SmoothStep(0, 1, (1 - u) / 0.22f);
        runAmount = Mathf.MoveTowards(runAmount, Mathf.Clamp01(speed / 4f), 8 * dt);
        if (!grounded) phase += dt * 4f;
        else if (runAmount > 0.02f) phase += dt * (5f + 11f * runAmount);
        lean = Lean(runAmount, grounded, vy);

        // where the tail is pulled: behind a rise, up behind a fall, out behind a run, a lazy sway, a swish in step with the run
        float drivePitch = Mathf.Clamp(-vy * 2.6f - speed * 2.2f, -38f, 38f) + Mathf.Sin(clock * 2.3f) * 3f;
        float driveYaw = Mathf.Sin(clock * 1.5f) * 9f * (1 - runAmount) + Mathf.Sin(phase) * 15f * runAmount;
        const float k = 150f, c = 10f;
        for (float left = Mathf.Min(dt, 0.1f); left > 0; left -= 1f / 120)
        {
            float h = Mathf.Min(left, 1f / 120);
            for (int i = 0; i < n; i++)
            {
                float fp = i == 0 ? drivePitch : pitch[i - 1];
                float fy = i == 0 ? driveYaw : yaw[i - 1];
                pitchV[i] += ((fp - pitch[i]) * k - pitchV[i] * c) * h;
                yawV[i] += ((fy - yaw[i]) * k - yawV[i] * c) * h;
                pitch[i] = Mathf.Clamp(pitch[i] + pitchV[i] * h, -70f, 70f);
                yaw[i] = Mathf.Clamp(yaw[i] + yawV[i] * h, -110f, 110f);
            }
        }
    }
}
