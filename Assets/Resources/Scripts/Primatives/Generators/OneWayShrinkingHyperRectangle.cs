/// <summary>A 4D block that gets narrower in every other dimension as you go along each one.</summary>
public class OneWayShrinkingHyperRectangle : HyperRectangle
{
    public float xShrink, yShrink, zShrink, qShrink;

    public override Mesh4 getShape() { return base.getShape().Transformed(shrink); }

    Vec4 shrink(Vec4 corner)
    {
        double[] at = { corner.x, corner.y, corner.z, corner.q };
        float[] widths = { xWid, yWid, zWid, qWid };
        float[] shrinks = { xShrink, yShrink, zShrink, qShrink };
        for (int dim = 0; dim < 4; dim++)
        {
            double progress = at[dim] / widths[dim] + 0.5;
            for (int other = 0; other < 4; other++)
            {
                if (other != dim) at[other] *= 1 - progress * shrinks[dim];
            }
        }
        return new Vec4(at[0], at[1], at[2], at[3]);
    }
}
