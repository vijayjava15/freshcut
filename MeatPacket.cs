using Godot;

// A ready pack: cut meat on a black tray under clear film, with a label. Always sold as half a kilo or one kilo.
public partial class MeatPacket : Node3D
{
    public const float Width = 0.17f, Depth = 0.13f;

    public MeatType Type { get; private set; }
    public int Label { get; private set; }     // what is written on it: 500 or 1000 g
    public int Grams { get; private set; }     // what is really inside
    public int Age;                            // nights
    public bool Reserved;                      // a customer is on the way to take it

    public float Kg => Grams / 1000f;
    public float Height => Label >= 1000 ? 0.075f : 0.055f;

    private static readonly StandardMaterial3D TrayColour = new() { AlbedoColor = new Color(0.03f, 0.03f, 0.035f), Roughness = 0.6f };
    private static readonly StandardMaterial3D Film = new()
    {
        AlbedoColor = new Color(0.85f, 0.92f, 1f, 0.13f), Roughness = 0.06f, MetallicSpecular = 0.9f, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
    };
    private static readonly StandardMaterial3D Paper = new() { AlbedoColor = new Color(0.93f, 0.92f, 0.86f), Roughness = 0.8f };

    public static MeatPacket Make(MeatType type, int label, int grams)
    {
        var pack = new MeatPacket { Type = type, Label = label, Grams = grams };
        pack.Box(new Vector3(Width, 0.012f, Depth), new Vector3(0, 0.006f, 0), TrayColour);
        foreach (float side in new[] { -1f, 1f })
        {
            pack.Box(new Vector3(0.006f, 0.026f, Depth), new Vector3(side * (Width / 2f - 0.003f), 0.013f, 0), TrayColour);
            pack.Box(new Vector3(Width, 0.026f, 0.006f), new Vector3(0, 0.013f, side * (Depth / 2f - 0.003f)), TrayColour);
        }

        // Chunks from every kind of meat are brought to the same size, so all trays look evenly filled.
        float size = 0.115f / type.WholeSize.X;
        var meat = new Node3D { Position = new Vector3(0, 0.01f, 0), Scale = Vector3.One * size };
        pack.AddChild(meat);
        var random = new RandomNumberGenerator { Seed = (ulong)(grams * 31 + label) };
        MeatDecor.Pile(meat, type, new Vector2(Width - 0.03f, Depth - 0.03f) / size, label >= 1000 ? 10 : 7, 0.4f, random);

        pack.Box(new Vector3(Width - 0.004f, pack.Height - 0.012f, Depth - 0.004f), new Vector3(0, pack.Height / 2f + 0.004f, 0), Film);
        pack.Box(new Vector3(0.085f, 0.001f, 0.04f), new Vector3(0, pack.Height, 0.036f), Paper);
        pack.AddChild(new Label3D
        {
            Text = $"{type.DisplayName.ToUpper()}\n{(label >= 1000 ? "1 KG" : "1/2 KG")}", Position = new Vector3(0, pack.Height + 0.0012f, 0.036f), RotationDegrees = new Vector3(-90, 0, 0),
            PixelSize = 0.00034f, FontSize = 48, OutlineSize = 0, LineSpacing = -8, Modulate = new Color(0.1f, 0.08f, 0.08f),
        });
        return pack;
    }

    private void Box(Vector3 size, Vector3 place, Material material) =>
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size, Material = material }, Position = place });
}
