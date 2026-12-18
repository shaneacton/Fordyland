public class HyperCube : Shape4DGenerator
{
    public float h;

    public override Mesh4 getShape() { return Shapes4.Box(h, h, h, h); }

    public override float getMass() { return h; }
}
