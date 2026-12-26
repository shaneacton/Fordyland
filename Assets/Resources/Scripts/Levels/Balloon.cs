using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The finish of every level: a hot-air balloon with bold pink and cream stripes, moored on the last platform. Come near
/// it and you hop into its basket, the ropes drop, and it lifts off with you while the level message shows.
///
/// It is a real 4D solid, round in x, z and q alike (Decor4.Revolve), so both views show the same outline through its
/// middle, the side view as you reach it. In most levels it stands at the finish's x and z and keeps to your q (within the
/// finish's range), like the waddlers; in Ridge run, reached along q, it stands at one q and keeps to your x and z
/// (Levels.Finish.Mooring). Nothing of it is solid.
///
/// LevelManager makes one per level, calls Wait every frame until the finish is reached, then Begin once and Ride every
/// frame; PlayerController.BeginRide / Ride / EndRide switch your control and gravity off and on. All of it runs on game
/// time, so it stands still while paused.
/// </summary>
public class Balloon
{
    static readonly Color pink = new Color(1f, 0.16f, 0.56f), cream = new Color(1f, 0.95f, 0.82f), wicker = new Color(0.78f, 0.5f, 0.27f),
        rope = new Color(0.98f, 0.86f, 0.66f), wood = new Color(0.45f, 0.27f, 0.24f);
    /// <summary>The burner's glow: pink-white, never orange (fire means a hazard).</summary>
    static readonly Color flame = new Color(1f, 0.72f, 0.88f);

    // sizes, from the ground under the basket (the lemur is 1 tall and his tail 1.5, a waddler 1.05, a tree about 4)
    const float rim = 0.36f, half = 0.42f;    // the basket's height, and half its width
    const float seat = 0.12f;                 // the cushion's top
    const double headroom = 0.95;             // the envelope hangs this much higher than it would for a small rider: the lemur's head and tail are under it
    const float cubeHalf = 0.1f;
    // the envelope's outline: height over the rim, and radius
    static readonly double[] ys = { headroom + 0.62, headroom + 0.9, headroom + 1.35, headroom + 1.95, headroom + 2.55, headroom + 3.1, headroom + 3.53, headroom + 3.77, headroom + 3.86 };
    static readonly double[] rs = { 0.27, 0.56, 0.98, 1.31, 1.4, 1.2, 0.78, 0.38, 0.05 };
    const double hitch = headroom + 0.86, hitchRadius = 0.53; // where the ropes meet the envelope
    const float pegs = 1.45f;                 // how far out the mooring pegs stand

    // the ride, in seconds since you reached it
    const float hopTime = 0.5f, dropAt = 0.55f, dropTime = 0.35f, liftAt = 0.85f;
    const float liftSpeedUp = 2.6f, liftFullSpeed = 3.6f;

    class Part
    {
        public Entity entity;
        public float depth;          // how far behind you it is in the side view, whose slices are otherwise all level
        public Material side;        // its own material in the side view
        public bool tethered;        // stays on the ground: pegs and mooring ropes
        public bool stands;          // the basket: it does not sway while it stands on the grass
        public bool drops;
        public int side4;            // -1, 1: a rope or peg that way along q, there only where the ground reaches that far
        public bool glows;
    }

    readonly Levels.Finish finish;
    readonly List<Part> parts = new List<Part>();
    readonly GameObject shadow;
    Vector4 at;                      // the ground under the basket
    Vector4 from;                    // where you were when you reached it
    bool riding, landed;

