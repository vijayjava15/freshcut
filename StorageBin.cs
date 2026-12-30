using Godot;
using System.Collections.Generic;
using System.Linq;

// One compartment of the cold storage. The pile you see is the real stock. Every piece remembers how old it is.
public partial class StorageBin : StaticBody3D
{
    public const int SpoiledAt = 4; // nights

    [Export] public MeatType Type;
    [Export] public int Stock = 4;   // whole pieces on the first day
    [Export] public int Most = 12;
    [Export] public Vector2 Area = new(0.6f, 0.45f);

    private readonly List<int> _ages = new();      // of the whole pieces, oldest first
    private readonly List<Node3D> _pile = new();
    private readonly List<MeatPiece> _cut = new(); // cut pieces put back to stay fresh

    public int CutPieces => _cut.Count;
    public int Oldest => Mathf.Max(_ages.Count > 0 ? _ages.Max() : 0, _cut.Count > 0 ? _cut.Max(p => p.Age) : 0);
    public float TotalKg => Stock * Type.WholeKg + _cut.Sum(p => p.WeightKg);

    public override void _Ready()
    {
        for (int i = 0; i < Stock; i++)
            _ages.Add(0);
        ShowPile();
    }

    // Cut pieces first, then the oldest whole one: first in, first out.
    public MeatPiece Take()
    {
        if (_cut.Count > 0)
        {
            MeatPiece piece = _cut[^1];
            _cut.RemoveAt(_cut.Count - 1);
            piece.Visible = true;
            return piece;
        }
        if (Stock <= 0)
            return null;
        int age = _ages[0];
        _ages.RemoveAt(0);
        Stock--;
        ShowPile();
        return MeatPiece.Whole(Type, (float)GD.RandRange(0.94, 1.06), age);
    }

    // For the helper: weight and age of the oldest whole piece.
    public (float Kg, int Age) TakeWholeForPacking()
    {
        int age = _ages[0];
        _ages.RemoveAt(0);
        Stock--;
        ShowPile();
        return (Type.WholeKg, age);
    }

    public void PutBack(MeatPiece piece)
    {
        piece.Visible = false;
        piece.GlobalPosition = GlobalPosition + Vector3.Down;
        _cut.Add(piece);
    }

    public void Add(int pieces)
    {
        for (int i = 0; i < pieces; i++)
            _ages.Add(0);
        Stock = _ages.Count;
        ShowPile();
    }

    // One night passes. Returns the weight that has gone bad and was thrown away.
    public float Night()
    {
        float before = TotalKg;
        for (int i = 0; i < _ages.Count; i++)
            _ages[i]++;
        _ages.RemoveAll(a => a >= SpoiledAt);
        Stock = _ages.Count;
        foreach (MeatPiece piece in _cut.ToList())
        {
            piece.GetOlder();
            if (piece.Age < SpoiledAt)
                continue;
            _cut.Remove(piece);
            piece.QueueFree();
        }
        ShowPile();
        return before - TotalKg;
    }

    public Godot.Collections.Dictionary ToData()
    {
        var cut = new Godot.Collections.Array();
        foreach (MeatPiece piece in _cut)
            cut.Add(piece.ToData());
        return new Godot.Collections.Dictionary { ["ages"] = _ages.ToArray(), ["cut"] = cut };
    }

    public void FromData(Godot.Collections.Dictionary data)
    {
        _ages.Clear();
        _ages.AddRange(data["ages"].AsInt32Array());
        Stock = _ages.Count;
        foreach (Variant saved in data["cut"].AsGodotArray())
        {
            MeatPiece piece = MeatPiece.FromData(Type, saved.AsGodotDictionary());
            GetParent().AddChild(piece);
            piece.SetHeld(true);
            PutBack(piece);
        }
        ShowPile();
    }

    private void ShowPile()
    {
        foreach (Node3D node in _pile)
            node.QueueFree();
        _pile.Clear();
        var random = new RandomNumberGenerator { Seed = (ulong)Type.DisplayName.Hash() };
        _pile.AddRange(MeatDecor.Pile(this, Type, Area, Stock, 1f, random));
    }
}
