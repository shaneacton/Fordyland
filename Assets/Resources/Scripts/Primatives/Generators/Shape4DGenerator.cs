using UnityEngine;

/// <summary>Makes an entity's 4D shape, centred where the entity's position should be, and says where it starts.</summary>
public abstract class Shape4DGenerator : MonoBehaviour
{
    public float x;
    public float y;
    public float z;
    public float q;

    public abstract Mesh4 getShape();

    public abstract float getMass();

    public Vector4 getPosition()
    {
        return new Vector4(x, y, z, q);
    }
}
