using Godot;
using System.Collections.Generic;

// The weighing scale. Whatever really rests on the tray is what it shows.
public partial class MeatScale : Node3D
{
    private Area3D _tray;
    private Label3D _display;
    private float _shown;

    public readonly List<MeatPiece> Pieces = new();

    // Like a real shop scale, it reads in steps of 5 grams.
    public int Grams { get; private set; }

    public Vector3 TrayPoint => _tray.GlobalPosition;

    public override void _Ready()
    {
        _tray = GetNode<Area3D>("Tray");
        _display = GetNode<Label3D>("Display");
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (MeatPiece old in Pieces)
            if (IsInstanceValid(old))
                old.OnScale = false;
        Pieces.Clear();

        float kg = 0f;
        foreach (Node3D body in _tray.GetOverlappingBodies())
        {
            if (body is not MeatPiece { Held: false } piece || piece.IsQueuedForDeletion())
                continue;
            piece.OnScale = true;
            Pieces.Add(piece);
            kg += piece.WeightKg;
        }

        int before = Grams;
        Grams = Mathf.RoundToInt(kg * 200f) * 5;
        if (Grams > before + 5)
            Sfx.Play("beep", -8f);
        _shown = Mathf.Lerp(_shown, Grams, 1f - Mathf.Exp(-12f * (float)delta)); // the digits settle quickly
        if (Mathf.Abs(_shown - Grams) < 3f)
            _shown = Grams;
        _display.Text = $"{Mathf.RoundToInt(_shown / 5f) * 5 / 1000f:0.000}";
    }
}
