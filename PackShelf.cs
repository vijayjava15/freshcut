using Godot;
using System.Collections.Generic;
using System.Linq;

// A place for ready packs. The display in front is where customers take them; the freezer keeps them overnight.
public partial class PackShelf : StaticBody3D
{
    [Export] public bool Freezer;
    [Export] public int Columns = 4;
    [Export] public int Rows = 3;
    [Export] public int Layers = 2;
    [Export] public Vector2 Spacing = new(0.19f, 0.17f);

    private readonly List<MeatPacket> _packs = new();

    public IReadOnlyList<MeatPacket> Packs => _packs;
    public int Room => Columns * Rows * Layers - _packs.Count;
    public int Free => _packs.Count(p => !p.Reserved);
    public float Kg => _packs.Sum(p => p.Kg);

    public int Count(MeatType type, int label) => _packs.Count(p => p.Type == type && p.Label == label);

    public MeatPacket Find(MeatType type, int label) => _packs.Find(p => !p.Reserved && p.Type == type && p.Label == label);

    public void Put(MeatPacket pack)
    {
        pack.GetParent()?.RemoveChild(pack);
        AddChild(pack);
        pack.Reserved = false;
        _packs.Add(pack);
        Arrange();
    }

    public void Remove(MeatPacket pack)
    {
        _packs.Remove(pack);
        Arrange();
    }

    // Kept tidy by kind and size, front row first.
    private void Arrange()
    {
        List<MeatPacket> tidy = _packs.OrderBy(p => p.Type.DisplayName).ThenBy(p => p.Label).ToList();
        _packs.Clear();
        _packs.AddRange(tidy);
        var height = new float[Columns * Rows];
        for (int i = 0; i < _packs.Count; i++)
        {
            int spot = i % (Columns * Rows);
            float x = (spot % Columns - (Columns - 1) / 2f) * Spacing.X, z = ((Rows - 1) / 2f - spot / Columns) * Spacing.Y;
            _packs[i].Transform = new Transform3D(Basis.Identity, new Vector3(x, height[spot], z));
            height[spot] += _packs[i].Height + 0.002f;
        }
    }
}
