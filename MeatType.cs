using Godot;

// Everything that makes one kind of meat different: how it cuts and how it looks.
[GlobalClass]
public partial class MeatType : Resource
{
    [Export] public string DisplayName = "Meat";
    [Export] public float PricePerKg = 100f;        // rupees
    [Export] public float VendorPricePerKg = 70f;   // rupees, what the vendor normally asks
    [Export] public int PiecesPerOrder = 1;         // whole pieces in one vendor order
    [Export] public Vector3 WholeSize = new(0.2f, 0.05f, 0.13f); // metres, one whole piece from storage

    [Export] public bool WholeBird;                 // a whole chicken: body, legs and wings that come apart

    [ExportGroup("Cutting")]
    [Export] public bool SoftBones;                 // chicken bones: any knife goes through
    [Export] public float Density = 1060f;          // kg per cubic metre
    [Export] public float SliceAboveWeight = 1.5f;  // kg; heavier pieces need long strokes, lighter ones can be chopped
    [Export] public float SliceAboveLength = 0.2f;  // metres; so do longer cuts, whatever the weight
    [Export] public float StrokePerArea = 40f;      // metres of knife travel per square metre of cut; tougher meat = higher
    [Export] public float PushApart = 0.45f;        // metres per second, so you can see the gap

    [ExportGroup("Look")]
    [Export] public float Roundness = 3.2f;         // 2 = egg shaped, higher = boxier
    [Export] public Color LeanDark = new(0.36f, 0.06f, 0.06f);
    [Export] public Color LeanLight = new(0.62f, 0.17f, 0.15f);
    [Export] public Color SkinDark = new(0.78f, 0.5f, 0.37f);   // only for a whole bird
    [Export] public Color SkinLight = new(0.9f, 0.68f, 0.52f);
    [Export] public Color Fat = new(0.86f, 0.77f, 0.67f);
    [Export] public float FatEdge = 0.007f;         // metres of fat along the back
    [Export] public float Marbling = 0.7f;          // 0 to 1, fine fat inside the muscle
    [Export] public float Seams = 1f;               // 0 to 1, fat between the big muscles
    [Export] public float BoneRadius = 0f;          // metres; 0 = boneless
    [Export] public float Membrane = 0.35f;         // 0 to 1, pale silvery skin on the outside

    // Weight of an average whole piece.
    private float _wholeKg;
    public float WholeKg
    {
        get
        {
            if (_wholeKg <= 0f)
                foreach (MeatPart part in MeatPart.Whole(this, 1f))
                    _wholeKg += part.Shape.Measure(out _) * Density;
            return _wholeKg;
        }
    }

    public ShaderMaterial MakeMaterial(bool inside, Vector3 size, int age = 0)
    {
        bool skin = WholeBird && !inside;
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://meat.gdshader") };
        material.SetShaderParameter("inside", inside);
        material.SetShaderParameter("half_size", size / 2f);
        material.SetShaderParameter("roundness", Roundness);
        material.SetShaderParameter("lean_dark", skin ? SkinDark : LeanDark);
        material.SetShaderParameter("lean_light", skin ? SkinLight : LeanLight);
        material.SetShaderParameter("fat_colour", Fat);
        material.SetShaderParameter("fat_edge", FatEdge);
        material.SetShaderParameter("marbling", skin ? 0f : Marbling);
        material.SetShaderParameter("seams", skin ? 0f : Seams);
        material.SetShaderParameter("has_bone", BoneRadius > 0f || (WholeBird && inside));
        material.SetShaderParameter("membrane", Membrane);
        material.SetShaderParameter("age", (float)age);
        return material;
    }
}
