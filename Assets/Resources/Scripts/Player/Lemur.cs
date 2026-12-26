using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The player's look: a lean, cocky lemur with amber eyes, magenta mitts and boots and a very long ringed tail.
/// Looks only (PlayerFeel owns one per view): the collider, the size of the cube and every rule stay as they were.
///
/// LemurModel makes the shapes. The model stands on y 0, faces +z and is about 1.1 tall; `fit` scales it to the cube's height.
/// What moves: he turns to face the way he goes (any way in the 3D view, left or right in the side view). Hands and feet go
/// to places (Pose: at rest in a low lunge, one hand open in front and a fist held back; running; in the air; whipping), and
/// elbows and knees follow from those (Bend). The tail follows through behind every movement and cracks like a whip on jumps,
/// wall kicks and double jumps. **Both views always show the same tail** (the owner's word): its swing is one LemurTail that
/// both rigs draw, never one per view.
/// </summary>
public class LemurRig
{
    // ------------------------------------------------------------------ the tail: one mesh, thin at the hip, heavy at the far end
    public const int tailSegments = 10;      // joints of the swing (LemurTail); what is drawn is smooth
    const int bands = 19, stepsPerBand = 2, tailSides = 7, rings = bands * stepsPerBand + 1;
    const float tailLength = 2.9f, whipLength = 1.95f; // it draws in for the whip, which reaches as far as the rules say
    // degrees it has turned at t (0..1) along it: a long low run out from the hip, then a wide loop up and over his head
    static readonly Vector2[] curl = { new Vector2(0, -4), new Vector2(0.22f, 20), new Vector2(0.5f, 125), new Vector2(0.82f, 184), new Vector2(1, 222) };
    static float Curl(float t)
    {
        int i = 1;
        while (i < curl.Length - 1 && t > curl[i].x) i++;
        return Mathf.Lerp(curl[i - 1].y, curl[i].y, (t - curl[i - 1].x) / (curl[i].x - curl[i - 1].x));
    }
    static readonly Vector3 tailRoot = new Vector3(0, 0, -0.035f); // from between his hips
    static readonly float[] ringAt = new float[rings];     // 0..1 along the tail
    static readonly float[] ringRadius = new float[rings];

    // ------------------------------------------------------------------ one lemur in one view
    class Limb { public Transform upper, lower, end; }

    readonly Transform part;
    readonly bool side;
    readonly Transform root, torso, head;
    readonly Limb armR = new Limb(), armL = new Limb(), legR = new Limb(), legL = new Limb(); // his right is +x
    readonly LemurTail swing;          // the one swing both views' tails show

    readonly Mesh tailMesh;
    readonly Vector3[] ring = new Vector3[rings * tailSides];
    readonly List<Vector3> tailV = new List<Vector3>(), tailN = new List<Vector3>();

    float yaw, runAmount, airAmount;
    Vector3 last, velocity;
    bool haveLast;
    Vector3 clear, clearSpeed;
    /// <summary>How far from the cube he is drawn, away from a wall.</summary>
    public Vector3 Clear { get { return clear; } }

    public LemurRig(Transform part, bool side, LemurTail swing)
    {
        this.part = part;
        this.swing = swing;
        this.side = side;
        LemurModel.Build();
        root = new GameObject("Lemur").transform;
        root.gameObject.layer = part.gameObject.layer;
        root.SetParent(part, false);
        torso = Piece("Body", LemurModel.Torso);
        head = Piece("Head", LemurModel.Head);
        armR.upper = Piece("Arm (right)", LemurModel.UpperArm); armR.lower = Piece("Forearm (right)", LemurModel.ForeArm); armR.end = Piece("Hand (right)", LemurModel.OpenHand);
        armL.upper = Piece("Arm (left)", LemurModel.UpperArm); armL.lower = Piece("Forearm (left)", LemurModel.ForeArm); armL.end = Piece("Hand (left)", LemurModel.Fist);
        legR.upper = Piece("Thigh (right)", LemurModel.Thigh); legR.lower = Piece("Shin (right)", LemurModel.Shin); legR.end = Piece("Boot (right)", LemurModel.Boot);
        legL.upper = Piece("Thigh (left)", LemurModel.Thigh); legL.lower = Piece("Shin (left)", LemurModel.Shin); legL.end = Piece("Boot (left)", LemurModel.Boot);
        armR.end.localScale = armL.end.localScale = LemurModel.handSize;
        legR.end.localScale = legL.end.localScale = LemurModel.bootSize;
        tailMesh = NewTail();
        Piece("Tail", tailMesh);
        yaw = side ? 90f : 0f;
        Pose(0, Vector3.one, 1f);
    }

