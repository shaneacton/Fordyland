using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The gems of the level being played (GemPlaces.cs says where they are; waddlers with Levels.Walker.gem wear one).
///
/// Touch one in either view, wherever it is in the other one, and it comes to you and floats over your head; it is yours once you stand on something. Fall before that
/// and it goes back to its place, so jumping to your death for one gives nothing. What is yours stays yours when you die. A
/// waddler drops its gem when you squash it: it pops up and comes after you, so it costs you no speed. Loading a level puts all of
/// them back.
///
/// How many you had at the balloon is told on the card there (LevelManager), and the most you ever had is kept per level (Best).
///
/// Each gem is an entity like any other piece, so it can be pointed at, but it is never sliced: a round gem's slices are just smaller
/// gems, so its two copies are the same cut stone, scaled by how far you are from it along q (3D view) or in x and z (side view).
/// That costs nothing while you move along q. All of it runs on game time.
/// </summary>
public class Gems
{
    enum State { Waiting, Worn, Coming, Taken }

    class One
    {
        public Gem place;            // null for one that a waddler wears
        public int waddler = -1;
        public Entity entity;
        public bool dressed;         // it has got its cut stone instead of a slice
        public State state;
        public Vector3 at; public float q; // where it is now
        public float since;          // seconds in this state
        public bool dropped;         // by a waddler: it pops up before it comes to you
        public bool wornShown;
        public float turn, nextGlint;
    }

    const float seenAlong = 1.6f;        // from this far along q (or in x and z) a view no longer shows it
    const float halfYou = 0.45f, tallYou = 1f, halfGem = 0.4f; // you and a whole gem as they are drawn: one that a view shows and you touch there is yours
    const float drawnFrom = 0.04f;       // smaller than this it is not drawn
    const float cubeHalf = 0.1f;
    const float overHead = 1.4f;         // where it floats when you have it, over your feet
    const float dropPop = 0.32f;

    readonly List<One> all = new List<One>();
    readonly Levels.Level level;
    public int Found { get; private set; }
    public int Total { get { return all.Count; } }
    /// <summary>How long ago you got the last one (the counter jumps).</summary>
    public float SinceFound { get; private set; }
    public event Action First;           // the first one of this visit is yours

    public Gems(Levels.Level level, Func<string, Entity> spawn)
    {
        this.level = level;
        SinceFound = 99;
        foreach (Gem g in GemPlaces.Of(level)) all.Add(new One { place = g, state = State.Waiting, entity = spawn(g.name) });
        for (int i = 0; level.walkers != null && i < level.walkers.Length; i++)
            if (level.walkers[i].gem) all.Add(new One { waddler = i, state = State.Worn, entity = spawn("Gem on a waddler's head") });
        for (int i = 0; i < all.Count; i++)
        {
            all[i].entity.positionType = Entity.PositionType.PLAYER_RELATIVE; // its slices never change: they are swapped for the cut stone
            all[i].turn = i * 47;
            all[i].nextGlint = 0.6f + i * 0.37f % 2.4f;
        }
    }

    // ------------------------------------------------------------------ every frame

    /// <summary>Where the top of a waddler's head is now.</summary>
    public void Wear(int waddler, Vector3 head, float q)
    {
        foreach (One g in all) if (g.waddler == waddler && g.state == State.Worn) { g.at = head; g.q = q; }
    }

    /// <summary>Whether that waddler is about (Levels.Walker.qMin and so on).</summary>
    public void Show(int waddler, bool shown)
    {
        foreach (One g in all) if (g.waddler == waddler) g.wornShown = shown;
    }

    /// <summary>This waddler was squashed: its gem, if it has one, pops off.</summary>
    public void Drop(int waddler)
    {
        foreach (One g in all)
        {
            if (g.waddler != waddler || g.state != State.Worn) continue;
            g.state = State.Coming; g.since = 0; g.dropped = true;
            Sparks.Burst(g.at, g.q, 5);
        }
    }

