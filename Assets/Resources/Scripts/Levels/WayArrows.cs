using UnityEngine;

/// <summary>
/// Arrows that point the way in the side view (Levels.Level.arrows: Ridge run, and the side stretches of Switchback
/// isles). Only there, at the owner's word: the 3D view has none. They point right (+q), hang in the air behind you
/// and the walkers, and nudge gently the way they point. Cream with a plum edge, a look nothing else has.
/// LevelManager spawns and moves them; they are never solid.
/// </summary>
public class WayArrow
{
    public float q, y;     // its middle
    public float zMin = float.NegativeInfinity, zMax = float.PositiveInfinity; // shown while your z is in here

    public float yMin = float.NegativeInfinity, yMax = float.PositiveInfinity; // and your height in here (Spire.cs)
    public float qMin = float.NegativeInfinity, qMax = float.PositiveInfinity; // and your q in here
    public bool left, up;  // points left (-q), or up, instead of right

    const float hang = 2.3f; // how far above the ground its middle hangs: over your head and the walkers'

    /// <summary>An arrow at q, over ground at height 'ground'.</summary>
    public WayArrow(double q, double ground, double zMin = -1000, double zMax = 1000)
    {
        this.q = (float)q; y = (float)ground + hang; this.zMin = (float)zMin; this.zMax = (float)zMax;
    }

    static readonly Color cream = new Color(1f, 0.96f, 0.8f), plum = new Color(0.27f, 0.13f, 0.31f);
    static Material fillMaterial, edgeMaterial;

    public static Material FillMaterial { get { return fillMaterial ?? (fillMaterial = Flat(cream)); } }
    public static Material EdgeMaterial { get { return edgeMaterial ?? (edgeMaterial = Flat(plum)); } }

    // Materials/flat.mat is there only so that this shader is in the build: nothing else refers to it
    public static Material Flat(Color c) { return new Material(Shader.Find("Unlit/Color")) { color = c }; }

    /// <summary>The arrow round the origin: a shaft and a three-sided head, 'edge' wider all round.</summary>
    public static Mesh4 Shape(double edge)
    {
        const double deep = 1; // in x and z, where it keeps to you
        Mesh4 shaft = Decor4.Block(-deep, deep, -0.2 - edge, 0.2 + edge, -deep, deep, -0.85 - edge, 0.25);
        // a loft's rings lie in x and z and its first corner points along +x: turned so that is +q, and z is y
        double r = 0.64 + 2 * edge;
        Mesh4 head = Decor4.Loft(new Vec4(0, 0, 0, 0), new[] { -deep, deep }, new[] { r, r }, Decor4.Along(-deep, deep, 2), 3)
            .Transformed(p => new Vec4(p.y, p.z, p.q, p.x + 0.34));
        return Mesh4.Combine(shaft, head);
    }

    /// <summary>Puts one of its two parts (the arrow, its edge) where it belongs now.</summary>
    public void Place(Entity e, bool isEdge, Vector4 me, float time)
    {
        if (e == null || e.shape4 == null) return;
        bool shown = me.z >= zMin && me.z <= zMax && me.y >= yMin && me.y <= yMax && me.q >= qMin && me.q <= qMax;
        e.shape3.meshRenderer.enabled = false;
        e.shape2.meshRenderer.enabled = shown;
        if (!shown) return;
        float nudge = 0.14f * Mathf.Sin(time * 3.2f);
        e.teleport(new Vector4(me.x, up ? y + nudge : y, me.z, up ? q : q + nudge));
        e.shape2.transform.localRotation = up ? Quaternion.Euler(0, 0, 90) : left ? Quaternion.Euler(0, 0, 180) : Quaternion.identity;
        // the side view's slices all lie equally deep: the arrow goes behind you and the walkers, its edge last
        e.shape2.transform.position += new Vector3(0, 0, isEdge ? 0.04f : 0.02f);
    }
}
