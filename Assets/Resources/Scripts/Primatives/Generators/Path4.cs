/// <summary>A round platform, wider at the top, that slides from one place to another as you move along q.</summary>
public class Path4 : Shape4DGenerator
{
    static readonly Vec4 start = new Vec4(0, 0, 0, -5);
    static readonly Vec4 end = new Vec4(25, 0, 5, 10);
    const double height = 5, bottomRadius = 5, topRadius = 7.5;
    const int sides = 12;

    /// <summary>The same path, for levels that are built in code (Levels.cs).</summary>
    public static Mesh4 Shape() { return Shapes4.SweptPlatform(start, end, height, bottomRadius, topRadius, sides); }

    public override Mesh4 getShape() { return Shape(); }

    public override float getMass() { return 50; }
}