    public Balloon(Levels.Finish finish, Func<string, Mesh4, Material, Entity> spawn, Func<Color, Material> decor)
    {
        this.finish = finish;
        Material stripes = Stripes(false), wickerwork = Shaded("_Weave", wicker);
        // the parts that fly have their origin at the middle of the rim, where the balloon sways from
        Add(spawn("Striped balloon", Decor4.Revolve(ys, rs, 12, 9), stripes), 0.05f).side = Stripes(true);
        Add(spawn("Balloon's rigging", Decor4.Ropes(0, 0.5, hitch, hitchRadius, 0.016), decor(rope)), 0.03f);
        Part burner = Add(spawn("Balloon's burner glow", Decor4.Ball(new Vec4(0, headroom + 0.57, 0, 0), 0.11, 8, 5), WayArrow.Flat(flame)), 0.055f);
        burner.glows = true;
        Add(spawn("Balloon's basket", Mesh4.Combine(Decor4.Walls(half, 0.06, 0.02 - rim, -0.03, 0.84),
            Decor4.Block(-0.33, 0.33, 0.02 - rim, 0.07 - rim, -0.33, 0.33, -0.33, 0.33)), wickerwork), 0.012f).stands = true;
        Add(spawn("Balloon basket's rim", Decor4.Walls(half + 0.025, 0.1, -0.05, 0.015), decor(pink)), 0.008f).stands = true;
        Add(spawn("Balloon basket's cushion", Decor4.Block(-0.33, 0.33, 0.07 - rim, seat - rim, -0.33, 0.33, -0.33, 0.33), decor(cream)), 0.016f).stands = true;
        // the parts that stay have theirs on the ground
        foreach (int s in new[] { 0, -1, 1 })
        {
            Part ropes = Add(spawn("Balloon's mooring ropes", Decor4.Ropes(0.1, pegs, rim + hitch, hitchRadius, 0.018, s == 0, s < 0, s > 0), decor(rope)), 0.06f);
            Part peg = Add(spawn("Balloon's mooring pegs", Decor4.Ropes(-0.05, pegs - 0.03, 0.17, pegs + 0.05, 0.05, s == 0, s < 0, s > 0), decor(wood)), 0.014f);
            ropes.tethered = ropes.drops = peg.tethered = true;
            ropes.side4 = peg.side4 = s;
        }
        shadow = PlayerFeel.GroundShadow(LayerMask.NameToLayer("3D"));
    }

    Part Add(Entity e, float depth)
    {
        var p = new Part { entity = e, depth = depth };
        parts.Add(p);
        return p;
    }

    static Material Shaded(string mode, Color color)
    {
        var m = new Material(Shader.Find("Fordyland/Balloon") ?? Shader.Find("Unlit/Color")) { color = color };
        m.SetFloat(mode, 1);
        return m;
    }

    // the envelope's stripes: gores round it in the 3D view; in the side view, a flat slice, painted as though round
    static Material Stripes(bool side)
    {
        Material m = Shaded("_Stripes", pink);
        m.SetColor("_Cream", cream);
        m.SetFloat("_Side", side ? 1 : 0);
        for (int i = 0; i < 3; i++)
        {
            m.SetVector("_Y" + i, new UnityEngine.Vector4((float)ys[3 * i], (float)ys[3 * i + 1], (float)ys[3 * i + 2], 0));
            m.SetVector("_R" + i, new UnityEngine.Vector4((float)rs[3 * i], (float)rs[3 * i + 1], (float)rs[3 * i + 2], 0));
        }
        return m;
    }

    /// <summary>Takes away what is not one of the level's pieces.</summary>
    public void Remove() { if (shadow != null) UnityEngine.Object.Destroy(shadow); }

    /// <summary>Moored, swaying in the breeze, for a player at 'me'.</summary>
    public void Wait(Vector4 me, float time)
    {
        at = finish.Mooring(me);
        Place(time, 0, 0, 0, 0);
    }

    /// <summary>The player, now at 'me', has reached it.</summary>
    public void Begin(Vector4 me)
    {
        from = me; riding = true; landed = false;
        if (PlayerController.current != null) PlayerController.current.BeginRide(finish, at.y);
    }

    /// <summary>'t' seconds into the ride: the hop into the basket, the ropes dropping, the lift.</summary>
    public void Ride(float t, float time)
    {
        if (!riding) return;
        float lift = Lift(t - liftAt);
        // it gives a little as you land in it, then again as the ropes let go
        float give = Bump(t - hopTime) * 0.06f - Bump(t - dropAt - 0.1f) * 0.04f;
        float drop = Mathf.Clamp01((t - dropAt) / dropTime);
        Place(time, lift, drop * drop, give, Mathf.Clamp01((t - liftAt + 0.3f) / 0.4f));

        float u = Mathf.Clamp01(t / hopTime), s = u * u * (3 - 2 * u);
        float sit = at.y + seat + cubeHalf + 0.02f + lift;
        float hop = 4 * u * (1 - u) * Mathf.Clamp(0.75f - 0.5f * Mathf.Max(0, from.y - sit), 0.1f, 0.75f);
        var you = new Vector4(Mathf.Lerp(from.x, at.x + Drift(time, lift), s), Mathf.Lerp(from.y, sit, s) + hop,
                              Mathf.Lerp(from.z, at.z, s), Mathf.Lerp(from.q, at.q, s));
        bool now = !landed && u >= 1;
        landed |= now;
        if (PlayerController.current != null) PlayerController.current.Ride(you, now);
    }

