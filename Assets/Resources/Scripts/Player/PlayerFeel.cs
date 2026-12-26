using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How the player's movement looks, in both views. Nothing here touches physics.
///
/// - Squash and stretch: each view's cube is drawn by a child copy ("Look") of its mesh, scaled from its bottom; the
///   real renderer is switched off and the collider never changes. A spring brings it back after a jump or landing.
/// - A soft round shadow on whatever is under the cube, smaller and fainter the higher it is.
/// - Dust puffs when it lands, jumps off the ground, double jumps or kicks off a wall.
///
/// It uses scaled time, so it stands still while Squench pauses or the level picker is open.
/// </summary>
public class PlayerFeel : MonoBehaviour
{
    public enum Jump { Ground, Air, Wall }

    // squash and stretch
    const float springStiffness = 320f, springDamping = 17f, springStep = 1f / 60;
    static readonly Vector3 jumpStretch = new Vector3(0.78f, 1.3f, 0.78f);
    static readonly Vector3 airJumpStretch = new Vector3(0.86f, 1.18f, 0.86f);
    const float maxLandingSquash = 0.42f;     // how flat a hard landing gets it (0.42: to 58% of its height)
    const float landingSpeedForFullSquash = 16f;

    // shadow
    const float shadowReach = 10f;            // no shadow when nothing is this close below
    const float shadowAlpha = 0.7f;
    static readonly Color shadowColor = new Color(0.12f, 0.05f, 0.16f, 1f); // plum, to sit in the dusk light

    // dust
    static readonly Color dustColor = new Color(1f, 0.9f, 0.78f, 1f);
    const int maxPuffs = 48;

    class View
    {
        public Shape3DRenderer part;
        public bool side;                // the side view: flat, q across, seen from -z
        public MeshRenderer look;
        public Transform lookT;
        public MeshRenderer shadow;
        public Transform shadowT;
        public bool hasGround;
        public float height = 99;        // of the cube above the ground below it
        public LemurRig rig;
        public Vector3 groundPoint, groundNormal;
    }

    class Puff
    {
        public Transform t;
        public MeshRenderer r;
        public Vector3 velocity;
        public float age, life, size0, size1;
        public bool side;
    }

    Player player;
    View v3, v2;
    readonly LemurTail tail = new LemurTail(); // one swing, shown by the lemur of both views
    Vector3 squash = Vector3.one, squashVelocity;
    readonly List<Puff> puffs = new List<Puff>();
    MaterialPropertyBlock block;

    static Material softMaterial;
    static Mesh flatQuad, uprightQuad;

    public static PlayerFeel For(Player p)
    {
        var feel = p.gameObject.GetComponent<PlayerFeel>() ?? p.gameObject.AddComponent<PlayerFeel>();
        feel.player = p;
        return feel;
    }

    // ------------------------------------------------------------------ what the controller tells it

    public void Jumped(Jump kind)
    {
        squash = kind == Jump.Air ? airJumpStretch : jumpStretch;
        squashVelocity = Vector3.zero;
        if (!Ready()) return;
        Whip(kind == Jump.Air ? LemurTail.Kick.Air : kind == Jump.Wall ? LemurTail.Kick.Wall : LemurTail.Kick.Jump, 1);
        if (kind == Jump.Air)
        {
            // a little ring of air where it kicked off nothing
            Burst(v3, Bottom(v3), Vector3.up, 6, 1.4f, 0.6f);
            Burst(v2, Bottom(v2), Vector3.up, 2, 1.4f, 0.6f);
        }
        else
        {
            if (v3.hasGround) Burst(v3, v3.groundPoint, v3.groundNormal, 4, 1.1f, 0.55f);
            if (v2.hasGround) Burst(v2, v2.groundPoint, v2.groundNormal, 2, 1.1f, 0.55f);
        }
    }

    public void WallKick(Vector3 wall3, Vector3 wall2)
    {
        Jumped(Jump.Wall);
        if (!Ready()) return;
        if (wall3 != Vector3.zero) Burst(v3, Middle(v3) - wall3 * Half(v3), wall3, 4, 1.2f, 0.6f);
        if (wall2 != Vector3.zero) Burst(v2, Middle(v2) - wall2 * Half(v2), wall2, 2, 1.2f, 0.6f);
    }

    /// <summary>The tail whip: once round, with a ring of dust off the ground.</summary>
    public void Whirl()
    {
        tail.Whirl();
        if (!Ready()) return;
        if (v3.hasGround && v3.height < 0.3f) Burst(v3, v3.groundPoint, v3.groundNormal, 8, 2.2f, 0.7f);
        if (v2.hasGround && v2.height < 0.3f) Burst(v2, v2.groundPoint, v2.groundNormal, 2, 2.2f, 0.7f);
    }

