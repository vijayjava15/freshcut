using Godot;
using System.Collections.Generic;

// A meat shop across the road, with its own prices and its own name with customers.
public partial class RivalShop : Node3D
{
    [Export] public string ShopName = "Meat Shop";
    [Export] public float Stars = 3.5f;          // 1 to 5
    [Export] public float PriceLevel = 1f;       // 0.95 = usually cheaper, 1.05 = usually dearer
    [Export] public Color Paint = new(0.6f, 0.1f, 0.08f);
    [Export] public MeatType Carcass;
    [Export] public MeatType ChickenSkin;

    public int ServedToday;
    public Vector3 DoorPoint => GlobalPosition + new Vector3(0, 0, 1.0f);

    private readonly Dictionary<MeatType, int> _prices = new();
    private readonly Dictionary<MeatType, float> _normal = new();
    private Label3D _board;

    public int PriceOf(MeatType type) => _prices[type];

    public void Open(MeatType[] menu)
    {
        foreach (MeatType type in menu)
            _normal[type] = type.PricePerKg * PriceLevel;
        Build(menu);
        NewDay();
    }

    // Prices move a little every morning.
    public void NewDay()
    {
        ServedToday = 0;
        string text = "";
        foreach ((MeatType type, float normal) in _normal)
        {
            _prices[type] = Mathf.RoundToInt(normal * (float)GD.RandRange(0.93, 1.07) / 10f) * 10;
            text += $"{type.DisplayName}  ₹{_prices[type]}\n";
        }
        _board.Text = text;
    }

    private void Build(MeatType[] menu)
    {
        var steel = new StandardMaterial3D { AlbedoColor = new Color(0.66f, 0.68f, 0.7f), Metallic = 0.65f, Roughness = 0.3f };
        var paint = new StandardMaterial3D { AlbedoColor = Paint, Roughness = 0.5f };
        var inside = new StandardMaterial3D { AlbedoColor = new Color(0.72f, 0.75f, 0.72f), Roughness = 0.5f };

        Box(new Vector3(3.3f, 2.6f, 0.06f), new Vector3(0, 1.3f, -0.12f), inside);
        Box(new Vector3(3.0f, 0.86f, 0.5f), new Vector3(0, 0.43f, 0.42f), paint);
        Box(new Vector3(3.06f, 0.05f, 0.56f), new Vector3(0, 0.885f, 0.42f), steel);
        Box(new Vector3(3.2f, 0.03f, 0.03f), new Vector3(0, 2.3f, 0.42f), steel);
        Box(new Vector3(3.3f, 0.55f, 0.08f), new Vector3(0, 2.95f, 0.62f), paint);
        foreach (float side in new[] { -1f, 1f })
            Box(new Vector3(0.1f, 2.9f, 0.7f), new Vector3(1.62f * side, 1.45f, 0.25f), paint);

        AddChild(new Label3D { Text = ShopName.ToUpper(), Position = new Vector3(0, 2.95f, 0.67f), PixelSize = 0.0046f, FontSize = 64, OutlineSize = 0, Modulate = new Color(1f, 0.95f, 0.8f) });
        Box(new Vector3(0.9f, 0.62f, 0.03f), new Vector3(1.02f, 0.44f, 0.7f), new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.1f, 0.08f), Roughness = 0.9f });
        _board = new Label3D { Position = new Vector3(1.02f, 0.41f, 0.72f), PixelSize = 0.0028f, FontSize = 44, OutlineSize = 0, Modulate = new Color(0.95f, 0.94f, 0.86f) };
        AddChild(_board);

        for (int i = 0; i < menu.Length; i++)
            AddChild(new MeatTray { Type = menu[i], Area = new Vector2(0.62f, 0.4f), Count = 14, Position = new Vector3(-1.05f + i * 0.72f, 0.92f, 0.42f) });
        AddChild(new HangingMeat { Kind = HangingMeat.Cut.GoatCarcass, Look = Carcass, Position = new Vector3(-1.3f, 2.28f, 0.42f) });
        AddChild(new HangingMeat { Kind = HangingMeat.Cut.GoatCarcass, Look = Carcass, Position = new Vector3(-0.95f, 2.28f, 0.42f) });
        AddChild(new HangingMeat { Kind = HangingMeat.Cut.BeefLeg, Look = Carcass, Position = new Vector3(1.3f, 2.28f, 0.42f) });
        for (int i = 0; i < 2; i++)
            AddChild(new HangingMeat { Kind = HangingMeat.Cut.WholeChicken, Look = ChickenSkin, Position = new Vector3(0.7f + i * 0.22f, 2.28f, 0.42f) });

        Person keeper = Person.Make(true);
        keeper.Position = new Vector3(0.2f, 0, 0.05f);
        AddChild(keeper);
    }

    private void Box(Vector3 size, Vector3 place, Material material) =>
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size, Material = material }, Position = place });
}
