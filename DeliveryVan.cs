using Godot;
using System;

// The vendor's van. Drives up, unloads, drives off.
public partial class DeliveryVan : Node3D
{
    public bool Busy { get; private set; }

    public override void _Ready()
    {
        var white = new StandardMaterial3D { AlbedoColor = new Color(0.86f, 0.87f, 0.88f), Roughness = 0.4f };
        var dark = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.06f, 0.07f), Roughness = 0.3f };
        var red = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.06f, 0.06f), Roughness = 0.5f };
        Box(new Vector3(2.5f, 1.75f, 1.6f), new Vector3(-0.55f, 1.35f, 0), white);
        Box(new Vector3(1.0f, 1.3f, 1.55f), new Vector3(1.25f, 1.05f, 0), white);
        Box(new Vector3(0.5f, 0.55f, 1.57f), new Vector3(1.45f, 1.35f, 0), dark);
        Box(new Vector3(3.6f, 0.18f, 1.5f), new Vector3(0.05f, 0.42f, 0), dark);
        Box(new Vector3(2.52f, 0.2f, 1.62f), new Vector3(-0.55f, 0.75f, 0), red);
        foreach (float x in new[] { -1.15f, 1.2f })
            foreach (float z in new[] { -0.72f, 0.72f })
                AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.32f, Height = 0.2f, Material = dark }, Position = new Vector3(x, 0.32f, z), RotationDegrees = new Vector3(90, 0, 0) });
        AddChild(new Label3D { Text = "FRESH MEAT SUPPLY", Position = new Vector3(-0.55f, 1.55f, 0.82f), PixelSize = 0.0036f, FontSize = 64, OutlineSize = 0, Modulate = new Color(0.62f, 0.06f, 0.06f) });
        Visible = false;
    }

    public void Deliver(double wait, Action unload)
    {
        Busy = true;
        float y = Position.Y, z = Position.Z;
        Tween tween = CreateTween();
        tween.TweenInterval(wait);
        tween.TweenCallback(Callable.From(() => { Position = new Vector3(-20, y, z); Visible = true; Sfx.Play("van", -6f); }));
        tween.TweenProperty(this, "position:x", 2.2f, 3.5).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenInterval(2.0);
        tween.TweenCallback(Callable.From(() => { Busy = false; unload(); }));
        tween.TweenInterval(1.0);
        tween.TweenProperty(this, "position:x", 22f, 3.5).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.TweenCallback(Callable.From(() => { if (!Busy) Visible = false; }));
    }

    private void Box(Vector3 size, Vector3 place, Material material) =>
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size, Material = material }, Position = place });
}