    /// <summary>In a tail whip: the tail has come round to what is this way of you, in x and z or, when 'along q', in q.</summary>
    public bool TailPast(Vector4 away, bool alongQ)
    {
        if (!Ready()) return true;
        return alongQ ? v2.rig.TailPast(away.q >= 0 ? 90 : -90) : v3.rig.TailPast(Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg);
    }

    public void Landed(float speed)
    {
        float a = Mathf.Clamp01(speed / landingSpeedForFullSquash);
        float flat = 0.12f + maxLandingSquash * a;
        float wide = Mathf.Sqrt(1f / (1f - flat)); // keep its volume
        squash = new Vector3(wide, 1f - flat, wide);
        squashVelocity = Vector3.zero;
        if (!Ready()) return;
        Whip(LemurTail.Kick.Land, a);
        int n = 4 + Mathf.RoundToInt(6 * a);
        float strength = 0.6f + 1.2f * a;
        if (v3.hasGround) Burst(v3, v3.groundPoint, v3.groundNormal, n, strength, 0.5f + 0.5f * a);
        if (v2.hasGround) Burst(v2, v2.groundPoint, v2.groundNormal, 2 + Mathf.RoundToInt(2 * a), strength, 0.5f + 0.5f * a);
    }

    void Whip(LemurTail.Kick kind, float amount)
    {
        tail.Whip(kind, amount);
    }

    // ------------------------------------------------------------------ setting up

    bool Ready()
    {
        if (v3 != null) return true;
        if (player == null || player.shape3 == null || player.shape2 == null) return false;
        if (player.shape3.meshFilter.sharedMesh == null || player.shape2.meshFilter.sharedMesh == null) return false;
        MakeShared();
        block = new MaterialPropertyBlock();
        v3 = MakeView(player.shape3, false);
        v2 = MakeView(player.shape2, true);
        return true;
    }

