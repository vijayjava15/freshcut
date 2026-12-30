using Godot;

// First-person player: WASD to walk, mouse to look, Esc to free the mouse, click to grab it again.
public partial class Player : CharacterBody3D
{
    [Export] public float WalkSpeed = 2.5f;          // metres per second
    [Export] public float Acceleration = 14f;
    [Export] public float MouseSensitivity = 0.002f; // radians per pixel
    [Export] public float MaxLookAngle = 80f;        // degrees up or down

    private Node3D _head;
    private float _gravity;

    public override void _Ready()
    {
        _head = GetNode<Node3D>("Head");
        _gravity = (float)ProjectSettings.GetSetting("physics/3d/default_gravity");
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        bool captured = Input.MouseMode == Input.MouseModeEnum.Captured;

        if (@event is InputEventMouseMotion motion && captured)
        {
            // Turn the whole body left/right, but tilt only the head up/down.
            RotateY(-motion.Relative.X * MouseSensitivity);

            float limit = Mathf.DegToRad(MaxLookAngle);
            Vector3 look = _head.Rotation;
            look.X = Mathf.Clamp(look.X - motion.Relative.Y * MouseSensitivity, -limit, limit);
            _head.Rotation = look;
        }
        else if (@event.IsActionPressed("ui_cancel"))
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
        else if (@event is InputEventMouseButton { Pressed: true } && !captured)
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        Vector2 input = new Vector2(Axis(Key.A, Key.D), Axis(Key.W, Key.S)).LimitLength(1f);

        // Convert key directions into the direction the player is facing.
        Vector3 target = Basis * new Vector3(input.X, 0, input.Y) * WalkSpeed;

        Vector3 velocity = Velocity;
        float step = Acceleration * (float)delta;
        velocity.X = Mathf.MoveToward(velocity.X, target.X, step);
        velocity.Z = Mathf.MoveToward(velocity.Z, target.Z, step);

        if (!IsOnFloor())
            velocity.Y -= _gravity * (float)delta;

        Velocity = velocity;
        MoveAndSlide();
    }

    private static float Axis(Key negative, Key positive)
    {
        return (Input.IsPhysicalKeyPressed(positive) ? 1f : 0f)
             - (Input.IsPhysicalKeyPressed(negative) ? 1f : 0f);
    }
}