    public void Update(Vector4 me, bool grounded, float dt)
    {
        SinceFound += dt;
        float feet = me.y - cubeHalf;
        int over = 0;
        foreach (One g in all)
        {
            g.since += dt;
            if (g.state == State.Waiting)
            {
                Place(g, me);
                float flat = new Vector2(me.x - g.at.x, me.z - g.at.z).magnitude, along = Mathf.Abs(me.q - g.q), up = g.at.y - feet;
                if (Touches(flat, up, Seen(along, seenAlong)) || Touches(along, up, Seen(flat, seenAlong)))
                {
                    g.state = State.Coming; g.since = 0; g.dropped = false;
                    Sparks.Burst(g.at, g.q, 6);
                }
            }
            else if (g.state == State.Coming)
            {
                var want = new Vector3(me.x, feet + overHead + 0.5f * over++, me.z);
                if (g.dropped && g.since < dropPop) g.at.y += 6f * (1 - g.since / dropPop) * dt;
                else
                {
                    float k = 1 - Mathf.Exp(-14 * dt);
                    g.at = Vector3.Lerp(g.at, want, k); g.q = Mathf.Lerp(g.q, me.q, k);
                }
                float far = (g.at - want).magnitude + Mathf.Abs(g.q - me.q);
                if (grounded && g.since > 0.2f && (!g.dropped || g.since > dropPop) && (far < 0.8f || g.since > 1.5f)) Take(g);
            }
        }
        Draw(me, dt);
        Sparks.Update(dt);
    }

    // in one view: a gem drawn at this size, so far beside you and so high over your feet
    static bool Touches(float beside, float up, float size)
    {
        float r = halfGem * size;
        return size > drawnFrom && beside <= halfYou + r && up >= -r && up <= tallYou + r;
    }

    void Place(One g, Vector4 me)
    {
        Gem p = g.place;
        float q = Mathf.Clamp(me.q, p.at.q - p.slideQ, p.at.q + p.slideQ), along = q - p.at.q;
        g.q = q;
        var home = new Vector3(p.at.x, p.at.y, p.at.z) + p.drift * along;
        Vector3 to = new Vector3(me.x - home.x, 0, me.z - home.z);
        g.at = home + Vector3.ClampMagnitude(to, p.slide);
    }

    void Take(One g)
    {
        g.state = State.Taken;
        Found++; SinceFound = 0;
        Sparks.Burst(g.at, g.q, 9);
        if (Found == 1 && First != null) First();
    }

    /// <summary>You fell or bumped: what you had not landed with goes back to where it was. True when there was any.</summary>
    public bool GoBack()
    {
        bool any = false;
        foreach (One g in all)
        {
            if (g.state != State.Coming) continue;
            g.state = g.place != null ? State.Waiting : State.Worn; g.since = 0; any = true;
        }
        return any;
    }

    /// <summary>At the balloon: whatever is still floating over you is yours.</summary>
    public void Finish()
    {
        foreach (One g in all) if (g.state == State.Coming) Take(g);
        Hide();
        Before = Best(level);
        if (!Pretending && Found > Before) Keep(level, Found);
    }

    /// <summary>The most you had in this level before this time; -1: you never finished it.</summary>
    public int Before { get; private set; }

    /// <summary>All of them back in their places (Tools/gem-bot.mjs, between two tries).</summary>
    public void PutBack()
    {
        foreach (One g in all) { g.state = g.place != null ? State.Waiting : State.Worn; g.since = 9; }
        Found = 0;
    }

    /// <summary>For Squench's "Level complete" screen: as though this many were found.</summary>
    public void Pretend(int found) { Pretending = true; Found = found; }
    public bool Pretending { get; private set; }

    // ------------------------------------------------------------------ the most you ever had, level by level

    static readonly bool kept = Environment.GetEnvironmentVariable("SQUENCH_CHECK") == null; // tests leave the player's own alone
    static readonly Dictionary<string, int> bests = new Dictionary<string, int>();

    static string Key(Levels.Level level) { return "gems/" + level.name; }

    public static int Best(Levels.Level level)
    {
        int n;
        if (!bests.TryGetValue(level.name, out n)) bests[level.name] = n = kept ? PlayerPrefs.GetInt(Key(level), -1) : -1;
        return Mathf.Min(n, GemPlaces.Total(level));
    }

    /// <summary>Has any level been finished yet, by this player?</summary>
    public static bool EverCounted { get { foreach (Levels.Level l in Levels.all) if (Best(l) >= 0) return true; return false; } }

    static void Keep(Levels.Level level, int found)
    {
        bests[level.name] = found;
        if (!kept) return;
        PlayerPrefs.SetInt(Key(level), found);
        PlayerPrefs.Save();
    }

    // ------------------------------------------------------------------ how they look

    static Mesh stone;
    static Material material;

    public static Material Material { get { return material ?? (material = new Material(Shader.Find("Fordyland/Gem") ?? Shader.Find("Unlit/Color")) { name = "Gem" }); } }

