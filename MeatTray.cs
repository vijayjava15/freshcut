using Godot;

// A steel display tray heaped with cut meat. Only for show.
public partial class MeatTray : Node3D
{
    [Export] public MeatType Type;
    [Export] public Vector2 Area = new(0.5f, 0.4f);
    [Export] public int Count = 24;
    [Export] public bool WholePieces;

    public override void _Ready()
    {
        var random = new RandomNumberGenerator { Seed = (ulong)(Position.X * 1000f + 9000f) };
        MeatDecor.Pile(this, Type, Area, Count, WholePieces ? 1f : 0.4f, random);
    }
}