    Transform Piece(string name, Mesh mesh)
    {
        var go = new GameObject(name) { layer = part.gameObject.layer };
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = LemurModel.Material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return go.transform;
    }

    public void Destroy()
    {
        if (root != null) Object.Destroy(root.gameObject);
        if (tailMesh != null) Object.Destroy(tailMesh);
    }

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
        float fit = m.bounds.size.y * 5.1f / LemurModel.height; // the size is the owner's word; feet on the cube's bottom
        if (dt > 0)
        {
            float horizontal = side ? Mathf.Abs(velocity.x) : new Vector2(velocity.x, velocity.z).magnitude;
            runAmount = Mathf.MoveTowards(runAmount, Mathf.Clamp01(horizontal / 4f), 8 * dt);
            airAmount = Mathf.MoveTowards(airAmount, Grounded(height, m.bounds.size.y) ? 0 : 1, 9 * dt);

            // facing
            if (horizontal > 0.4f)
            {
                float target = side ? (velocity.x > 0 ? 90f : -90f) : Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, target, (side ? 620f : 760f) * dt);
            }
        }
        if (dt > 0) StandClear(dt, fit);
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

    static Vector3 Mix(Vector3 rest, Vector3 run, Vector3 air, Vector3 whip, float r, float a, float w)
    {
        return Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(rest, run, r), air, a), whip, w);
    }

    void Pose(float height, Vector3 squash, float fit)
    {
        Mesh m = part.GetComponent<MeshFilter>() != null ? part.GetComponent<MeshFilter>().sharedMesh : null;
        if (m == null) return;
        Bounds b = m.bounds;
        float whirl = swing.whirl, flat = swing.flat, phase = swing.phase; // both views step in time
        float run = runAmount, air = Mathf.SmoothStep(0, 1, airAmount);

        // in a tail whip all of him spins in the 3D view; in the side view he keeps facing his way and only the tail goes round,
        // which seen from there lashes out in front of him and then back. The tail points the same way in both
        root.localPosition = new Vector3(b.center.x, b.min.y, b.center.z);
        root.position += clear;
        root.rotation = Quaternion.Euler(0, side ? yaw : yaw + whirl, 0);
        root.localScale = new Vector3(squash.x, squash.y, side ? squash.x : squash.z) * fit;
        Quaternion round = Quaternion.Euler(0, side ? whirl : 0, 0);

        float s = Mathf.Sin(phase), c = Mathf.Cos(phase), breath = Mathf.Sin(swing.clock * 2.1f);
        float rise = Mathf.Clamp01(velocity.y / 6f), fall = Mathf.Clamp01(-velocity.y / 8f);

        // hips and body: low and leaning at rest, up for a run, lowest in the whip
        Vector3 hips = Mix(new Vector3(-0.02f, 0.325f + 0.006f * breath, -0.03f), new Vector3(0, 0.36f + 0.03f * Mathf.Abs(c), -0.02f),
            new Vector3(0, 0.38f, 0), new Vector3(0, 0.29f, 0), run, air, flat);
        Vector3 lean = Mix(new Vector3(22, 0, 14), new Vector3(27, 0, 4 * s), new Vector3(14 - 14 * rise + 6 * fall, 0, 0), new Vector3(24, 0, -8), run, air, flat);
        Quaternion body = Quaternion.Euler(lean);
        torso.localPosition = hips;
        torso.localRotation = body;
        head.localPosition = hips + body * LemurModel.neck;
        head.localRotation = Quaternion.Euler(Mix(new Vector3(2 + 1.5f * breath, 0, 7), new Vector3(4, 0, 3 * s), new Vector3(-8 * rise + 10 * fall, 0, 0), new Vector3(4, 0, 0), run, air, flat));

        // feet: where the ankles go
        const float up = LemurModel.ankle;
        Vector3 footR = Mix(new Vector3(0.31f, up, 0.12f), new Vector3(0.115f, up + 0.12f * Mathf.Max(0, c), 0.27f * s), new Vector3(0.14f, 0.24f - 0.06f * fall, 0.17f), new Vector3(0.27f, up, 0.12f), run, air, flat);
        Vector3 footL = Mix(new Vector3(-0.23f, up, -0.13f), new Vector3(-0.115f, up + 0.12f * Mathf.Max(0, -c), -0.27f * s), new Vector3(-0.14f, 0.15f + 0.03f * rise, -0.17f), new Vector3(-0.27f, up, -0.12f), run, air, flat);
        Vector3 toeR = Mix(new Vector3(0, 38, 0), new Vector3(-22 * s, 4, 0), new Vector3(-12, 10, 0), new Vector3(0, 50, 0), run, air, flat);
        Vector3 toeL = Mix(new Vector3(0, -38, 0), new Vector3(22 * s, -4, 0), new Vector3(42, -8, 0), new Vector3(0, -55, 0), run, air, flat);
        Bend(legR, hips + body * new Vector3(0.045f, -0.02f, 0), footR, LemurModel.thigh, LemurModel.shin, new Vector3(0.45f, 0.35f, 1));
        Bend(legL, hips + body * new Vector3(-0.045f, -0.02f, 0), footL, LemurModel.thigh, LemurModel.shin, Vector3.Lerp(new Vector3(-0.9f, 0.45f, 0.6f), new Vector3(-0.3f, 0.3f, 1), Mathf.Max(run, air)));
        legR.end.localRotation = Quaternion.Euler(toeR);
        legL.end.localRotation = Quaternion.Euler(toeL);

        // hands: the right one open and reaching out, the left one a fist held back
        Vector3 handR = Mix(new Vector3(0.29f, 0.46f + 0.01f * breath, 0.18f), new Vector3(0.2f, 0.45f + 0.05f * Mathf.Max(0, -s), 0.05f - 0.22f * s),
            new Vector3(0.27f, 0.62f + 0.2f * rise, 0.1f), new Vector3(0.33f, 0.5f, 0.1f), run, air, flat);
        Vector3 handL = Mix(new Vector3(-0.34f, 0.42f + 0.01f * breath, 0.0f), new Vector3(-0.2f, 0.45f + 0.05f * Mathf.Max(0, s), 0.05f + 0.22f * s),
            new Vector3(-0.28f, 0.6f + 0.22f * rise, 0.02f), new Vector3(-0.33f, 0.5f, 0.02f), run, air, flat);
        Vector3 at = LemurModel.shoulder;
        Vector3 reachR = Bend(armR, hips + body * at, handR, LemurModel.upperArm, LemurModel.foreArm, new Vector3(0.5f, -0.8f, -0.6f));
        Vector3 reachL = Bend(armL, hips + body * new Vector3(-at.x, at.y, at.z), handL, LemurModel.upperArm, LemurModel.foreArm, new Vector3(-0.5f, -0.6f, -0.9f));
        armR.end.localRotation = Quaternion.LookRotation(reachR, Vector3.up);
        armL.end.localRotation = Quaternion.LookRotation(Vector3.Lerp(reachL, Vector3.forward, 0.45f * (1 - air)), Vector3.up);

        Tail(hips, round, flat);
    }

    /// <summary>He is wider than the cube that walls stop, so he is drawn a little away from them: his nose, a hand and a foot would be in the rock.</summary>
    void StandClear(float dt, float fit)
    {
        const float room = 0.42f; // round the middle of him, in the model's own size
        float reach = room * fit * part.lossyScale.x;
        Mesh m = part.GetComponent<MeshFilter>().sharedMesh;
        Vector3 bottom = part.TransformPoint(new Vector3(m.bounds.center.x, m.bounds.min.y, m.bounds.center.z)), to = Vector3.zero;
        int layers = 1 << part.gameObject.layer;
        for (int k = 0; k < 8; k += side ? 4 : 1)
        {
            float a = k * Mathf.PI / 4;
            Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            float near = reach;
            for (int h = 0; h < 2; h++)
            {
                RaycastHit hit;
                Vector3 from = bottom + Vector3.up * (h == 0 ? 0.3f : 0.75f) * fit * part.lossyScale.y;
                if (Physics.Raycast(from, d, out hit, reach, layers, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < 0.5f) near = Mathf.Min(near, hit.distance);
            }
            float need = reach - near + Vector3.Dot(to, d);
            if (near < reach && need > 0) to -= d * need;
        }
        clear = Vector3.SmoothDamp(clear, to, ref clearSpeed, 0.05f, 100, dt);
    }

    /// <summary>Puts a limb's end at `to`, or as near as it reaches, with its joint bent out towards `way`. Gives the way its second half points.</summary>
    static Vector3 Bend(Limb l, Vector3 from, Vector3 to, float a, float b, Vector3 way)
    {
        Vector3 d = to - from;
        float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(a - b) + 0.02f, (a + b) * 0.995f);
        Vector3 dir = d.normalized;
        to = from + dir * dist;
        way = (way - dir * Vector3.Dot(way, dir)).normalized;
        float along = (a * a - b * b + dist * dist) / (2 * dist);
        Vector3 joint = from + dir * along + way * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
        l.upper.localPosition = from;
        l.upper.localRotation = Quaternion.LookRotation(joint - from, way);
        l.lower.localPosition = joint;
        l.lower.localRotation = Quaternion.LookRotation(to - joint, way);
        l.end.localPosition = to;
        return (to - joint).normalized;
    }

    // ------------------------------------------------------------------ the tail
    /// <summary>How much of the tail would be in a wall of this view if its curl leaned out this way (LemurTail.turn).</summary>
    public int InWalls(float turn)
    {
        int hits = 0, layers = 1 << part.gameObject.layer;
        float chest = 0.5f;
        Quaternion lean = Quaternion.Euler(0, turn, 0);
        Vector3 at = tailRoot + new Vector3(0, 0.33f, 0), from = root.TransformPoint(new Vector3(0, chest, 0));
        const int n = 12;
        for (int i = 1; i <= n; i++)
        {
            float p = Curl((i - 0.5f) / n) * Mathf.Deg2Rad;
            at += lean * new Vector3(0, Mathf.Sin(p), -Mathf.Cos(p)) * tailLength / n;
            if (i < 3) continue;
            // from his chest, as a wall is only felt from outside; a little further than the tail is thick
            Vector3 outward = at - new Vector3(0, chest, 0);
            if (Physics.Linecast(from, root.TransformPoint(at + outward.normalized * 0.13f), layers, QueryTriggerInteraction.Ignore)) hits++;
        }
        return hits;
    }

    static Mesh NewTail()
    {
        // light and dark by turns, each band as long as it is thick, more or less
        if (ringAt[rings - 1] == 0)
        {
            float sum = 0;
            for (int i = 0; i < rings; i++)
            {
                ringAt[i] = sum;
                sum += 0.5f + Mathf.SmoothStep(0, 1, i / (rings * 0.45f));
            }
            for (int i = 0; i < rings; i++)
            {
                float t = ringAt[i] /= ringAt[rings - 1];
                ringRadius[i] = Mathf.Lerp(0.028f, 0.128f, Mathf.SmoothStep(0, 1, t / 0.4f)) * (t > 0.95f ? Mathf.Lerp(1, 0.72f, (t - 0.95f) / 0.05f) : 1);
            }
        }
        var colours = new List<Color>();
        var at = new List<Vector3>();
        var t3 = new List<int>();
        for (int i = 0; i < (rings - 1) * tailSides * 6 + tailSides * 3; i++)
        {
            int band = Mathf.Min(bands - 1, i / (stepsPerBand * tailSides * 6));
            colours.Add(band % 2 == 0 ? LemurModel.ringDark : LemurModel.ringLight); // it ends dark
            at.Add(Vector3.zero);
            t3.Add(i);
        }
        var mesh = new Mesh { name = "Lemur tail" };
        mesh.MarkDynamic();
        mesh.SetVertices(at);
        mesh.SetNormals(at);
        mesh.SetColors(colours);
        mesh.SetTriangles(t3, 0);
        return mesh;
    }

    void Tail(Vector3 hips, Quaternion round, float flat)
    {
        Vector3 at = hips + round * tailRoot, before = Vector3.zero;
        for (int i = 0; i < rings; i++)
        {
            float t = ringAt[i], j = t * (tailSegments - 1), follow = 0.35f + 0.65f * t;
            int j0 = Mathf.Min(tailSegments - 2, (int)j);
            float swingPitch = Mathf.Lerp(swing.pitch[j0], swing.pitch[j0 + 1], j - j0), swingYaw = Mathf.Lerp(swing.yaw[j0], swing.yaw[j0 + 1], j - j0);
            float p = Curl(t) + swing.lean + swingPitch * follow;
            p = Mathf.Lerp(p, 5f + swing.lean + 15f * t, flat) * Mathf.Deg2Rad;
            float y = (swingYaw * follow + swing.turn) * (1 - flat) - 70f * flat * t; // in the whip the tip trails
            Quaternion turn = round * Quaternion.Euler(0, y, 0);
            Vector3 dir = turn * new Vector3(0, Mathf.Sin(p), -Mathf.Cos(p)), right = turn * Vector3.right;
            if (i > 0) at += (before + dir).normalized * (t - ringAt[i - 1]) * Mathf.Lerp(tailLength, whipLength, flat);
            before = dir;
            Vector3 over = Vector3.Cross(dir, right);
            for (int k = 0; k < tailSides; k++)
            {
                float a = 2 * Mathf.PI * k / tailSides;
                ring[i * tailSides + k] = at + (right * Mathf.Cos(a) + over * Mathf.Sin(a)) * ringRadius[i];
            }
        }
        tailV.Clear();
        tailN.Clear();
        for (int i = 0; i + 1 < rings; i++)
            for (int k = 0; k < tailSides; k++)
            {
                int o = (k + 1) % tailSides;
                Vector3 a = ring[i * tailSides + k], b = ring[i * tailSides + o], c = ring[(i + 1) * tailSides + o], d = ring[(i + 1) * tailSides + k];
                Vector3 n = Vector3.Cross(b - d, c - a).normalized;
                tailV.Add(a); tailV.Add(c); tailV.Add(b); tailV.Add(a); tailV.Add(d); tailV.Add(c);
                for (int q = 0; q < 6; q++) tailN.Add(n);
            }
        for (int k = 0; k < tailSides; k++) // the blunt end
        {
            int e = (rings - 1) * tailSides;
            tailV.Add(at + before * 0.03f); tailV.Add(ring[e + (k + 1) % tailSides]); tailV.Add(ring[e + k]);
            for (int q = 0; q < 3; q++) tailN.Add(before);
        }
        tailMesh.SetVertices(tailV);
        tailMesh.SetNormals(tailN);
        tailMesh.RecalculateBounds();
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
    public float clock;                // seconds
    public float phase;                // of the stride, for the legs too
    public float lean;                 // degrees: how the whole tail leans with the body
    readonly float[] pitchV = new float[n], yawV = new float[n];
    float runAmount, whipSide = 1;

    // the tail whip (PlayerController.Whipping): once round him, stretched out flat
    public const float whirlTime = 0.42f;
    public float whirl;                // degrees round him so far, 0 when he isn't at it
    public float flat;                 // 0..1: how far the tail is out of its curl and stretched for it
    float whirling = -1;               // seconds into it, -1: not at it
    public void Whirl() { whirling = 0; }

    // which way the curl leans out behind him, in degrees: to his right, so that it is seen from behind too, unless a wall is there
    const float ownTurn = -42f;
    static readonly float[] turns = { ownTurn, 42, 0, -70, 70, -105, 105 };
    public float turn = ownTurn;
    float turnTo = ownTurn, turnSpeed, lookAgain;

    /// <summary>Swings the tail clear of the walls of both views at once, as it is the same tail in both.</summary>
    public void KeepClear(float dt, LemurRig a, LemurRig b)
    {
        if (dt <= 0) return;
        lookAgain -= dt;
        if (lookAgain <= 0 && whirling < 0) // in a whip he is turned round, and the tail out of its curl
        {
            lookAgain = 0.08f;
            float best = float.MaxValue, now = turnTo;
            foreach (float t in turns)
            {
                float cost = 100 * (a.InWalls(t) + b.InWalls(t)) + Mathf.Abs(t - ownTurn) + 0.4f * Mathf.Abs(t - now);
                if (cost < best) { best = cost; turnTo = t; }
                if (t == ownTurn && cost < 100 && now == ownTurn) break; // nothing in its way
            }
            if (turnTo == ownTurn && now != ownTurn) lookAgain = 0.3f;
        }
        turn = Mathf.SmoothDamp(turn, turnTo, ref turnSpeed, 0.09f, 2000, dt);
    }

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