    // speeding up gently, then steady
    static float Lift(float t)
    {
        if (t <= 0) return 0;
        const float until = liftFullSpeed / liftSpeedUp;
        return t < until ? 0.5f * liftSpeedUp * t * t : 0.5f * liftFullSpeed * until + liftFullSpeed * (t - until);
    }

    static float Bump(float t) { return t <= 0 ? 0 : Mathf.Exp(-5 * t) * Mathf.Sin(11 * t); }

    // in the air it wanders a little from side to side
    static float Drift(float time, float lift) { return 0.22f * Mathf.Clamp01(lift / 3) * Mathf.Sin(time * 1.7f); }

    void Place(float time, float lift, float drop, float give, float burn)
    {
        float x = at.x + Drift(time, lift);
        float swayX = 2.2f * Mathf.Sin(time * 0.9f) + 0.8f * Mathf.Sin(time * 2.1f + 1), swayZ = 1.6f * Mathf.Sin(time * 0.75f + 2);
        foreach (Part p in parts)
        {
            Entity e = p.entity;
            if (e == null || e.shape4 == null) continue; // not started yet
            if (p.side != null) { e.shape2.meshRenderer.material = p.side; p.side = null; }
            float y = p.tethered ? at.y : at.y + rim + lift;
            e.teleport(new Vector4(p.tethered ? at.x : x, y, at.z, at.q));
            float sway = p.tethered ? 0 : p.stands ? 0.5f * Mathf.Clamp01(lift) : 1;
            Vector3 size = Vector3.one;
            if (p.drops) size = new Vector3(1 + 0.12f * drop, Mathf.Max(0.03f, 1 - drop), 1 + 0.12f * drop); // down onto the grass
            else if (p.glows) size = Vector3.one * (1 + burn * (0.55f + 0.2f * Mathf.Sin(time * 23)) + 0.06f * Mathf.Sin(time * 5));
            else if (!p.tethered && !p.stands) size = new Vector3(1 + 0.5f * give, 1 - give, 1 + 0.5f * give);
            if (p.side4 != 0 && !finish.Over(at.q + p.side4 * pegs)) size = Vector3.zero;
            e.shape3.transform.rotation = Quaternion.Euler(swayZ * sway, 0, swayX * sway);
            e.shape3.transform.localScale = size;
            e.shape2.transform.rotation = Quaternion.Euler(0, 0, swayX * sway);
            e.shape2.transform.localScale = new Vector3(size.x, size.y, 0.1f); // a thin slice, or ropes look like planks at the view's edge
            e.shape2.transform.position += new Vector3(0, 0, p.depth);
            e.shape2.resetLastPhysicalposition(e.shape2.transform.position); // or the entity takes it for a push
        }
        if (parts[0].entity != null && parts[0].entity.shape4 != null)
        {
            parts[0].entity.shape3.meshRenderer.material.SetFloat("_Burn", burn);
            parts[0].entity.shape2.meshRenderer.material.SetFloat("_Burn", burn);
        }
        // its shadow on the grass, in the 3D view, fading as it rises
        bool here = parts[0].entity != null && parts[0].entity.shape3 != null && parts[0].entity.shape3.gameObject.activeSelf;
        if (shadow.activeSelf != here) shadow.SetActive(here);
        shadow.transform.position = new Vector3(at.x, at.y + 0.075f, at.z);
        shadow.transform.localScale = new Vector3(1, 1, 1) * (2.5f + 0.15f * lift);
        var block = new MaterialPropertyBlock();
        block.SetColor("_Color", new Color(0.12f, 0.05f, 0.16f, 0.6f / (1 + 0.6f * lift)));
        shadow.GetComponent<MeshRenderer>().SetPropertyBlock(block);
    }
}
