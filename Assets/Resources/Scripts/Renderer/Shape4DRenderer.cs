using UnityEngine;
using static Entity;

/// <summary>Shows one 4D shape in both views: its slice at the player's q, and its slice at the player's x and z.</summary>
public class Shape4DRenderer : MonoBehaviour
{
    static readonly Slicer slicer = new Slicer();
    static readonly Slice slice = new Slice();

    Mesh4 shape4;
    public GameObject objectRendererPrefab;

    public Shape3DRenderer shape3Rend;
    public Shape3DRenderer shape2Rend;
    public Entity ownerEntity;

    // Where the slices now shown were cut, so that the same slice is not cut again.
    float? shownQ;
    int shownBand = -2; // the band of q (Mesh4.BandAt) the 3D view's slice was cut in
    Vector2? shownXZ;

    public void setShape(Mesh4 shape4, PositionType posType, Entity owner) {
        this.shape4 = shape4;
        this.ownerEntity = owner;

        GameObject object3D = Instantiate<GameObject>(objectRendererPrefab);
        GameObject object2D = Instantiate<GameObject>(objectRendererPrefab);
        object3D.transform.parent = transform;
        object2D.transform.parent = transform;

        shape3Rend = object3D.GetComponent<Shape3DRenderer>();
        shape2Rend = object2D.GetComponent<Shape3DRenderer>();

        object2D.layer = LayerMask.NameToLayer("2D");
        object3D.layer = LayerMask.NameToLayer("3D");

        shape2Rend.start();
        shape3Rend.start();

        update3DMesh(posType);
        update2DMesh(posType);
    }

    public void checkIfMovedPhysically() {
        // if the physics engine has moved either the 2d, or 3d shape - refresh the pos4 of the entity to reflect
        bool movedPhysically3D = shape3Rend.checkMovedPhysicallyAndUpdate();
        bool movedPhysically2D = shape2Rend.checkMovedPhysicallyAndUpdate();

        if (movedPhysically3D || movedPhysically2D) {
            Vector3 position3 = shape3Rend.transform.position;
            ownerEntity.setPosition(new Vector4(position3.x, position3.y, position3.z, shape2Rend.transform.position.x));
        }
    }

    public void update3DMesh(PositionType posType) {
        float q = posType == PositionType.PLAYER_RELATIVE ? 0 : SceneRenderer.q - ownerEntity.getPosition().q;
        if (q == shownQ) return;
        shownQ = q;
        // most ground is the same all along its stretch of q: then what is shown, and its collider, still hold
        int band = shape4.BandAt(q);
        if (band == shownBand && shape4.BandIsStill(band)) return;
        bool onlyMoved = band == shownBand && band >= 0; // the same triangles in the same order, their corners elsewhere
        shownBand = band;
        slicer.SliceQ(shape4, q, slice);
        shape3Rend.updateMesh(slice, onlyMoved);
    }

    public void update2DMesh(PositionType posType)
    {
        Vector2 xz = posType == PositionType.PLAYER_RELATIVE ? Vector2.zero :
            new Vector2(SceneRenderer.x - ownerEntity.getPosition().x, SceneRenderer.z - ownerEntity.getPosition().z);
        if (shownXZ.HasValue && xz.x == shownXZ.Value.x && xz.y == shownXZ.Value.y) return;
        shownXZ = xz;
        slicer.SliceXZ(shape4, xz.x, xz.y, slice);
        shape2Rend.updateMesh(slice);
    }
}
