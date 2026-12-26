using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runs the levels: builds the one picked, puts the player back at its start after a fall, and draws the level
/// picker (Tab, or the Levels button at the top left). The game stands still while the picker is open.
/// Every level is built from Levels.cs; the Path placed in SampleScene only lends its material, physics settings and
/// place to the levels' pieces, and is replaced by level 1 at the start. A player standing on a piece that drifts
/// with q is carried along with it when they move in q (DriftOf, used by PlayerController).
/// </summary>
public class LevelManager : MonoBehaviour
{
    public static LevelManager singleton;
    public static bool MenuOpen { get { return singleton != null && singleton.menuOpen; } }

    public int current;
    bool menuOpen;
    bool ready;
    public bool Ready { get { return ready; } }
    readonly List<Entity> pieces = new List<Entity>();
    Material material;
    bool piecesKinematic = true, piecesUseGravity;
    Gems gems;                 // the gems of this level (Gems.cs)
    Balloon balloon;           // moored at the level's finish: it takes you to the next one (Balloon.cs)

    // after the finish line is reached: how long until the next level (or the picker, after the last one)
    bool finished, reachedFinish; // reachedFinish: this level's finish counts once, until a level is loaded
    float finishedLeft;
    const float finishPause = 5.5f; // the balloon ride fills it, and the card counts your gems meanwhile; Space or A flies on at once

