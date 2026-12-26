/// <summary>A piece of a level built in code (Levels.cs): its 4D shape is handed to it before its entity starts.</summary>
public class LevelPiece : Shape4DGenerator
{
    public string displayName = "Platform";
    public string kind = "platform";
    [System.NonSerialized] public Mesh4 shape;
    public bool solid = true; // false: drawn, but nothing collides with it (the finish line)
    public bool asDrawn;      // Levels.Piece.asDrawn: its collider has the dents it is drawn with
    public bool decoration;   // Levels.Piece.decoration: the camera looks past it

    public override Mesh4 getShape() { return shape; }

    public override float getMass() { return 50; }
}
