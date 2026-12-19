/// <summary>A piece of a level built in code (Levels.cs): its 4D shape is handed to it before its entity starts.</summary>
public class LevelPiece : Shape4DGenerator
{
    public string displayName = "Platform";
    public string kind = "platform";
    [System.NonSerialized] public Mesh4 shape;

    public override Mesh4 getShape() { return shape; }

    public override float getMass() { return 50; }
}
