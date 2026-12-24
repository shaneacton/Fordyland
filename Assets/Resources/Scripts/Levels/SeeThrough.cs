using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The 3D camera never moves closer for a wall: it keeps the distance its route gives, so the level stays in view.
/// Instead, a solid piece that stands between the camera and the player fades to see-through in the 3D view (with
/// the pieces that dress it, named "its name (...)"), and back once it is out of the way. Needs a material with
/// _Fade (Shaders/Isle.shader). The side view keeps the solid look.
/// </summary>
public static class SeeThrough
{
    const float fadeTime = 0.18f;   // seconds from solid to see-through
    const float linger = 0.15f;     // stays see-through this long after it last hid the player, so it never flickers

    class Ghost
    {
        public MeshRenderer renderer;
        public Material solid, faded;
        public float fade, lastHid;
    }

    static readonly Dictionary<Shape4DRenderer, List<Ghost>> ghosts = new Dictionary<Shape4DRenderer, List<Ghost>>();
    static readonly List<Shape4DRenderer> done = new List<Shape4DRenderer>();
    static readonly int fadeId = Shader.PropertyToID("_Fade"), zWriteId = Shader.PropertyToID("_ZWrite");

    /// <summary>Once a frame, with the places on the player that must be seen.</summary>
    public static void UpdateFrom(Vector3 camera, Vector3 top, Vector3 middle, int layerMask, Collider player)
    {
        Look(top, camera, layerMask, player);
        Look(middle, camera, layerMask, player);

        done.Clear();
        foreach (var pair in ghosts)
        {
            bool solidAgain = true;
            foreach (Ghost g in pair.Value)
            {
                if (g.renderer == null) { Object.Destroy(g.faded); continue; } // its level is gone
                bool hides = Time.time - g.lastHid <= linger;
                g.fade = Mathf.MoveTowards(g.fade, hides ? 1 : 0, Time.deltaTime / fadeTime);
                g.faded.SetFloat(fadeId, g.fade);
                if (g.fade > 0 || hides) solidAgain = false;
            }
            if (solidAgain) done.Add(pair.Key);
        }
        foreach (Shape4DRenderer piece in done)
        {
            foreach (Ghost g in ghosts[piece])
            {
                if (g.renderer == null) continue;
                g.renderer.sharedMaterial = g.solid;
                Object.Destroy(g.faded);
            }
            ghosts.Remove(piece);
        }
    }

    static void Look(Vector3 from, Vector3 camera, int layerMask, Collider player)
    {
        Vector3 way = camera - from;
        foreach (RaycastHit hit in Physics.RaycastAll(from, way.normalized, way.magnitude, layerMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider == player) continue;
            var shape = hit.collider.GetComponentInParent<Shape4DRenderer>();
            var piece = PieceOf(shape);
            if (piece == null || piece.decoration) continue; // passing a tree changes nothing
            List<Ghost> list;
            if (!ghosts.TryGetValue(shape, out list)) ghosts[shape] = list = Begin(shape, piece);
            foreach (Ghost g in list) g.lastHid = Time.time;
        }
    }

    static LevelPiece PieceOf(Shape4DRenderer shape)
    {
        return shape != null && shape.ownerEntity != null ? shape.ownerEntity.shapeGenerator as LevelPiece : null;
    }

    static List<Ghost> Begin(Shape4DRenderer shape, LevelPiece piece)
    {
        var list = new List<Ghost>();
        Add(list, shape);
        foreach (Shape4DRenderer other in Object.FindObjectsOfType<Shape4DRenderer>())
        {
            LevelPiece p = PieceOf(other);
            if (other != shape && p != null && p.displayName.StartsWith(piece.displayName + " (")) Add(list, other);
        }
        return list;
    }

    static void Add(List<Ghost> list, Shape4DRenderer shape)
    {
        MeshRenderer r = shape.shape3Rend != null ? shape.shape3Rend.meshRenderer : null;
        if (r == null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty(fadeId)) return;
        var faded = new Material(r.sharedMaterial) { renderQueue = 2900 }; // after everything solid and the sky
        faded.SetFloat(zWriteId, 0);
        list.Add(new Ghost { renderer = r, solid = r.sharedMaterial, faded = faded });
        r.sharedMaterial = faded;
    }
}
