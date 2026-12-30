using Godot;
using Ring = SmoothShape.Ring;

// Meat on a steel hook. The hook is at the node's own position; everything hangs below it.
public partial class HangingMeat : Node3D
{
    public enum Cut { GoatCarcass, MuttonLeg, BeefLeg, WholeChicken }

    [Export] public Cut Kind;
    [Export] public MeatType Look;

    private static readonly StandardMaterial3D Steel = new() { AlbedoColor = new Color(0.7f, 0.72f, 0.75f), Metallic = 0.9f, Roughness = 0.3f };

    public override void _Ready()
    {
        ShaderMaterial skin = Look.MakeMaterial(false, Vector3.One);
        skin.SetShaderParameter("fat_edge", 0f);
        skin.SetShaderParameter("has_bone", false);

        AddChild(new MeshInstance3D { Mesh = SmoothShape.Build(skin, Limbs()), Position = Vector3.Down * 0.09f });
        AddChild(new MeshInstance3D { Mesh = SmoothShape.Build(Steel, new[] { R(0, 0.03f, 0, 0.004f), R(0.012f, 0f, 0, 0.004f), R(0, -0.06f, 0, 0.004f), R(0, -0.13f, 0, 0.004f) }) });
    }

    private static Ring R(float x, float y, float z, float wide, float deep = -1f) => new(new Vector3(x, y, z), wide, deep < 0f ? wide : deep);

    private Ring[][] Limbs()
    {
        switch (Kind)
        {
            case Cut.GoatCarcass:
            {
                Ring[] back = { R(.03f, -.02f, 0, .016f), R(.06f, -.16f, 0, .022f), R(.085f, -.27f, 0, .05f), R(.09f, -.42f, 0, .082f, .095f), R(.06f, -.58f, 0, .085f, .1f) };
                Ring[] front = { R(.1f, -1.02f, .02f, .05f, .07f), R(.125f, -1.18f, .05f, .036f, .045f), R(.12f, -1.32f, .07f, .02f), R(.11f, -1.44f, .07f, .015f) };
                Ring[] body = { R(0, -.48f, 0, .09f, .075f), R(0, -.62f, -.01f, .115f, .085f), R(0, -.8f, -.01f, .108f, .1f), R(0, -.98f, 0, .125f, .125f), R(0, -1.12f, .01f, .11f, .12f), R(0, -1.24f, 0, .062f, .075f), R(0, -1.38f, -.02f, .046f, .052f) };
                return new[] { back, SmoothShape.Mirror(back), front, SmoothShape.Mirror(front), body };
            }
            case Cut.MuttonLeg:
                return new[] { new[] { R(0, -.02f, 0, .015f), R(.005f, -.13f, 0, .02f), R(.01f, -.22f, 0, .045f), R(.015f, -.34f, 0, .075f, .09f), R(0, -.46f, 0, .08f, .1f), R(-.01f, -.54f, 0, .06f, .08f) } };
            case Cut.BeefLeg:
                return new[] { new[] { R(0, -.02f, 0, .035f), R(.01f, -.2f, 0, .045f), R(.02f, -.36f, 0, .1f, .09f), R(.03f, -.58f, 0, .17f, .14f), R(.01f, -.82f, 0, .2f, .16f), R(-.02f, -1.04f, 0, .19f, .14f), R(-.04f, -1.2f, 0, .13f, .1f) } };
            default:
            {
                Ring[] leg = { R(.018f, -.01f, 0, .009f), R(.026f, -.07f, 0, .012f), R(.036f, -.12f, .005f, .026f), R(.04f, -.18f, .005f, .036f), R(.03f, -.23f, 0, .034f) };
                Ring[] wing = { R(.062f, -.31f, 0, .02f), R(.09f, -.27f, .012f, .016f), R(.088f, -.21f, .02f, .012f), R(.078f, -.17f, .022f, .008f) };
                Ring[] body = { R(0, -.18f, 0, .04f, .04f), R(0, -.23f, .005f, .066f, .062f), R(0, -.29f, .01f, .076f, .075f), R(0, -.345f, .005f, .062f, .058f), R(0, -.385f, 0, .03f, .03f), R(0, -.42f, 0, .018f) };
                return new[] { leg, SmoothShape.Mirror(leg), wing, SmoothShape.Mirror(wing), body };
            }
        }
    }
}