    /// <summary>What a gem's entity is made with: a small block that is never seen.</summary>
    public static readonly Mesh4 Vessel = Decor4.Block(-0.1, 0.1, -0.1, 0.1, -0.1, 0.1, -0.1, 0.1);

    // a cut stone round the origin, 0.72 wide and 0.62 tall: a flat table, a crown of triangles, and a point below
    static Mesh Stone()
    {
        if (stone != null) return stone;
        const int n = 8;
        var corners = new List<Vector3>();
        Action<Vector3, Vector3, Vector3> tri = (a, b, c) =>
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0) { Vector3 t = b; b = c; c = t; }
            corners.Add(a); corners.Add(b); corners.Add(c);
        };
        Func<float, float, float, Vector3> ring = (k, r, y) => new Vector3(r * Mathf.Cos(2 * Mathf.PI * k / n), y, r * Mathf.Sin(2 * Mathf.PI * k / n));
        for (int k = 0; k < n; k++)
        {
            Vector3 t0 = ring(k + 0.5f, 0.22f, 0.24f), t1 = ring(k + 1.5f, 0.22f, 0.24f), g0 = ring(k, 0.36f, 0.06f), g1 = ring(k + 1, 0.36f, 0.06f);
            tri(new Vector3(0, 0.24f, 0), t0, t1);
            tri(g0, g1, t0);
            tri(t0, t1, g1);
            tri(g0, g1, new Vector3(0, -0.38f, 0));
        }
        stone = new Mesh { name = "Gem" };
        stone.SetVertices(corners);
        var order = new int[corners.Count];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        stone.triangles = order;
        stone.RecalculateNormals(); // no corner is shared, so every facet is flat
        stone.RecalculateBounds();
        return stone;
    }

    static float Seen(float away, float from) { return away >= from ? 0 : Mathf.Sqrt(1 - away * away / (from * from)); }

    void Draw(Vector4 me, float dt)
    {
        Vector3 eye = SceneRenderer.singleton.camera3D.transform.position;
        float toMe = Vector3.Distance(eye, new Vector3(me.x, me.y, me.z));
        foreach (One g in all)
        {
            Entity e = g.entity;
            if (e == null || e.shape4 == null) continue; // not started yet
            if (!g.dressed) { g.dressed = true; e.shape3.meshFilter.sharedMesh = e.shape2.meshFilter.sharedMesh = Stone(); }
            bool worn = g.state == State.Worn;
            float size = g.state == State.Taken || worn && !g.wornShown ? 0 : worn ? 0.8f : g.state == State.Coming ? Mathf.Lerp(1, 0.6f, g.since * 4) : 1;
            if (g.state == State.Waiting) size *= Mathf.Clamp01(g.since * 4 + 0.1f);
            float dx = me.x - g.at.x, dz = me.z - g.at.z, from = worn ? 0.9f : seenAlong;
            float in3 = size * Seen(Mathf.Abs(me.q - g.q), from), in2 = size * Seen(Mathf.Sqrt(dx * dx + dz * dz), from);
            // one between the camera and you gets small, so it never hides you
            if (in3 > 0) in3 *= Mathf.SmoothStep(0, 1, (Vector3.Distance(eye, g.at) / Mathf.Max(0.1f, toMe) - 0.35f) / 0.35f);
            g.turn += dt * (g.state == State.Coming ? 420 : 75);
            float bob = g.state == State.Waiting ? 0.07f * Mathf.Sin(g.turn * 0.035f) : 0;
            Quaternion rot = Quaternion.Euler(0, g.turn, 0);
            e.recordPosition(new Vector4(g.at.x, g.at.y, g.at.z, g.q));
            Show(e.shape3, new Vector3(g.at.x, g.at.y + bob, g.at.z), rot, in3);
            Show(e.shape2, new Vector3(g.q, g.at.y + bob, -0.45f), Quaternion.Euler(-14, 0, 0) * rot, in2); // in front of the slices, its crown tipped to you
            g.nextGlint -= dt;
            if (g.nextGlint <= 0 && !worn && size > 0)
            {
                g.nextGlint = 1.3f + (g.turn * 0.013f) % 1.1f;
                Sparks.Glint(new Vector3(g.at.x, g.at.y + bob, g.at.z), g.q, in3, in2);
            }
        }
    }

    static void Show(Shape3DRenderer part, Vector3 at, Quaternion turn, float size)
    {
        bool on = size > drawnFrom;
        if (part.meshRenderer.enabled != on) part.meshRenderer.enabled = on;
        if (!on) return;
        part.transform.position = at; part.transform.rotation = turn;
        part.transform.localScale = Vector3.one * size;
        part.resetLastPhysicalposition(part.transform.position); // or the entity takes it for a push
    }

    void Hide()
    {
        foreach (One g in all)
            if (g.state == State.Taken && g.entity != null && g.entity.shape4 != null)
                g.entity.shape3.meshRenderer.enabled = g.entity.shape2.meshRenderer.enabled = false;
    }

    /// <summary>The gems still to be had, each [x, y, z, q] (a worn one where its waddler is), for scripts that play.</summary>
    public string Left()
    {
        var s = new List<string>();
        foreach (One g in all)
            if (g.state == State.Waiting || g.state == State.Worn && g.wornShown)
                s.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[{0:0.###},{1:0.###},{2:0.###},{3:0.###},{4}]", g.at.x, g.at.y, g.at.z, g.q, SquenchLink.Str(g.place != null ? g.place.name : "worn " + g.waddler)));
        return string.Join(",", s.ToArray());
    }

    // ------------------------------------------------------------------ its picture, for the counter, the card and the picker

    static Texture2D icon, socket;
    /// <summary>A gem seen from the side.</summary>
    public static Texture2D Icon { get { return icon ?? (icon = Paint(true)); } }
    /// <summary>The empty place for one that you did not find.</summary>
    public static Texture2D Socket { get { return socket ?? (socket = Paint(false)); } }

    static Texture2D Paint(bool full)
    {
        const int n = 96, fine = 3;
        // corners from 0 to 1, up; the outline, then the facets with their colours
        Vector2 a = new Vector2(0.28f, 0.86f), b = new Vector2(0.72f, 0.86f), l = new Vector2(0.06f, 0.6f), r = new Vector2(0.94f, 0.6f), p = new Vector2(0.5f, 0.06f),
            m = new Vector2(0.5f, 0.86f), u = new Vector2(0.33f, 0.6f), v = new Vector2(0.67f, 0.6f);
        Vector2[] outline = { a, b, r, p, l };
        var facets = new[]
        {
            new KeyValuePair<Vector2[], Color>(new[] { a, u, l }, new Color(0.35f, 0.72f, 1f)),
            new KeyValuePair<Vector2[], Color>(new[] { a, m, u }, new Color(0.93f, 0.99f, 1f)),
            new KeyValuePair<Vector2[], Color>(new[] { m, v, u }, new Color(0.5f, 0.84f, 1f)),
            new KeyValuePair<Vector2[], Color>(new[] { m, b, v }, new Color(0.2f, 0.58f, 1f)),
            new KeyValuePair<Vector2[], Color>(new[] { b, r, v }, new Color(0.1f, 0.4f, 0.98f)),
            new KeyValuePair<Vector2[], Color>(new[] { l, u, p }, new Color(0.24f, 0.62f, 1f)),
            new KeyValuePair<Vector2[], Color>(new[] { u, v, p }, new Color(0.1f, 0.42f, 1f)),
            new KeyValuePair<Vector2[], Color>(new[] { v, r, p }, new Color(0.05f, 0.2f, 0.8f)),
        };
        var plum = new Color(0.17f, 0.07f, 0.3f);
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, name = full ? "Gem icon" : "Empty gem icon" };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector3 sum = Vector3.zero; float cover = 0;
                for (int k = 0; k < fine * fine; k++)
                {
                    var at = new Vector2((x + (k % fine + 0.5f) / fine) / n, (y + (k / fine + 0.5f) / fine) / n);
                    float d = Inside(outline, at); // how far inside; negative: outside
                    Color c; float o;
                    if (d < -0.045f) continue;
                    if (full)
                    {
                        c = plum; o = 1;
                        if (d > 0) foreach (var f in facets) if (Inside(f.Key, at) >= -0.002f) { c = f.Value; break; }
                    }
                    else if (d < 0.015f) { c = new Color(0.72f, 0.6f, 0.82f); o = 0.75f; }
                    else { c = new Color(0.08f, 0.03f, 0.12f); o = 0.55f; }
                    sum += new Vector3(c.r, c.g, c.b) * o; cover += o;
                }
                t.SetPixel(x, y, cover > 0 ? new Color(sum.x / cover, sum.y / cover, sum.z / cover, cover / (fine * fine)) : new Color(plum.r, plum.g, plum.b, 0));
            }
        t.Apply();
        return t;
    }

    // how far a point is inside a convex outline (either way round): the distance to its nearest side
    static float Inside(Vector2[] outline, Vector2 at)
    {
        float area = 0, d = float.MaxValue; int n = outline.Length;
        for (int i = 0; i < n; i++) { Vector2 p = outline[i], q = outline[(i + 1) % n]; area += p.x * q.y - q.x * p.y; }
        for (int i = 0; i < n; i++)
        {
            Vector2 p = outline[i], s = outline[(i + 1) % n] - p;
            d = Mathf.Min(d, Mathf.Sign(area) * (s.x * (at.y - p.y) - s.y * (at.x - p.x)) / s.magnitude);
        }
        return d;
    }

    // ------------------------------------------------------------------ sparks: little white stars, in both views

    /// <summary>Small four-pointed stars, for a gem that glints, is grabbed or becomes yours.</summary>
    static class Sparks
    {
        class Spark { public Transform t; public MeshRenderer r; public Vector3 v; public float age, life, size, turn; public bool side; }
        static readonly List<Spark> pool = new List<Spark>();
        static Material star; static Mesh quad; static MaterialPropertyBlock block;
        const int most = 60;

        static void Make()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Star" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) / n * 2 - 1), dy = Mathf.Abs((y + 0.5f) / n * 2 - 1);
                    float s = Mathf.Sqrt(dx) + Mathf.Sqrt(dy); // 1 on the outline of a four-pointed star
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((1 - s) * 5)));
                }
            tex.Apply();
            star = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex, name = "Gem sparks" };
            quad = new Mesh { name = "Spark" };
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            quad.RecalculateBounds();
            block = new MaterialPropertyBlock();
        }

        static void New(Vector3 at, Vector3 v, float size, float life, bool side)
        {
            if (star == null) Make();
            Spark s = null;
            foreach (Spark o in pool) if (o.age >= o.life) { s = o; break; }
            if (s == null)
            {
                if (pool.Count >= most) return;
                var go = new GameObject("Gem spark");
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = star; r.receiveShadows = false; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pool.Add(s = new Spark { t = go.transform, r = r });
            }
            s.t.gameObject.layer = LayerMask.NameToLayer(side ? "2D" : "3D");
            s.t.position = at; s.v = v; s.size = size; s.life = life; s.age = 0; s.side = side; s.turn = UnityEngine.Random.Range(-30f, 30f);
            s.r.enabled = true; s.t.localScale = Vector3.zero;
        }

        public static void Glint(Vector3 at, float q, float in3, float in2)
        {
            Vector2 off = UnityEngine.Random.insideUnitCircle * 0.2f;
            Camera cam = SceneRenderer.singleton.camera3D;
            Vector3 toCam = (cam.transform.position - at).normalized * 0.42f;
            if (in3 > 0.3f) New(at + toCam + cam.transform.right * off.x + cam.transform.up * off.y, Vector3.zero, 0.6f * in3, 0.45f, false);
            if (in2 > 0.3f) New(new Vector3(q + off.x, at.y + off.y, -0.95f), Vector3.zero, 0.6f * in2, 0.45f, true);
        }

        public static void Burst(Vector3 at, float q, int n)
        {
            float turn = UnityEngine.Random.value * 6;
            for (int i = 0; i < n; i++)
            {
                float a = turn + i * 2 * Mathf.PI / n;
                var way = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * UnityEngine.Random.Range(2.2f, 3.4f);
                New(at, SceneRenderer.singleton.camera3D.transform.rotation * way, 0.42f, 0.45f, false);
                New(new Vector3(q, at.y, -0.95f), way, 0.42f, 0.45f, true);
            }
        }

        public static void Update(float dt)
        {
            Camera cam = SceneRenderer.singleton.camera3D;
            foreach (Spark s in pool)
            {
                if (s.age >= s.life) continue;
                s.age += dt;
                if (s.age >= s.life) { s.r.enabled = false; continue; }
                float u = s.age / s.life;
                s.v *= Mathf.Exp(-5 * dt);
                s.t.position += s.v * dt;
                s.t.rotation = (s.side ? Quaternion.identity : cam.transform.rotation) * Quaternion.Euler(0, 0, s.turn + 60 * u);
                s.t.localScale = Vector3.one * s.size * Mathf.Sin(Mathf.PI * Mathf.Sqrt(u));
                s.r.GetPropertyBlock(block);
                block.SetColor("_Color", Color.Lerp(Color.white, new Color(0.65f, 0.88f, 1f), u));
                s.r.SetPropertyBlock(block);
            }
        }
    }
}
