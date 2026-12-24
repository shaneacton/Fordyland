using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Arrows that point the way in the first levels (Levels.Level.arrows: Bounce meadow, Ridge run, Switchback isles).
/// An arrow shows in one view only, the one the way runs through there, so it also says which view to look at:
/// - Ahead: lies on the ground in the 3D view, pointing +z, at whatever q you are at within qMin..qMax.
/// - Right: hangs in the air in the side view, pointing +q, behind you and the walkers, while your z is in zMin..zMax.
/// Cream with a plum edge, a look nothing else has. Each nudges gently the way it points. LevelManager spawns and
/// moves them; they are never solid.
/// </summary>
public class WayArrow
{
    public bool right;
    public float y, z, q;  // Ahead: the ground's height, and where in z. Right: the arrow's middle, and where in q
    public float qMin = float.NegativeInfinity, qMax = float.PositiveInfinity;
    public float zMin = float.NegativeInfinity, zMax = float.PositiveInfinity;

    const float hang = 2.7f; // how far above the ground a side-view arrow's middle hangs: over your head and the walkers'

    public static WayArrow Ahead(double z, double ground, double qMin = -1000, double qMax = 1000)
    {
        return new WayArrow { z = (float)z, y = (float)ground, qMin = (float)qMin, qMax = (float)qMax };
    }

    public static WayArrow Right(double q, double ground, double zMin = -1000, double zMax = 1000)
    {
        return new WayArrow { right = true, q = (float)q, y = (float)ground + hang, zMin = (float)zMin, zMax = (float)zMax };
    }

    static readonly Color cream = new Color(1f, 0.96f, 0.8f), plum = new Color(0.27f, 0.13f, 0.31f);
    static Material fillMaterial, edgeMaterial;

    public static Material FillMaterial { get { return fillMaterial ?? (fillMaterial = Flat(cream)); } }
    public static Material EdgeMaterial { get { return edgeMaterial ?? (edgeMaterial = Flat(plum)); } }

    static Material Flat(Color c) { return new Material(Shader.Find("Unlit/Color")) { color = c }; }

    /// <summary>The arrow round the origin: a shaft and a three-sided head, 'edge' wider all round.</summary>
    public Mesh4 Shape(double edge)
    {
        // lying down, pointing +z; the fill's top is a little over the edge's, both over the grass carpet (0.04)
        // and under the player's shadow (PlayerFeel)
        const double deep = 1;
        double top = edge > 0 ? 0.065 : 0.09;
        Mesh4 shaft = Decor4.Block(-0.27 - edge, 0.27 + edge, 0, top, -1.1 - edge, 0.3, -deep, deep);
        Mesh4 head = Decor4.Loft(new Vec4(0, 0, 0.45, 0), new[] { 0, top }, new[] { 0.85 + 2 * edge, 0.85 + 2 * edge },
                                 Decor4.Along(-deep, deep, 2, null, null), 3);
        // Loft's first corner points along +x: turn it to +z
        head = head.Transformed(p => new Vec4(-(p.z - 0.45), p.y, p.x + 0.45, p.q));
        Mesh4 flat = Mesh4.Combine(shaft, head);
        if (!right) return flat;
        // standing up in q and y: what was ahead is right, what was across is up, and thick in x and z
        return flat.Transformed(p => new Vec4(p.q, -p.x, (p.y - 0.03) * 20, p.z));
    }

    /// <summary>Puts one of its two parts where it belongs now, in its own view only.</summary>
    public void Place(Entity e, bool isEdge, Vector4 me, float time)
    {
        if (e == null || e.shape4 == null) return;
        bool shown = me.q >= qMin && me.q <= qMax && me.z >= zMin && me.z <= zMax;
        e.shape3.meshRenderer.enabled = shown && !right;
        e.shape2.meshRenderer.enabled = shown && right;
        if (!shown) return;
        float nudge = 0.14f * Mathf.Sin(time * 3.2f);
        if (!right) { e.teleport(new Vector4(0, y, z + nudge, me.q)); return; }
        e.teleport(new Vector4(me.x, y, me.z, q + nudge));
        // the side view's slices all lie equally deep: the arrow goes behind you and the walkers, its edge last
        e.shape2.transform.position += new Vector3(0, 0, isEdge ? 0.04f : 0.02f);
    }
}
