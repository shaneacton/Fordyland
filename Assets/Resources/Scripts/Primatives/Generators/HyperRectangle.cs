using UnityEngine;

public class HyperRectangle : HyperCube
{
    public float xWid, yWid, zWid, qWid;

    public override Mesh4 getShape() { return Shapes4.Box(xWid, yWid, zWid, qWid); }

    public override float getMass()
    {
        return Mathf.Pow(xWid * yWid * zWid * qWid, 1f / 4f);
    }
}
