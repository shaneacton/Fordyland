using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Entity : MonoBehaviour
{
    public enum PositionType {
        PLAYER_RELATIVE, ABSOLUTE 
    }

    public PositionType positionType = PositionType.ABSOLUTE;
    public bool useGravity;
    public bool isKinematic;

    private Vector4 position = Vector4.zero;
    private Vector4 pendingMovement = Vector4.zero;
    [NonSerialized] public Shape4DRenderer shape4;
    [NonSerialized] public Shape3DRenderer shape3;
    [NonSerialized] public Shape3DRenderer shape2;

    public Shape4DGenerator shapeGenerator;
    public Material material;

    HashSet<Entity> subEntities;

    private void Start()
    {
        start();
    }

    protected void start()
    {
        subEntities = new HashSet<Entity>();

        generateShape();
        setPosition(shapeGenerator.getPosition(), true);//move objects away before turing on colliders
        configurePhysics();
    }

    private void Update()
    {
        if (shape4 == null) { return; }
        shape4.checkIfMovedPhysically();
    }

    public Vector4 getPosition() {
        return position;
    }

    /// <summary>The player moves its own bodies; this only records where they are, without moving them.</summary>
    public void recordPosition(Vector4 newPos) {
        position = newPos;
    }

    public void movePosition(Vector4 movement) {
        pendingMovement += movement;
    }

    // Physics moves the bodies only on its own steps. Moving them from Update would lose the movement of every frame
    // between two steps, because Update copies the bodies' positions back.
    protected void FixedUpdate()
    {
        if (pendingMovement.magnitude == 0) return;
        Vector4 movement = pendingMovement;
        pendingMovement = Vector4.zero;
        setPosition(position + movement);
    }

    /// <summary>Puts the entity somewhere at once, standing still, forgetting any movement not yet applied.</summary>
    public void teleport(Vector4 newPos)
    {
        pendingMovement = Vector4.zero;
        setPosition(newPos, true);
        foreach (Shape3DRenderer part in new[] { shape3, shape2 })
        {
            if (part == null || part.body == null) continue;
            part.body.position = part.transform.position;
            if (!part.body.isKinematic)
            {
                part.body.velocity = Vector3.zero;
                part.body.angularVelocity = Vector3.zero;
            }
        }
    }

    public void setPosition(Vector4 newPos, bool force = false) {
        position = newPos * 1;
        updateSubshapePhysicalPositions(force);
    }

    public void generateShape()
    {
        Mesh4 shape4 = shapeGenerator.getShape();
        //Debug.Log("creating shape renderer for entity " + gameObject);
        GameObject rendererObject = Instantiate<GameObject>(SceneRenderer.object4DRendererPrefab);
        rendererObject.transform.position = Vector3.zero;
        Shape4DRenderer renderer = rendererObject.GetComponent<Shape4DRenderer>();
        renderer.setShape(shape4, positionType, this);
        shape3 = renderer.shape3Rend;
        shape2 = renderer.shape2Rend;
        this.shape4 = renderer;
        SceneRenderer.registerEntity(this);


        shape3.meshRenderer.material = material;
        shape2.meshRenderer.material = material;


        for (int i = 0; i < shapeGenerator.transform.childCount; i++)
        {
            Transform child = shapeGenerator.transform.GetChild(i);
            Vector3 localPos = child.localPosition;
            Quaternion localRot = child.localRotation;

            child.parent = shape3.transform;
            child.localPosition = localPos;
            child.localRotation = localRot;
        }
    }

    private void configurePhysics()
    {
        LevelPiece piece = shapeGenerator as LevelPiece;
        bool solid = piece == null || piece.solid;
        shape3.meshCollider.enabled = solid;
        shape2.meshCollider.enabled = solid;
        // before the colliders get their slices: one that isn't convex works only on a body physics doesn't move
        shape2.body.isKinematic = isKinematic;
        shape3.body.isKinematic = isKinematic;
        if (piece != null && piece.asDrawn && isKinematic) shape3.meshCollider.convex = shape2.meshCollider.convex = false;
        shape3.refreshCollider();
        shape2.refreshCollider();

        shape2.body.mass = shapeGenerator.getMass();
        shape3.body.mass = shapeGenerator.getMass();

        shape2.body.useGravity = useGravity;
        shape3.body.useGravity = useGravity;
    }

    void updateSubshapePhysicalPositions(bool force = false) {
        //if (positionType == PositionType.PLAYER_RELATIVE) {
        shape2.moveToPysicalPosition(new Vector3(position.q, position.y, 0), force: force, debug: false);
        shape3.moveToPysicalPosition(position.dropQ(), force: force, debug: false);
        //}

    }
}