    static void MakeShared()
    {
        if (softMaterial != null) return;
        // a soft round blob: dark in the middle, fading to nothing at the rim
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Soft blob" };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2 - 1, dy = (y + 0.5f) / size * 2 - 1;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1 - d);
                a = a * a * (3 - 2 * a); // smooth
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        softMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex, name = "Player shadow and dust" };
        flatQuad = Quad(true);
        uprightQuad = Quad(false);
    }

    /// <summary>A soft plum shadow lying flat, for the balloon (Balloon.cs): scale it to its width.</summary>
    public static GameObject GroundShadow(int layer)
    {
        MakeShared();
        var go = new GameObject("Balloon shadow") { layer = layer };
        go.AddComponent<MeshFilter>().sharedMesh = flatQuad;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = softMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    // a unit quad: lying flat (facing up), or upright (facing -z, towards the side view's camera)
    static Mesh Quad(bool flat)
    {
        var m = new Mesh { name = flat ? "Flat quad" : "Upright quad" };
        Vector3 a = flat ? new Vector3(-0.5f, 0, -0.5f) : new Vector3(-0.5f, -0.5f, 0);
        Vector3 b = flat ? new Vector3(0.5f, 0, -0.5f) : new Vector3(0.5f, -0.5f, 0);
        Vector3 c = flat ? new Vector3(0.5f, 0, 0.5f) : new Vector3(0.5f, 0.5f, 0);
        Vector3 d = flat ? new Vector3(-0.5f, 0, 0.5f) : new Vector3(-0.5f, 0.5f, 0);
        m.vertices = new[] { a, b, c, d };
        m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        m.triangles = flat ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateBounds();
        return m;
    }

    View MakeView(Shape3DRenderer part, bool side)
    {
        var v = new View { part = part, side = side };

        // the copy that squashes and stretches (a child, so it moves and turns with the cube)
        var look = new GameObject("Look");
        look.layer = part.gameObject.layer;
        look.transform.SetParent(part.transform, false);
        look.AddComponent<MeshFilter>().sharedMesh = part.meshFilter.sharedMesh;
        v.look = look.AddComponent<MeshRenderer>();
        v.look.sharedMaterials = part.meshRenderer.sharedMaterials;
        v.lookT = look.transform;
        v.look.enabled = false;                 // the lemur (Lemur.cs) is drawn instead of the cube
        v.rig = new LemurRig(part.transform, side, tail);
        part.meshRenderer.enabled = false;

        // the shadow: not a child of the cube, so it is no part of what Squench outlines as "you"
        var shadow = new GameObject(side ? "Player shadow (side view)" : "Player shadow (3D view)");
        shadow.layer = part.gameObject.layer;
        shadow.AddComponent<MeshFilter>().sharedMesh = side ? uprightQuad : flatQuad;
        v.shadow = shadow.AddComponent<MeshRenderer>();
        v.shadow.sharedMaterial = softMaterial;
        v.shadow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        v.shadow.receiveShadows = false;
        v.shadowT = shadow.transform;
        return v;
    }

    void OnDestroy()
    {
        foreach (View v in new[] { v3, v2 })
            if (v != null && v.shadowT != null) Destroy(v.shadowT.gameObject);
        foreach (View v in new[] { v3, v2 }) if (v != null && v.rig != null) v.rig.Destroy();
        foreach (Puff p in puffs) if (p.t != null) Destroy(p.t.gameObject);
    }

    // ------------------------------------------------------------------ every frame

    void LateUpdate()
    {
        if (!Ready()) return;
        float dt = Time.deltaTime;

        // a spring back to its own shape, a little bouncy; in short steps, or a slow frame would blow the cube up
        for (float left = Mathf.Min(dt, 0.35f); left > 0; left -= springStep)
        {
            float h = Mathf.Min(left, springStep);
            Vector3 accel = (Vector3.one - squash) * springStiffness - squashVelocity * springDamping;
            squashVelocity += accel * h;
            squash += squashVelocity * h;
        }

        foreach (View v in new[] { v3, v2 })
        {
            Keep(v);
            Shadow(v);
        }
        Vector3 speed3 = v3.rig.Measure(dt), speed2 = v2.rig.Measure(dt);
        bool grounded = LemurRig.Grounded(Mathf.Min(v3.height, v2.height), v3.part.meshCollider.bounds.size.y);
        tail.Update(dt, speed3, speed2, grounded);
        tail.KeepClear(dt, v3.rig, v2.rig);
        v3.rig.Update(dt, squash, v3.height);
        v2.rig.Update(dt, squash, v2.height);
        Puffs(dt);
    }

    // the look follows the real cube: its mesh, its material, its being shown, and the squash
    void Keep(View v)
    {
        var mf = v.lookT.GetComponent<MeshFilter>();
        if (mf.sharedMesh != v.part.meshFilter.sharedMesh) mf.sharedMesh = v.part.meshFilter.sharedMesh;
        if (v.look.sharedMaterial != v.part.meshRenderer.sharedMaterial) v.look.sharedMaterials = v.part.meshRenderer.sharedMaterials;
        if (v.part.meshRenderer.enabled) v.part.meshRenderer.enabled = false;

        Vector3 s = v.side ? new Vector3(squash.x, squash.y, 1) : squash;
        Mesh mesh = mf.sharedMesh;
        float bottom = mesh != null ? mesh.bounds.min.y : 0;
        v.lookT.localScale = s;
        v.lookT.localPosition = new Vector3(0, bottom * (1 - s.y), 0); // the bottom stays where it is
    }

    void Shadow(View v)
    {
        Collider own = v.part.meshCollider;
        v.hasGround = false;
        v.height = 99;
        if (own != null && own.enabled && v.part.gameObject.activeInHierarchy)
        {
            Bounds b = own.bounds;
            float best = float.MaxValue;
            foreach (RaycastHit hit in Physics.RaycastAll(b.center, Vector3.down, shadowReach + b.extents.y, 1 << v.part.gameObject.layer, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == own || hit.normal.y < 0.3f || hit.distance >= best) continue;
                best = hit.distance;
                v.groundPoint = hit.point;
                v.groundNormal = hit.normal;
                v.hasGround = true;
            }
            if (v.hasGround)
            {
                float height = Mathf.Max(0, best - b.extents.y);
                v.height = height;
                float near = 1 - Mathf.Clamp01(height / shadowReach);
                float width = 2 * Mathf.Max(b.extents.x, v.side ? 0 : b.extents.z);
                float size = width * (1.1f + 0.9f * near); // wider than the cube, so it shows round it
                SetColor(v.shadow, shadowColor, shadowAlpha * (0.25f + 0.75f * near * near));
                if (v.side)
                {
                    // seen side on, the round shadow is a thin dark smudge along the top of the ground
                    v.shadowT.position = new Vector3(v.groundPoint.x, v.groundPoint.y, -Slicer.SideDepth * 0.5f - 0.01f);
                    v.shadowT.rotation = Quaternion.identity;
                    v.shadowT.localScale = new Vector3(size * 1.1f, size * 0.45f, 1);
                }
                else
                {
                    v.shadowT.position = v.groundPoint + v.groundNormal * 0.07f; // above the grass carpet (Dusk: 0.04 over the solid top)
                    v.shadowT.rotation = Quaternion.FromToRotation(Vector3.up, v.groundNormal);
                    v.shadowT.localScale = new Vector3(size, 1, size);
                }
            }
        }
        if (v.hasGround) v.shadowT.position += v.rig.Clear; // under him, not under the cube
        if (v.shadow.enabled != v.hasGround) v.shadow.enabled = v.hasGround;
    }

    // ------------------------------------------------------------------ dust

    Vector3 Bottom(View v)
    {
        Bounds b = v.part.meshCollider.bounds;
        return new Vector3(b.center.x, b.min.y, v.side ? -Slicer.SideDepth * 0.5f - 0.02f : b.center.z);
    }

    Vector3 Middle(View v)
    {
        Bounds b = v.part.meshCollider.bounds;
        return new Vector3(b.center.x, b.center.y, v.side ? -Slicer.SideDepth * 0.5f - 0.02f : b.center.z);
    }

    float Half(View v) { return v.part.meshCollider.bounds.extents.x; }

    // puffs spread along the surface (normal: which way the surface faces)
    void Burst(View v, Vector3 at, Vector3 normal, int count, float speed, float size)
    {
        float cube = 2 * Half(v);
        Vector3 t1 = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
        Vector3 t2 = Vector3.Cross(normal, t1);
        float turn = Random.value * Mathf.PI * 2;
        for (int i = 0; i < count; i++)
        {
            Vector3 dir;
            if (v.side)
            {
                // the side view is flat: puffs go left and right along the surface (and a little off it)
                Vector3 along = new Vector3(normal.y, -normal.x, 0).normalized;
                if (along.sqrMagnitude < 0.5f) along = Vector3.right;
                dir = along * (i % 2 == 0 ? 1 : -1) * (0.8f + 0.4f * Random.value) + normal * (0.25f + 0.2f * Random.value);
            }
            else
            {
                float ang = turn + i * Mathf.PI * 2 / count + Random.Range(-0.3f, 0.3f);
                dir = (t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang)) * (0.8f + 0.4f * Random.value) + normal * (0.2f + 0.2f * Random.value);
            }
            Puff p = NewPuff(v);
            if (p == null) return;
            p.t.position = at + normal * cube * 0.15f + (v.side ? Vector3.zero : dir * cube * 0.2f);
            p.velocity = dir * speed;
            p.age = 0;
            p.life = Random.Range(0.32f, 0.5f);
            p.size0 = cube * size * Random.Range(0.6f, 0.9f);
            p.size1 = p.size0 * 2.4f;
            p.side = v.side;
        }
    }

    Puff NewPuff(View v)
    {
        Puff free = null;
        foreach (Puff p in puffs) if (!p.t.gameObject.activeSelf) { free = p; break; }
        if (free == null)
        {
            if (puffs.Count >= maxPuffs) return null;
            var go = new GameObject("Dust puff");
            go.AddComponent<MeshFilter>().sharedMesh = uprightQuad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = softMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            free = new Puff { t = go.transform, r = r };
            puffs.Add(free);
        }
        free.t.gameObject.layer = v.part.gameObject.layer;
        free.t.gameObject.SetActive(true);
        return free;
    }

    void Puffs(float dt)
    {
        Camera cam3 = SceneRenderer.singleton != null ? SceneRenderer.singleton.camera3D : null;
        foreach (Puff p in puffs)
        {
            if (!p.t.gameObject.activeSelf) continue;
            p.age += dt;
            if (p.age >= p.life) { p.t.gameObject.SetActive(false); continue; }
            float k = p.age / p.life;
            p.velocity *= Mathf.Exp(-6f * dt);   // air slows them
            p.velocity += Vector3.up * 0.6f * dt; // and they drift up a little
            p.t.position += p.velocity * dt;
            float s = Mathf.Lerp(p.size0, p.size1, 1 - (1 - k) * (1 - k));
            p.t.localScale = new Vector3(s, s, s);
            // each puff faces its view's camera (the side view's looks straight along z)
            if (p.side) p.t.rotation = Quaternion.identity;
            else if (cam3 != null) p.t.rotation = cam3.transform.rotation;
            SetColor(p.r, dustColor, 0.7f * (1 - k) * (1 - k));
        }
    }

    void SetColor(Renderer r, Color c, float alpha)
    {
        c.a = alpha;
        r.GetPropertyBlock(block);
        block.SetColor("_Color", c);
        r.SetPropertyBlock(block);
    }
}