    // the line at the top of the 3D view, and how long it stays (game time, so it waits while paused)
    string banner;
    string bannerTitle;
    float bannerLeft;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (singleton != null) return;
        var go = new GameObject("Level Manager");
        go.AddComponent<LevelManager>();
    }

    void Awake() { singleton = this; }

    IEnumerator Start()
    {
        // wait until the scene's own entities have made their shapes
        while (true)
        {
            Player p = Player();
            if (SceneRenderer.singleton != null && p != null && p.shape3 != null) break;
            yield return null;
        }
        yield return null;
        foreach (Entity e in FindObjectsOfType<Entity>())
        {
            if (e is Player || !e.isActiveAndEnabled || e.shape4 == null) continue;
            pieces.Add(e);
            if (material == null)
            {
                material = e.material;
                piecesKinematic = e.isKinematic;
                piecesUseGravity = e.useGravity;
            }
            if (e.shapeGenerator is Path4)
                foreach (Levels.Level level in Levels.all)
                    foreach (Levels.Piece piece in level.pieces)
                        if (piece.kind == "path")
                        {
                            piece.position = e.shapeGenerator.getPosition();
                            if (level.finish != null) level.finish.position = piece.position;
                        }
        }
        if (material == null) material = Player().material;
        // the scene's own path is only a template now: level 1 is built from Levels.cs like the others
        Load(0);
        ready = true;
    }

    // ------------------------------------------------------------------ riding pieces that drift with q

    readonly Dictionary<Entity, Vector3> drifting = new Dictionary<Entity, Vector3>();

    /// <summary>
    /// How far the piece with this collider (in either view) moves in x, y, z per unit of q (zero for one that stays put).
    /// PlayerController adds drift times the player's q speed to their 3D velocity while they stand on it.
    /// </summary>
    public static Vector3 DriftOf(Collider c)
    {
        if (singleton == null || c == null) return Vector3.zero;
        foreach (KeyValuePair<Entity, Vector3> kv in singleton.drifting)
            if (kv.Key != null && ((kv.Key.shape3 != null && kv.Key.shape3.meshCollider == c)
                                   || (kv.Key.shape2 != null && kv.Key.shape2.meshCollider == c))) return kv.Value;
        return Vector3.zero;
    }

    // the pieces of a carrying stone (Spire.cs): one stone all along q, in pieces that each drift their own way
    struct Link { public Vector3 drift; public float q0, q1; }
    readonly List<Link> carrying = new List<Link>();

    /// <summary>In a jump off a carrying stone: how it drifts at q, where you are by now, so that it takes you round with it.
    /// 'riding' is how it drifted (in x and z) where you were; anything else you jumped off keeps that.</summary>
    public static Vector3 DriftAlong(Vector3 riding, float q)
    {
        if (singleton == null || riding == Vector3.zero) return riding;
        bool on = false;
        Vector3 here = riding;
        foreach (Link l in singleton.carrying)
        {
            var flat = new Vector3(l.drift.x, 0, l.drift.z);
            on |= flat == riding;
            if (q > l.q0 && q <= l.q1) here = flat;
        }
        return on ? here : riding;
    }

    // ------------------------------------------------------------------ pieces that move by themselves, and hazards

    struct Mover { public Entity entity; public Levels.Piece piece; }
    readonly List<Mover> sweeping = new List<Mover>();
    readonly List<Mover> hazards = new List<Mover>();
    float levelTime; // game time since the level was loaded: stands still while paused or in the picker

    // a sweeping piece's place along q now
    float SweepQ(Levels.Piece piece)
    {
        Vector3 s = piece.sweep;
        return piece.position.q + s.x * Mathf.Sin(2 * Mathf.PI * levelTime / Mathf.Max(0.1f, s.y) + s.z);
    }

    void MoveSweepers()
    {
        foreach (Mover m in sweeping)
        {
            if (m.entity == null) continue;
            Vector4 at = m.piece.position;
            at.q = SweepQ(m.piece);
            m.entity.teleport(at);
        }
    }

    // ------------------------------------------------------------------ springs and loose stones (Spire.cs)

    class Springy { public Entity entity; public Levels.Piece piece; public float at = -10; public bool still; }
    readonly List<Springy> springs = new List<Springy>();

    class LooseStone { public Entity entity; public float since = -1; } // since you stood on it; -1: nobody did
    readonly List<LooseStone> looseStones = new List<LooseStone>();
    const float looseHold = 1f, looseFall = 0.7f, looseGone = 2.6f, looseRise = 0.3f; // seconds: shaking, dropping, away, coming back

    static bool Holds(Entity e, Collider a, Collider b)
    {
        return e != null && ((a != null && e.shape3 != null && e.shape3.meshCollider == a) || (b != null && e.shape2 != null && e.shape2.meshCollider == b));
    }

    /// <summary>If one of these is a spring, sets it off and says how high it throws you; 0: neither is.</summary>
    public static float TakeSpring(Collider under3, Collider under2)
    {
        if (singleton == null) return 0;
        foreach (Springy s in singleton.springs)
            if (Holds(s.entity, under3, under2)) { s.at = singleton.levelTime; return s.piece.spring; }
        return 0;
    }

    // a spring that was set off gives, shoots up and settles
    void MoveSprings()
    {
        foreach (Springy s in springs)
        {
            if (s.entity == null || s.entity.shape4 == null) continue;
            float t = levelTime - s.at, tall = t < 0.9f ? 1 - 0.75f * Mathf.Exp(-6 * t) * Mathf.Cos(19 * t) : 1;
            if (t >= 0.9f && s.still) continue; // scaling a collider costs time, so only while it moves
            s.still = t >= 0.9f;
            float wide = 1 + (1 - tall) * 0.35f;
            s.entity.shape3.transform.localScale = new Vector3(wide, tall, wide);
            s.entity.shape2.transform.localScale = new Vector3(wide, tall, 1);
        }
    }

    // a loose stone shakes under you, drops, stays away and comes back up into its place
    void MoveLoose(Vector4 me)
    {
        PlayerController pc = PlayerController.current;
        foreach (LooseStone s in looseStones)
        {
            if (s.entity == null || s.entity.shape4 == null) continue;
            if (s.since < 0)
            {
                if (pc == null || !Holds(s.entity, pc.Under3, pc.Under2)) continue;
                s.since = 0;
            }
            float before = s.since;
            s.since += Time.deltaTime;
            float t = s.since, back = looseHold + looseFall + looseGone;
            var at = Vector4.zero;
            if (t < looseHold)
            {
                float k = 0.02f + 0.05f * t / looseHold;
                at = new Vector4(k * Mathf.Sin(t * 61), -0.05f * t, k * Mathf.Sin(t * 47 + 1), 0);
            }
            else if (t < looseHold + looseFall)
            {
                if (before < looseHold) SetSolid(s.entity, false);
                float f = t - looseHold;
                at = new Vector4(0, -0.05f - 16 * f * f, 0, 0);
            }
            else if (t < back)
            {
                if (before < looseHold + looseFall) SetShown(s.entity, false);
                continue;
            }
            else if (t < back + looseRise)
            {
                if (before < back) SetShown(s.entity, true);
                float u = 1 - (t - back) / looseRise;
                at = new Vector4(0, -0.9f * u * u, 0, 0);
            }
            else { ResetLoose(s); continue; }
            s.entity.teleport(at);
        }
    }

    static void ResetLoose(LooseStone s)
    {
        s.since = -1;
        if (s.entity == null || s.entity.shape4 == null) return;
        s.entity.teleport(Vector4.zero);
        SetShown(s.entity, true);
        SetSolid(s.entity, true);
    }

    static void SetShown(Entity e, bool on) { e.shape3.meshRenderer.enabled = on; e.shape2.meshRenderer.enabled = on; }

    static void SetSolid(Entity e, bool on)
    {
        foreach (Shape3DRenderer part in new[] { e.shape3, e.shape2 })
        {
            if (part.meshCollider.enabled == on) continue;
            part.meshCollider.enabled = on;
            if (on) part.refreshCollider();
        }
    }

    // is the player touching a hazard? Plain 4D boxes: the hazard's own bounds where it is now, and the player's
    // half-size from its two bodies (x, y, z from the 3D one, q from the side one)
    bool TouchingHazard(Player p)
    {
        if (hazards.Count == 0 || p.shape3 == null || p.shape2 == null) return false;
        Vector4 at = p.getPosition();
        Vector3 e3 = p.shape3.meshCollider != null ? p.shape3.meshCollider.bounds.extents : Vector3.one * 0.25f;
        float eq = p.shape2.meshCollider != null ? p.shape2.meshCollider.bounds.extents.x : 0.25f;
        const float forgive = 0.8f; // a graze does not count
        foreach (Mover m in hazards)
        {
            if (m.entity == null) continue;
            Vector4 o = m.entity.getPosition();
            Mesh4 shape = ((LevelPiece)m.entity.shapeGenerator).shape;
            Vec4 lo, hi; Bounds4(shape, out lo, out hi);
            if (at.x + e3.x * forgive > lo.x + o.x && at.x - e3.x * forgive < hi.x + o.x &&
                at.y + e3.y * forgive > lo.y + o.y && at.y - e3.y * forgive < hi.y + o.y &&
                at.z + e3.z * forgive > lo.z + o.z && at.z - e3.z * forgive < hi.z + o.z &&
                at.q + eq * forgive > lo.q + o.q && at.q - eq * forgive < hi.q + o.q) return true;
        }
        return false;
    }

    static void Bounds4(Mesh4 m, out Vec4 lo, out Vec4 hi)
    {
        double x0 = double.MaxValue, y0 = double.MaxValue, z0 = double.MaxValue, q0 = double.MaxValue;
        double x1 = double.MinValue, y1 = double.MinValue, z1 = double.MinValue, q1 = double.MinValue;
        foreach (Vec4 v in m.verts)
        {
            x0 = System.Math.Min(x0, v.x); y0 = System.Math.Min(y0, v.y); z0 = System.Math.Min(z0, v.z); q0 = System.Math.Min(q0, v.q);
            x1 = System.Math.Max(x1, v.x); y1 = System.Math.Max(y1, v.y); z1 = System.Math.Max(z1, v.z); q1 = System.Math.Max(q1, v.q);
        }
        lo = new Vec4(x0, y0, z0, q0); hi = new Vec4(x1, y1, z1, q1);
    }

    // ------------------------------------------------------------------ waddlers, checkpoints and tips (Meadow.cs)

    // a waddler: its body, eyes and pupils (one entity each, moved together), where it walks, and once squashed how
    // long ago
    class Waddler
    {
        public Levels.Walker walk;
        public Entity[] parts;
        public float squashedAt = -1; // squashed or whipped away, -1: still up (Fell)
        public Vector4 knocked;       // whipped away by the tail: which way it flies (x, z, q); null when squashed
        public Vector3 at;
        public float q;      // walkers along q (Ridge.cs): where it is in q now
        public float face = 1; // and which way along q it faces: the side view's cube is mirrored for -1
        public float yaw;
        public bool shown = true;   // false: you are outside its Walker.qMin..qMax / zMin..zMax, so it is hidden
    }
    readonly List<Waddler> waddlers = new List<Waddler>();
    const float waddlerRadius = 0.62f, waddlerHeight = 1.05f;
    int checkpoint = -1;                 // the last one passed, -1: none yet (the start)
    readonly List<Entity> checkpointLights = new List<Entity>();
    readonly HashSet<Entity> rings = new HashSet<Entity>(); // the gold rings among them (Levels.Checkpoint.ring)
    static readonly Color ringOff = new Color(0.85f, 0.62f, 0.22f), ringOn = new Color(1f, 0.86f, 0.4f);
    readonly HashSet<int> tipsShown = new HashSet<int>();
    float climbedTo = float.NegativeInfinity; // on a climb, the highest ground you stood on since you were last put somewhere
    float safeUntil;                     // just after a respawn or a squash, bumps don't count

    static readonly Color waddlerSkin = new Color(0.86f, 0.38f, 0.5f), eyeWhite = new Color(1f, 0.95f, 0.88f),
        pupil = new Color(0.16f, 0.08f, 0.2f), lampOff = new Color(0.55f, 0.45f, 0.75f), lampOn = new Color(1f, 0.78f, 0.36f);

    // a waddler's shapes, its feet at the origin, facing +z: a squat dome, two eyes and their pupils, round in q
    static Mesh4[] WaddlerShapes()
    {
        Decor4.Station[] round = Decor4.Round(0, 0.55, 7, 0.15, 0, false);
        Mesh4 body = Decor4.Loft(new Vec4(0, 0, 0, 0), new double[] { 0, 0.12, 0.45, 0.8, 1.0, 1.05 },
                                 new double[] { 0.45, 0.6, 0.62, 0.5, 0.28, 0.06 }, round, 12);
        // the eyes are as deep in q as the body, so they show even a little off its middle
        Decor4.Station[] deep = Decor4.Round(0, 0.5, 7, 0.3, 0, false);
        Mesh4 eyes = Mesh4.Combine(Decor4.Ball(new Vec4(-0.2, 0.68, 0.42, 0), 0.17, 8, 5, 0, deep),
                                   Decor4.Ball(new Vec4(0.2, 0.68, 0.42, 0), 0.17, 8, 5, 0, deep));
        Mesh4 pupils = Mesh4.Combine(Decor4.Ball(new Vec4(-0.19, 0.69, 0.56, 0), 0.075, 6, 4, 0, deep),
                                     Decor4.Ball(new Vec4(0.19, 0.69, 0.56, 0), 0.075, 6, 4, 0, deep));
        return new[] { body, eyes, pupils };
    }

    // a walker along q (Ridge.cs) also has an eye at the front of it in q, for the side view: there the slice is
    // through its middle in x and z, where the 3D eyes are not
    static Mesh4[] SideEyeShapes()
    {
        return new[] { Decor4.Ball(new Vec4(0, 0.55, 0, 0.42), 0.17, 8, 5), Decor4.Ball(new Vec4(0, 0.57, 0, 0.52), 0.075, 6, 4) };
    }

    // and its body is a dome in q too (its height shrinks towards its ends in q), so the side view shows a dome, not a box
    static Mesh4 DomeInQ()
    {
        return Decor4.Loft(new Vec4(0, 0, 0, 0), new double[] { 0, 0.12, 0.45, 0.8, 1.0, 1.05 },
                           new double[] { 0.45, 0.6, 0.62, 0.5, 0.28, 0.06 }, Decor4.Round(0, 0.6, 9, 0.15), 12);
    }

    void SpawnWaddlers(Levels.Level level)
    {
        if (level.walkers == null) return;
        Mesh4[] shapes = WaddlerShapes();
        Color[] colors = { waddlerSkin, eyeWhite, pupil };
        string[] names = { "Waddler", "Waddler's eyes", "Waddler's pupils" };
        foreach (Levels.Walker w in level.walkers)
        {
            int n = w.alongQ ? 5 : 3;
            var wd = new Waddler { walk = w, parts = new Entity[n] };
            Mesh4[] side = w.alongQ ? SideEyeShapes() : null;
            for (int i = 0; i < n; i++)
            {
                int k = i < 3 ? i : i - 2; // the side eye is eye white and pupil again
                var piece = new Levels.Piece { name = i == 0 ? w.name : names[k], kind = "waddler", solid = false, color = colors[k] };
                Mesh4 shape = i >= 3 ? side[i - 3] : i == 0 && w.alongQ ? DomeInQ() : shapes[i];
                wd.parts[i] = Spawn(piece, DecorMaterial(colors[k]), false, shape);
            }
            waddlers.Add(wd);
        }
    }

    // where a waddler is now: back and forth between its ends, easing at each turn, bobbing and rocking as it waddles
    void MoveWaddlers(Vector4 me)
    {
        float q = me.q;
        foreach (Waddler w in waddlers)
        {
            if (w.parts[0] == null) continue;
            // each stretch's own enemies (Switchback.cs): hidden while you are elsewhere
            bool inArea = me.q >= w.walk.qMin && me.q <= w.walk.qMax && me.z >= w.walk.zMin && me.z <= w.walk.zMax;
            if (inArea != w.shown) { w.shown = inArea; if (w.squashedAt < 0) SetActive(w, inArea); }
            if (gems != null) gems.Show(waddlers.IndexOf(w), w.shown);
            if (!w.shown) continue;
            Vector3 a = w.walk.from, b = w.walk.to;
            if (w.walk.alongQ) { a = new Vector3(w.walk.q0, w.walk.from.y, 0); b = new Vector3(w.walk.q1, w.walk.from.y, 0); }
            float len = Mathf.Max(0.1f, Vector3.Distance(a, b));
            float u = levelTime * w.walk.speed / len + w.walk.phase * 2;
            float leg = Mathf.Repeat(u, 2f);
            float t = leg < 1 ? leg : 2 - leg;
            t = t * t * (3 - 2 * t);
            Vector3 dir = (leg < 1 ? b - a : a - b).normalized;
            float step = levelTime * 9f + w.walk.phase * 20;
            float squash = 1, wide = 1, roll = 6f * Mathf.Sin(step), bob = 0.06f * Mathf.Abs(Mathf.Sin(step));
            Vector4 fly = new Vector4(0, 0, 0, 0);
            float spin = 0;
            if (w.squashedAt >= 0 && w.knocked != null)
            {
                // whipped away: it tumbles off in an arc and is gone, small at the end
                float since = levelTime - w.squashedAt;
                if (since > knockTime) { SetActive(w, false); continue; }
                fly = w.knocked * knockSpeed * since;
                bob = 6.5f * since - 9f * since * since;
                spin = 1100f * since; roll = 500f * since;
                squash = wide = Mathf.SmoothStep(0, 1, (knockTime - since) / 0.25f);
            }
            else if (w.squashedAt >= 0)
            {
                float since = levelTime - w.squashedAt;
                if (since > 0.45f) { SetActive(w, false); continue; }
                squash = Mathf.Lerp(0.18f, 0.12f, since / 0.45f); wide = 1.45f; roll = 0; bob = 0;
            }
            else
            {
                if (w.walk.alongQ)
                {
                    // it walks in q and faces the 3D camera (which looks along +z here); the side view sees it walk
                    Vector3 p = Vector3.Lerp(a, b, t);
                    w.q = p.x; w.at = new Vector3(me.x, p.y, me.z); w.face = dir.x >= 0 ? 1 : -1; w.yaw = 180;
                }
                else
                {
                    w.at = Vector3.Lerp(a, b, t);
                    w.yaw = Mathf.MoveTowardsAngle(w.yaw, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 540 * Time.deltaTime);
                }
            }
            if (w.walk.alongQ && w.squashedAt >= 0) w.at = new Vector3(me.x, w.at.y, me.z);
            Quaternion turn = Quaternion.Euler(0, w.yaw + spin, 0) * Quaternion.Euler(0, 0, roll);
            float wq = w.walk.alongQ ? w.q : q;
            if (gems != null) gems.Wear(waddlers.IndexOf(w), new Vector3(w.at.x, w.at.y + bob, w.at.z) + turn * new Vector3(0, waddlerHeight + 0.22f, 0), wq);
            for (int i = 0; i < w.parts.Length; i++)
            {
                Entity e = w.parts[i];
                e.teleport(new Vector4(w.at.x + fly.x, w.at.y + bob, w.at.z + fly.z, wq + fly.q));
                if (e.shape3 != null) { e.shape3.transform.rotation = turn; e.shape3.transform.localScale = new Vector3(wide, squash, wide); }
                if (e.shape2 != null)
                {
                    e.shape2.transform.localScale = new Vector3(wide * w.face, squash, 1);
                    // the side view's slices are all as deep as each other: eyes a hair nearer its camera, pupils nearer still
                    if (w.walk.alongQ && i >= 3) e.shape2.transform.position += new Vector3(0, 0, -0.02f * (i - 2));
                }
            }
        }
    }

    /// <summary>The waddlers about you that are still up, each as [x, y, z, q] (Squench's "where", for scripts that play).</summary>
    public string WaddlersNow()
    {
        var all = new List<string>();
        foreach (Waddler w in waddlers)
            if (w.shown && w.squashedAt < 0)
                all.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[{0:0.###},{1:0.###},{2:0.###},{3:0.###}]", w.at.x, w.at.y, w.at.z, w.q));
        return string.Join(",", all.ToArray());
    }

    static void SetActive(Waddler w, bool on)
    {
        foreach (Entity e in w.parts)
            if (e != null && e.shape4 != null) e.shape4.gameObject.SetActive(on);
    }

    const float whipReach = 1.75f;       // from you to a waddler's middle, about as far as the stretched tail's tip
    const float knockTime = 0.6f, knockSpeed = 7f;

    // a waddler is beaten, squashed or whipped: the one place where that happens
    void Fell(Waddler w)
    {
        w.squashedAt = levelTime;
        if (gems != null) gems.Drop(waddlers.IndexOf(w));
    }

    // your tail whips round (PlayerController.Whipping): every waddler it reaches flies off, in x and z all round you, or along
    // q for the ones that walk there. No bounce: that is what landing on a head is for
    void TailWhip(Player p)
    {
        Vector4 at = p.getPosition();
        float feet = at.y - p.shape3.meshCollider.bounds.extents.y;
        foreach (Waddler w in waddlers)
        {
            if (w.squashedAt >= 0 || !w.shown || feet > w.at.y + waddlerHeight || feet < w.at.y - 0.9f) continue;
            Vector4 away = w.walk.alongQ ? new Vector4(0, 0, 0, w.q - at.q) : new Vector4(w.at.x - at.x, 0, w.at.z - at.z, 0);
            if (away.magnitude > whipReach || !PlayerController.current.TailPast(away, w.walk.alongQ)) continue; // it flies when the tail gets to it
            w.knocked = away.magnitude > 0.01f ? away.normalised : new Vector4(0, 0, w.walk.alongQ ? 0 : 1, w.walk.alongQ ? 1 : 0);
            Fell(w);
        }
    }

    // landing on a waddler from above squashes it and bounces you; touching one any other way sends you back
    void TouchWaddlers(Player p)
    {
        if (waddlers.Count == 0 || p.shape3 == null || p.shape3.meshCollider == null) return;
        Vector4 at = p.getPosition();
        Vector3 e = p.shape3.meshCollider.bounds.extents;
        float bottom = at.y - e.y, top = at.y + e.y;
        float vy = PlayerController.current != null ? PlayerController.current.VerticalSpeed : 0;
        if (PlayerController.current != null && PlayerController.current.Whipping) TailWhip(p);
        foreach (Waddler w in waddlers)
        {
            if (w.squashedAt >= 0 || !w.shown) continue;
            if (w.walk.alongQ)
            {
                // only q and height count: it keeps to your x and z
                float eq = p.shape2 != null && p.shape2.meshCollider != null ? p.shape2.meshCollider.bounds.extents.x : e.x;
                if (Mathf.Abs(at.q - w.q) > waddlerRadius + eq * 0.85f) continue;
            }
            else
            {
                float dx = at.x - w.at.x, dz = at.z - w.at.z;
                float reach = waddlerRadius + Mathf.Max(e.x, e.z) * 0.85f;
                if (dx * dx + dz * dz > reach * reach) continue;
            }
            float head = w.at.y + waddlerHeight;
            if (bottom > head + 0.05f || top < w.at.y + 0.1f) continue; // above or below it
            if (vy <= 0.5f && bottom > head - 0.55f)
            {
                Fell(w);
                safeUntil = Time.time + 0.4f;
                if (PlayerController.current != null) PlayerController.current.Bounce();
                continue;
            }
            if (bottom > head - 0.3f || Time.time < safeUntil) continue; // a graze over its head while rising
            if (PlayerController.current != null && PlayerController.current.Whipping) continue; // the tail is on its way to it
            Respawn("Bumped!", "Land on their heads, or whip them with your tail");
            return;
        }
    }

    // the checkpoints: a lantern on a post at the left of the way, violet until you pass it, then gold
    void SpawnCheckpoints(Levels.Level level)
    {
        checkpointLights.Clear();
        rings.Clear();
        followingLanterns.Clear();
        if (level.checkpoints == null) return;
        foreach (Levels.Checkpoint c in level.checkpoints)
        {
            if (c.ring)
            {
                // a gold ring on the ground (Switchback.cs): a gold disc with a grass disc in it, both round in q, so
                // the 3D view shows a ring and the side view a strip, gold at both ends
                Vec4 at = new Vec4(c.at.x, c.at.y - 2, c.at.z, c.at.q);
                var inner = new Levels.Piece { name = c.name + " (middle)", kind = "checkpoint", color = Dusk.grass, decoration = true, solid = false,
                    shape = () => Decor4.Loft(at, new[] { 0.03, 0.125 }, new[] { 1.0, 1.0 }, Decor4.Round(at.q, 1.45, 9, 0.3, 0, false), 20) };
                var gold = new Levels.Piece { name = c.name, kind = "checkpoint", solid = false,
                    shape = () => Decor4.Loft(at, new[] { 0.03, 0.1 }, new[] { 1.55, 1.55 }, Decor4.Round(at.q, Levels.Checkpoint.ringRadius, 9, 0.3, 0, false), 24) };
                Spawn(inner, DecorMaterial(Dusk.grass), false);
                Entity ge = Spawn(gold, LookMaterial("gold", ringOff), false);
                checkpointLights.Add(ge);
                rings.Add(ge);
                continue;
            }
            if (c.alongQ)
            {
                // a lantern at one q that keeps to your x and z (MoveLanterns), so the side view always shows it
                var qpost = new Levels.Piece { name = c.name + " (post)", kind = "checkpoint", color = Dusk.bark, decoration = true, solid = false,
                    shape = () => Decor4.Loft(new Vec4(0, 0, 0, 0), new[] { 0.0, 2.1 }, new[] { 0.1, 0.07 }, Decor4.Round(0, 0.12, 5, 0.6, 0, false), 6) };
                var qlamp = new Levels.Piece { name = c.name, kind = "checkpoint", solid = false,
                    shape = () => Decor4.Shard(new Vec4(0, 2.55, 0, 0), 0.9, 0.26, Decor4.Round(0, 0.26, 7, 0.3, 0, false)) };
                Entity pe = Spawn(qpost, LookMaterial("bark", Dusk.bark), false);
                Entity le = Spawn(qlamp, LookMaterial("shard", lampOff), false);
                checkpointLights.Add(le);
                followingLanterns.Add(new KeyValuePair<Levels.Checkpoint, Entity[]>(c, new[] { pe, le }));
                continue;
            }
            float x = c.ledge ? c.lamp.x : c.at.x - c.halfWidth + 1.2f, z = c.ledge ? c.lamp.y : c.at.z + 0.5f, y = c.ledge ? c.at.y - 2 : 4;
            float q0 = c.q0, q1 = c.q1; // only over its bed: nothing hangs over a gap
            var post = new Levels.Piece { name = c.name + " (post)", kind = "checkpoint", color = Dusk.bark, decoration = true, solid = false,
                shape = () => Decor4.Loft(new Vec4(x, y, z, 0), new[] { 0.0, 2.1 }, new[] { 0.1, 0.07 }, Decor4.Along(q0, q1, 2), 6) };
            Spawn(post, LookMaterial("bark", Dusk.bark), false);
            var lamp = new Levels.Piece { name = c.name, kind = "checkpoint", solid = false,
                shape = () => Decor4.Shard(new Vec4(x, y + 2.55, z, 0), 0.9, 0.26, Decor4.Along(q0, q1, 9)) };
            checkpointLights.Add(Spawn(lamp, LookMaterial("shard", lampOff), false));
        }
    }

    readonly List<KeyValuePair<Levels.Checkpoint, Entity[]>> followingLanterns = new List<KeyValuePair<Levels.Checkpoint, Entity[]>>();
    const float lanternBehind = 1f; // a lantern along q stands this far before its checkpoint, so you never respawn inside it

    void MoveLanterns(Vector4 me)
    {
        foreach (var l in followingLanterns)
            foreach (Entity e in l.Value)
                if (e != null) e.teleport(new Vector4(me.x, l.Key.at.y - 2, me.z, l.Key.at.q - lanternBehind));
    }

    // arrows pointing the way in the side view (WayArrows.cs): two parts each, the cream arrow and its plum edge
    readonly List<KeyValuePair<WayArrow, Entity[]>> arrows = new List<KeyValuePair<WayArrow, Entity[]>>();

    void SpawnArrows(Levels.Level level)
    {
        arrows.Clear();
        if (level.arrows == null) return;
        foreach (WayArrow a in level.arrows)
        {
            var fill = new Levels.Piece { name = "Arrow showing the way", kind = "arrow", solid = false, decoration = true };
            var edge = new Levels.Piece { name = "Arrow showing the way (edge)", kind = "arrow", solid = false, decoration = true };
            arrows.Add(new KeyValuePair<WayArrow, Entity[]>(a, new[] {
                Spawn(fill, WayArrow.FillMaterial, false, WayArrow.Shape(0)), Spawn(edge, WayArrow.EdgeMaterial, false, WayArrow.Shape(0.085)) }));
        }
    }

    void MoveArrows(Vector4 me)
    {
        foreach (var a in arrows)
            for (int i = 0; i < a.Value.Length; i++) a.Key.Place(a.Value[i], i == 1, me, levelTime);
    }

    void CheckCheckpoints(Levels.Level level, Player p) { CheckCheckpointsAt(level, p.getPosition()); }

    void CheckCheckpointsAt(Levels.Level level, Vector4 at)
    {
        if (level.checkpoints == null) return;
        for (int i = checkpoint + 1; i < level.checkpoints.Length; i++)
        {
            if (!level.checkpoints[i].Reached(at)) continue;
            checkpoint = i;
            for (int k = 0; k <= i && k < checkpointLights.Count; k++)
            {
                Entity lamp = checkpointLights[k];
                if (lamp == null || lamp.shape3 == null) continue;
                Material lit = rings.Contains(lamp) ? LookMaterial("gold", ringOn) : LookMaterial("shard", lampOn);
                lamp.shape3.meshRenderer.material = lit; lamp.shape2.meshRenderer.material = lit;
            }
            bannerTitle = "Checkpoint!";
            banner = level.checkpoints[i].tip ?? "You'll come back here if you fall";
            bannerLeft = level.climb != null ? 6f : 3.5f; // on a climb it says what is new in the next stretch
        }
    }

    void CheckTips(Levels.Level level, Player p)
    {
        if (level.tips == null) return;
        Vector4 at = p.getPosition();
        for (int i = 0; i < level.tips.Length; i++)
        {
            Levels.Tip t = level.tips[i];
            float dx = at.x - t.x, dz = at.z - t.z;
            if (Mathf.Abs(at.y - t.y) > t.tall) continue; // never so when it has no height of its own (NaN)
            if (dx * dx + dz * dz > t.radius * t.radius) continue;
            if (tipsShown.Contains(i))
            {
                if (t.stays && (bannerTitle == t.title || bannerLeft <= 0)) { bannerTitle = t.title; banner = t.text; bannerLeft = Mathf.Max(bannerLeft, 0.8f); }
                continue;
            }
            tipsShown.Add(i);
            bannerTitle = t.title; banner = t.text; bannerLeft = 4.5f;
        }
    }

    /// <summary>Where a fall or a bump puts you back: the last checkpoint passed, or the level's start.</summary>
    public Vector4 RespawnPoint()
    {
        Levels.Level level = Levels.all[current];
        Vector4 at = checkpoint >= 0 && level.checkpoints != null ? level.checkpoints[checkpoint].at : level.start;
        return new Vector4(at.x, at.y, at.z, at.q);
    }

    /// <summary>For Squench's moments: as though checkpoint n (1 is the first) had just been passed, and you were put
    /// back there.</summary>
    public void StartAtCheckpoint(int n)
    {
        Levels.Level level = Levels.all[current];
        if (level.checkpoints == null || n < 1) return;
        n = Mathf.Min(n, level.checkpoints.Length);
        Player p = Player();
        if (p != null) CheckCheckpointsAt(level, level.checkpoints[n - 1].at);
        if (p != null) p.teleport(RespawnPoint());
    }

    /// <summary>For Squench's moments: standing 'before' units in front of the level's balloon, on the way to it.</summary>
    public void StartAtGoal(float before)
    {
        Levels.Level level = Levels.all[current];
        Player p = Player();
        if (level.finish == null || p == null) return;
        CameraRoutes.Point[] way = CameraRoutes.Route(level);
        CameraRoutes.Point end = way[way.Length - 1];
        Vector4 at = level.finish.Mooring(level.finish.alongQ ? level.start : new Vector4(end.x, 0, end.z, end.q));
        if (level.finish.alongQ) at.q -= before;
        else
        {
            float yaw = 0, pitch, distance;
            CameraRoutes.At(level, at.x, at.z, at.q, ref yaw, out pitch, out distance);
            at.x -= before * Mathf.Sin(yaw * Mathf.Deg2Rad);
            at.z -= before * Mathf.Cos(yaw * Mathf.Deg2Rad);
        }
        // not right at the end of the ground in q
        float lo = (float)level.finish.from.q, hi = (float)level.finish.to.q;
        if (!level.finish.alongQ) at.q = Mathf.Clamp(at.q, Mathf.Min(lo, hi) + 0.5f, Mathf.Max(lo, hi) - 0.5f);
        at.y += 0.3f;
        p.teleport(at);
    }

    /// <summary>For Squench's moments and test plays: right at this spot, say halfway up the tower.</summary>
    public void StartAt(Vector4 at)
    {
        Player p = Player();
        if (p != null) p.teleport(at);
    }

    /// <summary>For Tools/gem-bot.mjs: there at once, without building the level anew, with every gem and waddler back.</summary>
    public void PutAt(Vector4 at)
    {
        ReviveWaddlers();
        if (gems != null) gems.PutBack();
        StartAt(at);
    }

    // every squashed waddler is back on its walk (the owner's word: dying brings back the enemies you killed)
    void ReviveWaddlers()
    {
        foreach (Waddler w in waddlers)
        {
            if (w.squashedAt < 0) continue;
            w.squashedAt = -1;
            w.knocked = null;
            SetActive(w, w.shown);
        }
    }

    void Respawn(string title, string text)
    {
        Player p = Player();
        if (p == null) return;
        p.teleport(RespawnPoint());
        Respawns++;
        ReviveWaddlers();
        if (gems != null && gems.GoBack()) text += ", and the gem flew back";
        foreach (LooseStone s in looseStones) if (s.since >= 0) ResetLoose(s);
        Levels.Level level = Levels.all[current];
        bannerTitle = title;
        banner = checkpoint >= 0 ? text + ". Back to the checkpoint" : text + ". Back to the start";
        bannerLeft = 2.5f;
        if (level.climb != null)
        {
            // on a climb every stretch asks something else of you: say again what this one does
            banner = checkpoint >= 0 ? level.checkpoints[checkpoint].tip : level.hint;
            bannerLeft = 4f;
            tipsShown.Clear(); // and what the places on it say
            climbedTo = float.NegativeInfinity;
        }
        safeUntil = Time.time + 1f;
    }

    // for scripts that play the game through Squench's link ("where")
    public int CheckpointsPassed { get { return checkpoint + 1; } }
    public bool ReachedFinish { get { return reachedFinish; } }
    public Gems Gems { get { return gems; } }
    public int Respawns { get; private set; } // falls and bumps since the game started

    static Player Player() { return SceneRenderer.singleton != null ? SceneRenderer.singleton.cameraEntity : null; }

    void Update()
    {
        if (!ready) return;
        Player who = Player();
        if (who != null)
        {
            Shader.SetGlobalFloat("_PlayerQ", who.getPosition().q); // the dusk sky and looks shift with q
            // and on a climb with your height: dusk at its foot, night and stars at its top
            Levels.Climb climb = Levels.all[current].climb;
            float up = climb != null ? Mathf.Clamp01((who.getPosition().y - climb.bottom) / (climb.top - climb.bottom)) : 0;
            Shader.SetGlobalFloat("_Climbed", up);
            Shader.SetGlobalColor("_HazeColor", Color.Lerp(new Color(0.86f, 0.6f, 0.72f), new Color(0.4f, 0.34f, 0.66f), up));
        }
        if (SquenchLink.IsPaused) return;

        if (Input.GetKeyDown(KeyCode.Tab)) SetMenu(!menuOpen);
        else if (Pad.MenuPressed) { padPicking = true; SetMenu(!menuOpen); }
        else if (menuOpen && (Input.GetKeyDown(KeyCode.Escape) || Pad.BackPressed)) SetMenu(false);
        else if (menuOpen) PadPick();
        if (menuOpen) return;

        if (bannerLeft > 0) bannerLeft -= Time.deltaTime;
        levelTime += Time.deltaTime;
        MoveSweepers();
        MoveSprings();
        Player me = Player();
        if (me != null) MoveLoose(me.getPosition());
        if (me != null) { MoveWaddlers(me.getPosition()); MoveLanterns(me.getPosition()); MoveArrows(me.getPosition()); }
        if (balloon != null && me != null && !finished) balloon.Wait(me.getPosition(), levelTime);
        if (gems != null && me != null) gems.Update(me.getPosition(), PlayerController.current != null && PlayerController.current.Grounded, Time.deltaTime);
        if (gemTip && bannerLeft <= 0) { gemTip = false; bannerTitle = "A gem!"; banner = "Find them all: the balloon counts them at the end"; bannerLeft = 4.5f; }

        if (finished)
        {
            cardAge += Time.deltaTime;
            if (finishPause - finishedLeft < rideHeldAt) finishedLeft -= Time.deltaTime;
            if ((Input.GetKeyDown(KeyCode.Space) || Pad.JumpPressed) && cardAge > 0.7f)
            {
                if (cardAge < CardCounted) cardAge = CardCounted; // the first press only skips the counting
                else finishedLeft = 0;
            }
            if (balloon != null && finishedLeft > 0) balloon.Ride(finishPause - finishedLeft, levelTime);
            if (finishedLeft <= 0)
            {
                finished = false;
                if (current + 1 < Levels.all.Length) Load(current + 1);
                else
                {
                    Load(current); // behind the picker you are back at this level's start, not up in the sky
                    SetMenu(true);
                }
            }
            return;
        }

        Player p = Player();
        Levels.Finish finish = Levels.all[current].finish;
        if (p != null && finish != null && !reachedFinish && finish.Reached(p.getPosition()))
        {
            finished = reachedFinish = true;
            finishedLeft = finishPause;
            bannerLeft = 0; gemTip = false; // the card takes the place of any message
            cardAge = 0; rideHeldAt = float.PositiveInfinity;
            if (gems != null) gems.Finish();
            if (balloon != null) balloon.Begin(p.getPosition());
            return;
        }
        if (p != null && TouchingHazard(p))
        {
            Respawn("Burnt!", "Ouch");
            return;
        }
        // on a climb you never fall far: a little under the last checkpoint you are put back on it
        Levels.Climb up4 = Levels.all[current].climb;
        float lowest = up4 != null && checkpoint >= 0 ? RespawnPoint().y - 2 - up4.catchBelow : Levels.all[current].fallLimit;
        if (p != null && p.getPosition().y < lowest)
        {
            Respawn("Fell off!", "Mind the gaps");
            return;
        }
        // and before the first one you are not left at the foot, maybe at a q where no way up begins
        if (p != null && up4 != null && checkpoint < 0 && PlayerController.current != null && PlayerController.current.Grounded)
        {
            float ground = p.getPosition().y - 0.15f;
            climbedTo = Mathf.Max(climbedTo, ground);
            if (climbedTo >= up4.fellFrom && ground <= up4.fellTo) { Respawn("Fell off!", "Mind the gaps"); return; }
        }
        if (p != null)
        {
            TouchWaddlers(p);
            CheckCheckpoints(Levels.all[current], p);
            CheckTips(Levels.all[current], p);
        }
    }

    public void SetMenu(bool open)
    {
        if (open == menuOpen) return;
        menuOpen = open;
        Time.timeScale = open ? 0f : 1f;
        if (open) menuPick = current;
        else padPicking = false;
    }

    // a controller in the picker (Pad): up/down moves a gold frame over the levels and the back button, A takes it
    int menuPick;            // 0..levels-1, or Levels.all.Length for "Back to the game"
    bool padPicking;         // the frame shows once a controller is used in the picker

    void PadPick()
    {
        int step = Pad.MenuStep;
        if (step != 0)
        {
            padPicking = true;
            menuPick = (menuPick + step + Levels.all.Length + 1) % (Levels.all.Length + 1);
        }
        if (Pad.ChoosePressed)
        {
            padPicking = true;
            if (menuPick < Levels.all.Length) Load(menuPick); else SetMenu(false);
        }
    }

    void PickFrame(Rect[] buttons, Rect back)
    {
        if (!padPicking) return;
        Rect r = menuPick < buttons.Length ? buttons[menuPick] : back;
        float t = 3 * Scale();
        Color was = GUI.color;
        GUI.color = new Color(1f, 0.82f, 0.35f, 1f); // gold, like the checkpoint rings
        GUI.DrawTexture(new Rect(r.x - t, r.y - t, r.width + 2 * t, t), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x - t, r.yMax, r.width + 2 * t, t), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x - t, r.y, t, r.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.xMax, r.y, t, r.height), Texture2D.whiteTexture);
        GUI.color = was;
    }

    public void Load(int index)
    {
        if (PlayerController.current != null) PlayerController.current.EndRide(); // also when picked in mid-ride
        if (balloon != null) balloon.Remove();
        balloon = null;
        foreach (Entity e in pieces)
        {
            if (e == null) continue;
            SceneRenderer.unregisterEntity(e);
            if (e.shape4 != null) Destroy(e.shape4.gameObject);
            Destroy(e.gameObject);
        }
        pieces.Clear();
        drifting.Clear();
        carrying.Clear();
        sweeping.Clear();
        hazards.Clear();
        springs.Clear();
        looseStones.Clear();
        waddlers.Clear();
        tipsShown.Clear();
        climbedTo = float.NegativeInfinity;
        checkpoint = -1;
        levelTime = 0;

        Levels.Level level = Levels.all[index];
        foreach (Levels.Piece piece in level.pieces)
        {
            string look = piece.look; Color? tint = piece.color;
            AutoLook(level, piece, ref look, ref tint);
            Material mat = look != null ? LookMaterial(look, tint ?? Color.white)
                         : piece.color.HasValue ? DecorMaterial(piece.color.Value) : material;
            // a solid decoration made of separate parts (a crystal cluster, a chair, a person) gets one entity per
            // part: colliders are convex, so one collider round all of them would fill the gaps between them
            Mesh4 shape = piece.shape();
            Mesh4[] parts = piece.solid && piece.decoration && !piece.asDrawn ? shape.Parts() : new[] { shape };
            foreach (Mesh4 part in parts)
            {
                Entity e = Spawn(piece, mat, piece.solid, part);
                if (piece.drift != Vector3.zero) drifting[e] = piece.drift;
                if (piece.kind == "carrying-stone")
                {
                    var l = new Link { drift = piece.drift, q0 = float.MaxValue, q1 = float.MinValue };
                    foreach (Vec4 v in part.verts) { l.q0 = Mathf.Min(l.q0, (float)v.q); l.q1 = Mathf.Max(l.q1, (float)v.q); }
                    if (piece.drift != Vector3.zero) carrying.Add(l);
                }
                if (piece.sweep != Vector3.zero) sweeping.Add(new Mover { entity = e, piece = piece });
                if (piece.spring > 0) springs.Add(new Springy { entity = e, piece = piece });
                if (piece.loose) looseStones.Add(new LooseStone { entity = e });
                if (piece.hazard) hazards.Add(new Mover { entity = e, piece = piece });
            }
        }
        gems = new Gems(level, name => Spawn(new Levels.Piece { name = name, kind = "gem", solid = false, decoration = true }, Gems.Material, false, Gems.Vessel));
        gems.First += () =>
        {
            if (Gems.EverCounted) return; // whoever finished a level knows what they are for
            gemTip = true; bannerLeft = Mathf.Min(bannerLeft, 2.5f);
        };
        gemTip = false;
        SpawnFinish(level);
        SpawnWaddlers(level);
        SpawnCheckpoints(level);
        SpawnArrows(level);
        ApplySky(level);
        finished = reachedFinish = false;
        current = index;
        Player().teleport(level.start);
        ShowBanner(index);
        SetMenu(false);
    }

    Entity Spawn(Levels.Piece piece, Material mat, bool solid, Mesh4 shape = null)
    {
        var go = new GameObject(piece.name);
        var gen = go.AddComponent<LevelPiece>();
        gen.displayName = piece.name;
        gen.kind = piece.kind;
        gen.solid = solid;
        gen.decoration = piece.decoration;
        gen.asDrawn = piece.asDrawn;
        gen.shape = shape ?? piece.shape();
        gen.x = piece.position.x; gen.y = piece.position.y; gen.z = piece.position.z; gen.q = piece.position.q;
        var e = go.AddComponent<Entity>();
        e.shapeGenerator = gen;
        e.material = mat;
        e.isKinematic = true;
        e.useGravity = false;
        if (solid) { e.isKinematic = piecesKinematic; e.useGravity = piecesUseGravity; }
        pieces.Add(e);
        return e;
    }

    // the finish: a balloon whose parts are pieces like any other, moved by Balloon.cs
    void SpawnFinish(Levels.Level level)
    {
        if (level.finish == null) return;
        balloon = new Balloon(level.finish, (name, shape, mat) =>
            Spawn(new Levels.Piece { name = name, kind = "finish", solid = false, decoration = true }, mat, false, shape),
            DecorMaterial);
        balloon.Wait(level.start, 0);
    }

    /// <summary>Levels written before the dusk look (the drifting islands, the garden) get it by what each piece is:
    /// plain ground and stones become grass over rock, trees leaves and bark, crystals glass. Anything else with a
    /// colour keeps the Decor shader, which paints in the same hand.</summary>
    void AutoLook(Levels.Level level, Levels.Piece piece, ref string look, ref Color? tint)
    {
        if (look != null || level.sky != "dusk") return;
        if (!piece.color.HasValue && (piece.kind == "stone" || piece.kind == "island" || piece.kind == "shuttle"))
        { look = "isle"; tint = Dusk.grass; return; } // their tops are at 4, where the isle look puts its grass
        if (!piece.color.HasValue) return;
        Color c = piece.color.Value;
        if (piece.kind == "tree") look = c.g > c.r * 1.3f && c.g > c.b ? "foliage" : "bark";
        else if (piece.kind == "crystal") look = "glow";
    }

    // decorations (Garden.cs): one material per colour, with the Decor shader (in Resources, so it is in the build)
    readonly Dictionary<Color, Material> decorMaterials = new Dictionary<Color, Material>();

    Material DecorMaterial(Color color)
    {
        Material m;
        if (decorMaterials.TryGetValue(color, out m)) return m;
        Shader shader = Shader.Find("Fordyland/Decor") ?? Shader.Find("Unlit/Color");
        m = new Material(shader) { color = color };
        decorMaterials[color] = m;
        return m;
    }

    // ------------------------------------------------------------------ looks (Dusk.cs: level 1's floating islands)

    readonly Dictionary<string, Material> lookMaterials = new Dictionary<string, Material>();

    /// <summary>
    /// A material for one of the looks in Assets/Resources/Shaders, tinted by 'color':
    /// isle and moss (Isle: grass on top, strata on the sides; moss adds glowing runes), farisle (the same, for sky
    /// islands, whose tops move), foliage and bark (Foliage: soft banded light; foliage sways in the wind), glow, shard
    /// and moon (Glow: pulsing light with a bright rim; shards bob).
    /// </summary>
    public Material LookMaterial(string look, Color color)
    {
        string key = look + "/" + color;
        // "isle@22.9": the isle look for ground whose top is at that height (a climb has ledges at every height)
        float top = float.NaN;
        int mark = look.IndexOf('@');
        if (mark > 0) { top = float.Parse(look.Substring(mark + 1), System.Globalization.CultureInfo.InvariantCulture); look = look.Substring(0, mark); }
        Material m;
        if (lookMaterials.TryGetValue(key, out m)) return m;
        string shader = look == "isle" || look == "moss" || look == "farisle" || look == "rune" || look == "spire" ? "Fordyland/Isle"
                      : look == "foliage" || look == "bark" ? "Fordyland/Foliage" : "Fordyland/Glow";
        m = new Material(Shader.Find(shader) ?? Shader.Find("Unlit/Color")) { color = color };
        if (look == "glow") m.SetFloat("_Glass", 1); // crystals are see-through, each a little different
        switch (look)
        {
            case "moss": m.SetFloat("_Runes", 1); m.SetColor("_GrassDark", new Color(0.32f, 0.22f, 0.6f)); break;
            case "farisle": m.SetFloat("_TopY", -1000); break;
            case "spire": m.SetFloat("_TopY", -1000); m.SetFloat("_High", 1); m.SetFloat("_Strata", 0.32f); m.SetFloat("_Bare", 1); break;
            // anything that is different at another q (Puzzles.cs): violet moss and violet rock, its top found by slope
            case "rune": m.SetFloat("_Runes", 1); m.SetColor("_GrassDark", new Color(0.32f, 0.22f, 0.6f)); m.SetFloat("_TopY", -1000);
                m.SetColor("_Rock", new Color(0.62f, 0.46f, 0.86f)); m.SetColor("_RockDark", new Color(0.4f, 0.28f, 0.64f)); break;
            case "foliage": m.SetFloat("_Sway", 0.09f); break;
            case "shard": m.SetFloat("_Bob", 0.3f); break;
            case "flame": m.SetFloat("_Flame", 1); m.SetFloat("_Haze", 0); break; // solid, licking tongues of fire
            case "ember": m.SetFloat("_Haze", 0.1f); break;
            case "gold": m.SetFloat("_Haze", 0.1f); break; // the gold rings of Switchback.cs: steady, not fire
            case "moon": m.SetFloat("_Haze", 0.25f); m.SetFloat("_Bands", 0); break;
        }
        if (!float.IsNaN(top))
        {
            m.SetFloat("_TopY", top); m.SetFloat("_High", 1);
            m.SetColor("_GrassDark", Color.Lerp(color, new Color(0.12f, 0.3f, 0.4f), 0.55f)); // its patches keep its own colour
        }
        lookMaterials[key] = m;
        return m;
    }

    Material defaultSky, duskSky;
    bool skySaved;

    /// <summary>The level's sky and haze: "dusk" is the sunset sky (Shaders/Sky) with a lilac haze far off; others get
    /// the scene's own sky back and no haze.</summary>
    void ApplySky(Levels.Level level)
    {
        if (!skySaved) { defaultSky = RenderSettings.skybox; skySaved = true; }
        bool dusk = level.sky == "dusk";
        if (dusk && duskSky == null)
        {
            Shader sky = Shader.Find("Fordyland/Sky");
            if (sky != null) duskSky = new Material(sky);
        }
        RenderSettings.skybox = dusk && duskSky != null ? duskSky : defaultSky;
        // the looks' own haze (they do not use Unity's fog): colour, where it starts and where it is thickest
        Shader.SetGlobalColor("_HazeColor", new Color(0.86f, 0.6f, 0.72f));
        Shader.SetGlobalVector("_HazeRange", dusk ? new UnityEngine.Vector4(18, 120, 0.8f, 0) : UnityEngine.Vector4.zero);
    }

    void ShowBanner(int index)
    {
        bannerTitle = "Level " + (index + 1) + ": " + Levels.all[index].name;
        banner = Levels.all[index].hint;
        bannerLeft = 7f;
    }

    // ------------------------------------------------------------------ drawing

    /// <summary>One piece of the picker or HUD, in window pixels from the top left (IMGUI's own coordinates).</summary>
    public struct Part
    {
        public string id, name, kind, about;
        public Rect rect;
        public bool isBackground;
    }

    float Scale() { return Mathf.Max(0.5f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f)); }

    Rect HudButton() { float s = Scale(); return new Rect(12 * s, 12 * s, 190 * s, 44 * s); }

    Rect BannerRect()
    {
        float s = Scale();
        Camera cam3 = SceneRenderer.singleton != null ? SceneRenderer.singleton.camera3D : null;
        Rect view = cam3 != null ? cam3.pixelRect : new Rect(0, 0, Screen.width, Screen.height);
        float w = Mathf.Min(view.width - 24 * s, 720 * s);
        float top = Screen.height - view.yMax; // pixelRect is from the bottom
        return new Rect(view.x + (view.width - w) / 2, top + 70 * s, w, 76 * s);
    }

    // the picker: panel, title, one button per level, and a button to go back
    void MenuLayout(out Rect panel, out Rect title, out Rect[] buttons, out Rect back)
    {
        float s = Scale();
        float pad = 20 * s, rowH = 58 * s, gap = 10 * s, titleH = 50 * s;
        float w = Mathf.Min(Screen.width - 24 * s, 520 * s);
        int n = Levels.all.Length;
        // with many levels the rows get shorter, so the picker always fits the window
        float room = Screen.height - 24 * s - (2 * pad + titleH + gap + gap);
        rowH = Mathf.Min(rowH, room / (n + 1) - gap);
        float h = pad + titleH + gap + n * (rowH + gap) + gap + rowH + pad;
        panel = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
        title = new Rect(panel.x + pad, panel.y + pad, w - 2 * pad, titleH);
        buttons = new Rect[n];
        float y = title.yMax + gap;
        for (int i = 0; i < n; i++)
        {
            buttons[i] = new Rect(panel.x + pad, y, w - 2 * pad, rowH);
            y += rowH + gap;
        }
        back = new Rect(panel.x + pad, y + gap, w - 2 * pad, rowH);
    }

    // ------------------------------------------------------------------ gems on the screen (Gems.cs)

    bool gemTip;                 // what gems are for, said as soon as no other message is up
    float cardAge;               // seconds since the balloon was reached
    float rideHeldAt = float.PositiveInfinity; // Squench's "Level complete" screen: the ride stays at this second
    const float cardFrom = 0.9f; // the first gem lands on the card: you are in the basket by then

    float CardStep { get { return Mathf.Min(0.17f, 1.9f / Mathf.Max(1, gems.Found)); } }
    /// <summary>When every gem is on the card and its last words show.</summary>
    float CardCounted { get { return cardFrom + CardStep * gems.Found + 0.25f; } }

    /// <summary>For Squench: the end of this level with some of its gems found, held still up in the air. Space or A goes on.</summary>
    public void ShowComplete()
    {
        Load(current);
        Player p = Player();
        if (balloon == null || p == null) return;
        StartAtGoal(0);
        gems.Pretend(Mathf.CeilToInt(gems.Total * 0.6f));
        finished = reachedFinish = true;
        bannerLeft = 0;
        rideHeldAt = 2.2f; finishedLeft = finishPause - rideHeldAt; cardAge = 60;
        balloon.Begin(p.getPosition());
        balloon.Ride(rideHeldAt, 0);
    }

    Rect View3() { Camera c = SceneRenderer.singleton != null ? SceneRenderer.singleton.camera3D : null; return c != null ? c.pixelRect : new Rect(0, 0, Screen.width, Screen.height); }

    Rect GemCounter()
    {
        float s = Scale(); Rect view = View3();
        return new Rect(view.xMax - 138 * s, Screen.height - view.yMax + 12 * s, 126 * s, 44 * s);
    }

    // the counter: it jumps when you get one
    void DrawGemCounter()
    {
        if (gems == null || gems.Total == 0 || finished) return;
        float s = Scale(), t = gems.SinceFound, pop = t < 0.45f ? Mathf.Sin(Mathf.PI * t / 0.45f) : 0;
        Rect r = GemCounter();
        float grow = 5 * s * pop;
        var box = new Rect(r.x - grow, r.y - grow / 2, r.width + 2 * grow, r.height + grow);
        GUI.Box(box, GUIContent.none, Dusky(GUI.skin.box, 18, TextAnchor.MiddleCenter, true));
        float size = (30 + 13 * pop) * s;
        GUI.DrawTexture(new Rect(r.x + 26 * s - size / 2, r.center.y - size / 2, size, size), Gems.Icon);
        GUI.Label(new Rect(r.x + 44 * s, r.y, r.width - 50 * s, r.height), gems.Found + " / " + gems.Total, Dusky(GUI.skin.label, 21, TextAnchor.MiddleCenter, false));
    }

    Rect CardRect()
    {
        float s = Scale(); Rect view = View3();
        float w = Mathf.Min(view.width - 24 * s, 640 * s);
        return new Rect(view.x + (view.width - w) / 2, Screen.height - view.yMax + 14 * s, w, 214 * s);
    }

    // one place for each gem of the level, in a row
    Rect[] CardGems()
    {
        float s = Scale(); Rect r = CardRect();
        int n = gems.Total;
        float cell = Mathf.Min(44 * s, (r.width - 36 * s) / Mathf.Max(1, n)), size = cell * 0.88f;
        var cells = new Rect[n];
        for (int i = 0; i < n; i++)
            cells[i] = new Rect(r.center.x + (i - (n - 1) / 2f) * cell - size / 2, r.y + 88 * s - size / 2, size, size);
        return cells;
    }

    string CardTitle { get { return current + 1 >= Levels.all.Length ? "You finished every level!" : "Level " + (current + 1) + " complete!"; } }
    string CardCount { get { return Mathf.Clamp(Mathf.FloorToInt((cardAge - cardFrom) / CardStep) + 1, 0, gems.Found) + " of " + gems.Total + " gems"; } }
    string CardWord
    {
        get
        {
            int left = gems.Total - gems.Found;
            if (left == 0) return "Every single one!";
            if (gems.Before >= 0 && gems.Found > gems.Before) return "New best! " + left + (left == 1 ? " is" : " are") + " still out there";
            if (gems.Before > gems.Found) return "Your best is " + gems.Before;
            return left + (left == 1 ? " is" : " are") + " still out there";
        }
    }
    string CardNext { get { return (current + 1 >= Levels.all.Length ? "[Space] pick any level to play it again" : "Next up: " + Levels.all[current + 1].name + "    [Space] fly on"); } }

    // what you brought to the balloon: your gems drop into their places one by one, then the words under them
    void DrawCard()
    {
        if (!finished || gems == null) return;
        float s = Scale(); Rect r = CardRect();
        GUI.Box(r, GUIContent.none, Dusky(GUI.skin.box, 18, TextAnchor.MiddleCenter, true));
        GUI.Label(new Rect(r.x, r.y + 10 * s, r.width, 44 * s), CardTitle, Dusky(GUI.skin.label, 30, TextAnchor.MiddleCenter, false));
        Rect[] cells = CardGems();
        for (int i = 0; i < cells.Length; i++)
        {
            Rect c = cells[i];
            GUI.DrawTexture(c, Gems.Socket);
            float t = cardAge - cardFrom - i * CardStep;
            if (i >= gems.Found || t < 0) continue;
            float big = t < 0.22f ? 1 + 0.9f * (1 - t / 0.22f) : 1; // it comes down from above, big, and lands
            float w = c.width * big;
            GUI.DrawTexture(new Rect(c.center.x - w / 2, c.center.y - w / 2 - (big - 1) * 26 * s, w, w), Gems.Icon);
        }
        GUIStyle words = Dusky(GUI.skin.label, 25, TextAnchor.MiddleCenter, false);
        GUI.Label(new Rect(r.x, r.y + 114 * s, r.width, 36 * s), CardCount, words);
        if (cardAge >= CardCounted)
        {
            GUIStyle word = Dusky(GUI.skin.label, 19, TextAnchor.MiddleCenter, false);
            word.normal.textColor = word.hover.textColor = new Color(1f, 0.82f, 0.42f);
            GUI.Label(new Rect(r.x, r.y + 147 * s, r.width, 28 * s), CardWord, word);
        }
        GUI.Label(new Rect(r.x, r.y + 177 * s, r.width, 28 * s), CardNext, Dusky(GUI.skin.label, 16, TextAnchor.MiddleCenter, false));
    }

    // in the picker: the most gems you ever brought to a level's balloon, at the right of its button
    void DrawBest(Rect row, int best, int total, float size)
    {
        float s = Scale(), w = Mathf.Min(row.height * 0.62f, 28 * s);
        GUIStyle words = Dusky(GUI.skin.label, size, TextAnchor.MiddleRight, false);
        words.wordWrap = false;
        if (best >= total) words.normal.textColor = words.hover.textColor = new Color(1f, 0.82f, 0.42f);
        GUI.Label(new Rect(row.xMax - 106 * s, row.y, 92 * s, row.height), Mathf.Max(0, best) + " / " + total, words);
        GUI.DrawTexture(new Rect(row.xMax - 128 * s, row.center.y - w / 2, w, w), best > 0 ? Gems.Icon : Gems.Socket);
    }

    void BestOfAll(out int best, out int total)
    {
        best = total = 0;
        foreach (Levels.Level l in Levels.all) { best += Mathf.Max(0, Gems.Best(l)); total += GemPlaces.Total(l); }
    }

    string LevelLabel(int i) { return (i + 1) + ".  " + Levels.all[i].name + (i == current ? "   (playing)" : ""); }

    GUIStyle Style(GUIStyle from, float size, TextAnchor anchor, FontStyle font = FontStyle.Normal)
    {
        var st = new GUIStyle(from);
        st.fontSize = Mathf.RoundToInt(size * Scale());
        st.alignment = anchor;
        st.fontStyle = font;
        st.wordWrap = true;
        return st;
    }

    // ------------------------------------------------------------------ dusk lettering: cream serif on plum panels with thin gold edges
    Texture2D plumBox, plumBoxHot, plumBoxDown;
    Font serif;

    static Texture2D RoundBox(Color fill, Color edge)
    {
        const int n = 24; const float r = 8f;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Max(r - x - 0.5f, x + 0.5f - (n - r), 0f), dy = Mathf.Max(r - y - 0.5f, y + 0.5f - (n - r), 0f);
                float d = Mathf.Sqrt(dx * dx + dy * dy); // distance past the straight part
                float a = Mathf.Clamp01(r - d + 0.5f);
                Color c = d > r - 1.6f ? edge : fill;
                c.a *= a;
                t.SetPixel(x, y, c);
            }
        t.Apply(); t.wrapMode = TextureWrapMode.Clamp; t.hideFlags = HideFlags.HideAndDontSave;
        return t;
    }

    GUIStyle Dusky(GUIStyle from, float size, TextAnchor anchor, bool box)
    {
        if (plumBox == null)
        {
            var gold = new Color(0.93f, 0.74f, 0.42f, 0.9f);
            plumBox = RoundBox(new Color(0.20f, 0.10f, 0.22f, 0.86f), gold);
            plumBoxHot = RoundBox(new Color(0.34f, 0.17f, 0.30f, 0.92f), new Color(1f, 0.84f, 0.5f, 1f));
            plumBoxDown = RoundBox(new Color(0.14f, 0.07f, 0.16f, 0.95f), gold);
            serif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Palatino Linotype", "Times New Roman" }, 24);
        }
        var st = Style(from, size, anchor);
        st.font = serif;
        var cream = new Color(1f, 0.94f, 0.8f);
        if (box)
        {
            st.border = new RectOffset(9, 9, 9, 9);
            st.normal.background = plumBox; st.hover.background = plumBoxHot; st.active.background = plumBoxDown;
            st.focused.background = plumBox; st.onNormal.background = plumBox;
        }
        st.normal.textColor = st.hover.textColor = st.active.textColor = st.focused.textColor = cream;
        return st;
    }

    bool IsDusk() { return true; } // the sunset lettering is for every level and the picker now

    void OnGUI()
    {
        if (!ready) return;
        bool input = !SquenchLink.IsPaused;
        Color was = GUI.color;
        CleanGap();
        if (IsDusk()) { DuskGUI(input); return; }

        if (!menuOpen)
        {
            if (GUI.Button(HudButton(), "Levels  [Tab]", Style(GUI.skin.button, 20, TextAnchor.MiddleCenter)) && input) SetMenu(true);
            if (bannerLeft > 0)
            {
                Rect r = BannerRect();
                GUI.color = new Color(0, 0, 0, 0.55f);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = was;
                GUI.Label(new Rect(r.x, r.y + 4 * Scale(), r.width, r.height * 0.5f), bannerTitle, Style(GUI.skin.label, 24, TextAnchor.MiddleCenter, FontStyle.Bold));
                GUI.Label(new Rect(r.x, r.y + r.height * 0.5f, r.width, r.height * 0.45f), banner, Style(GUI.skin.label, 18, TextAnchor.MiddleCenter));
            }
            return;
        }

        GUI.color = new Color(0, 0, 0, 0.5f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        Rect panel, title, back; Rect[] buttons;
        MenuLayout(out panel, out title, out buttons, out back);
        GUI.color = new Color(0.12f, 0.14f, 0.2f, 0.95f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = was;
        GUI.Label(title, "Pick a level", Style(GUI.skin.label, 30, TextAnchor.MiddleCenter, FontStyle.Bold));
        GUIStyle bs = Style(GUI.skin.button, 22, TextAnchor.MiddleLeft);
        bs.padding.left = Mathf.RoundToInt(18 * Scale());
        for (int i = 0; i < buttons.Length; i++)
        {
            if (GUI.Button(buttons[i], LevelLabel(i), bs) && input) Load(i);
        }
        if (GUI.Button(back, "Back to the game  [Tab]", Style(GUI.skin.button, 22, TextAnchor.MiddleCenter)) && input) SetMenu(false);
        PickFrame(buttons, back);
    }

    // ------------------------------------------------------------------ the height line of a climb (Levels.Climb)
    // A thin line at the right of the 3D view from the foot to the summit: you, the lanterns (gold once lit) and the balloon.
    static Texture2D dot;

    static Texture2D Dot()
    {
        if (dot != null) return dot;
        const int n = 32;
        dot = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(n / 2f - new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude)));
        dot.Apply();
        return dot;
    }

    struct Mark { public string id, name; public Rect rect; public Color color; public bool round; }

    List<Mark> HeightLine()
    {
        var marks = new List<Mark>();
        Levels.Level level = Levels.all[current];
        Player p = Player();
        if (level.climb == null || p == null || SceneRenderer.singleton == null) return marks;
        float s = Scale();
        Rect view = SceneRenderer.singleton.camera3D.pixelRect;
        float x = view.xMax - 26 * s, y0 = Screen.height - view.yMin - 44 * s, y1 = Screen.height - view.yMax + 170 * s;
        System.Func<float, float> at = h => Mathf.Lerp(y0, y1, Mathf.Clamp01((h - level.climb.bottom) / (level.climb.top - level.climb.bottom)));
        System.Func<float, float, Rect> box = (h, size) => new Rect(x - size * s / 2, at(h) - size * s / 2, size * s, size * s);
        var plum = new Color(0.2f, 0.1f, 0.22f, 0.86f); var cream = new Color(1f, 0.94f, 0.8f);
        float now = p.getPosition().y;
        marks.Add(new Mark { id = "height-line", name = "Height line", rect = new Rect(x - 4 * s, y1, 8 * s, y0 - y1), color = plum });
        marks.Add(new Mark { id = "height-line-climbed", name = "Height line (how far you are)", rect = new Rect(x - 2 * s, at(now), 4 * s, y0 - at(now)), color = new Color(0.93f, 0.74f, 0.42f) });
        for (int i = 0; level.checkpoints != null && i < level.checkpoints.Length; i++)
        {
            float h = level.checkpoints[i].at.y - 2;
            marks.Add(new Mark { id = "", name = "", rect = box(h, 17), color = plum, round = true });
            marks.Add(new Mark { id = "height-line-lantern-" + (i + 1), name = "Lantern " + (i + 1) + " on the height line", rect = box(h, 11), color = i <= checkpoint ? lampOn : lampOff, round = true });
        }
        marks.Add(new Mark { id = "", name = "", rect = box(level.climb.top, 27), color = plum, round = true });
        marks.Add(new Mark { id = "height-line-balloon", name = "Balloon on the height line", rect = box(level.climb.top, 20), color = new Color(1f, 0.42f, 0.66f), round = true });
        marks.Add(new Mark { id = "", name = "", rect = box(now, 17), color = cream });
        marks.Add(new Mark { id = "height-line-you", name = "You on the height line", rect = box(now, 11), color = Color.black });
        return marks;
    }

    void DrawHeightLine()
    {
        Color was = GUI.color;
        foreach (Mark m in HeightLine())
        {
            GUI.color = m.color;
            GUI.DrawTexture(m.rect, m.round ? Dot() : Texture2D.whiteTexture);
        }
        GUI.color = was;
    }

    // no camera draws the thin strip between the two views, so what the picker or a card once drew there would stay
    void CleanGap()
    {
        SceneRenderer r = SceneRenderer.singleton;
        if (r == null || r.camera3D == null || r.camera2D == null) return;
        float from = r.camera3D.pixelRect.xMax, to = r.camera2D.pixelRect.xMin;
        if (to <= from) return;
        Color was = GUI.color;
        GUI.color = new Color(0.11f, 0.08f, 0.12f, 1);
        GUI.DrawTexture(new Rect(from, 0, to - from, Screen.height), Texture2D.whiteTexture);
        GUI.color = was;
    }

    void DuskGUI(bool input)
    {
        if (!menuOpen)
        {
            DrawHeightLine();
            DrawGemCounter();
            DrawCard();
            if (!finished && GUI.Button(HudButton(), "Levels  [Tab]", Dusky(GUI.skin.button, 20, TextAnchor.MiddleCenter, true)) && input) SetMenu(true);
            if (bannerLeft > 0)
            {
                Rect r = BannerRect();
                GUI.Box(r, GUIContent.none, Dusky(GUI.skin.box, 18, TextAnchor.MiddleCenter, true));
                GUI.Label(new Rect(r.x, r.y + 4 * Scale(), r.width, r.height * 0.5f), bannerTitle, Dusky(GUI.skin.label, 26, TextAnchor.MiddleCenter, false));
                GUI.Label(new Rect(r.x, r.y + r.height * 0.5f, r.width, r.height * 0.45f), banner, Dusky(GUI.skin.label, 18, TextAnchor.MiddleCenter, false));
            }
            return;
        }
        Color was = GUI.color;
        GUI.color = new Color(0.1f, 0.03f, 0.14f, 0.35f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = was;
        Rect panel, title, back; Rect[] buttons;
        MenuLayout(out panel, out title, out buttons, out back);
        GUI.Box(panel, GUIContent.none, Dusky(GUI.skin.box, 18, TextAnchor.MiddleCenter, true));
        GUI.Label(title, "Pick a level", Dusky(GUI.skin.label, 32, TextAnchor.MiddleCenter, false));
        GUIStyle bs = Dusky(GUI.skin.button, 22, TextAnchor.MiddleLeft, true);
        bs.padding.left = Mathf.RoundToInt(18 * Scale());
        for (int i = 0; i < buttons.Length; i++)
        {
            bool picked = GUI.Button(buttons[i], LevelLabel(i), bs) && input;
            DrawBest(buttons[i], Gems.Best(Levels.all[i]), GemPlaces.Total(Levels.all[i]), 19);
            if (picked) Load(i);
        }
        int best, total; BestOfAll(out best, out total);
        DrawBest(title, best, total, 21);
        if (GUI.Button(back, "Back to the game  [Tab]", Dusky(GUI.skin.button, 22, TextAnchor.MiddleCenter, true)) && input) SetMenu(false);
        PickFrame(buttons, back);
    }

    // ------------------------------------------------------------------ for Squench (what can be pointed at)

    const string code = "Assets/Resources/Scripts/Levels/LevelManager.cs";

    public List<Part> Parts()
    {
        var parts = new List<Part>();
        if (!ready) return parts;
        if (!menuOpen)
        {
            if (!finished) parts.Add(new Part { id = "levels-button", name = "Levels button", kind = "button", rect = HudButton(),
                about = "{\"does\":\"opens the level picker (also Tab)\",\"code\":\"" + code + "\"}" });
            if (gems != null && gems.Total > 0 && !finished)
                parts.Add(new Part { id = "gem-counter", name = "Gem counter", kind = "text", rect = GemCounter(),
                    about = "{\"what\":\"the gems you have and how many the level has\",\"found\":" + gems.Found + ",\"total\":" + gems.Total + ",\"code\":\"" + code + " (DrawGemCounter), Assets/Resources/Scripts/Levels/Gems.cs\"}" });
            if (finished && gems != null)
            {
                float s = Scale(); Rect r = CardRect(); Rect[] cells = CardGems();
                string card = "\"code\":\"" + code + " (DrawCard)\"}";
                parts.Add(new Part { id = "card-title", name = "Title: " + CardTitle, kind = "text", rect = new Rect(r.x + 30 * s, r.y + 10 * s, r.width - 60 * s, 44 * s), about = "{" + card });
                for (int i = 0; i < cells.Length; i++)
                    parts.Add(new Part { id = "card-gem-" + (i + 1), name = i < gems.Found ? "Gem you found" : "Empty place of a gem you missed", kind = "gem-icon", rect = cells[i],
                        about = "{\"picture\":\"Assets/Resources/Scripts/Levels/Gems.cs (Paint)\"," + card });
                parts.Add(new Part { id = "card-count", name = "Gem count: " + CardCount, kind = "text", rect = new Rect(r.x + 120 * s, r.y + 114 * s, r.width - 240 * s, 34 * s), about = "{" + card });
                if (cardAge >= CardCounted) parts.Add(new Part { id = "card-word", name = CardWord, kind = "text", rect = new Rect(r.x + 90 * s, r.y + 149 * s, r.width - 180 * s, 26 * s), about = "{" + card });
                parts.Add(new Part { id = "card-next", name = CardNext, kind = "text", rect = new Rect(r.x + 60 * s, r.y + 178 * s, r.width - 120 * s, 26 * s), about = "{" + card });
                parts.Add(new Part { id = "card", name = "Level complete card", kind = "panel", rect = r, about = "{\"what\":\"tells how many of the level's gems you got\"," + card });
            }
            List<Mark> marks = HeightLine();
            for (int i = marks.Count - 1; i >= 0; i--) // what is drawn last lies on top
                if (marks[i].id != "")
                    parts.Add(new Part { id = marks[i].id, name = marks[i].name, kind = "height-line", rect = marks[i].rect,
                        about = "{\"what\":\"how high you are on the climb\",\"code\":\"" + code + " (HeightLine)\"}" });
            if (bannerLeft > 0)
                parts.Add(new Part { id = "level-banner", name = "Message: " + bannerTitle, kind = "text", rect = BannerRect(),
                    about = "{\"title\":" + SquenchLink.Str(bannerTitle) + ",\"text\":" + SquenchLink.Str(banner) +
                            ",\"secondsLeft\":" + bannerLeft.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) +
                            ",\"code\":\"" + code + " (ShowBanner, level hints in Assets/Resources/Scripts/Levels/Levels.cs)\"}" });
            return parts;
        }
        Rect panel, title, back; Rect[] buttons;
        MenuLayout(out panel, out title, out buttons, out back);
        parts.Add(new Part { id = "level-picker-title", name = "Title: Pick a level", kind = "text", rect = title,
            about = "{\"code\":\"" + code + "\"}" });
        for (int i = -1; i < buttons.Length; i++)
        {
            Rect row = i < 0 ? title : buttons[i];
            float k = Scale();
            parts.Add(new Part { id = i < 0 ? "gems-of-all" : "gems-of-level-" + (i + 1), name = i < 0 ? "Gems found in all levels" : "Most gems found in " + Levels.all[i].name, kind = "text",
                rect = new Rect(row.xMax - 132 * k, row.y + row.height * 0.12f, 122 * k, row.height * 0.76f),
                about = "{\"what\":\"the most you ever brought to the balloon, and how many there are\",\"code\":\"" + code + " (DrawBest)\"}" });
        }
        for (int i = 0; i < buttons.Length; i++)
            parts.Add(new Part { id = "level-" + (i + 1), name = "Level " + (i + 1) + ": " + Levels.all[i].name, kind = "level-button", rect = buttons[i],
                about = "{\"level\":" + (i + 1) + ",\"playing\":" + (i == current ? "true" : "false") +
                        ",\"pieces\":" + Levels.all[i].pieces.Length + ",\"hint\":" + SquenchLink.Str(Levels.all[i].hint) +
                        ",\"code\":\"Assets/Resources/Scripts/Levels/Levels.cs\"}" });
        parts.Add(new Part { id = "level-picker-back", name = "Back to the game button", kind = "button", rect = back,
            about = "{\"does\":\"closes the picker (also Tab or Esc)\",\"code\":\"" + code + "\"}" });
        parts.Add(new Part { id = "level-picker-panel", name = "Level picker panel", kind = "panel", rect = panel, isBackground = true,
            about = "{\"code\":\"" + code + " (MenuLayout, OnGUI)\"}" });
        parts.Add(new Part { id = "level-picker-dim", name = "Game, dimmed behind the level picker", kind = "background",
            rect = new Rect(0, 0, Screen.width, Screen.height), isBackground = true,
            about = "{\"what\":\"the game stands still while the picker is open\",\"code\":\"" + code + "\"}" });
        return parts;
    }
}
