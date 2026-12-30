using Godot;

// All sounds. Sfx.Play("chop") from anywhere; the street keeps humming in the background.
public partial class Sfx : Node
{
    private static Sfx _here;

    private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[10];
    private int _next;

    public override void _Ready()
    {
        _here = this;
        ProcessMode = ProcessModeEnum.Always;
        for (int i = 0; i < _players.Length; i++)
            AddChild(_players[i] = new AudioStreamPlayer());

        var street = new AudioStreamPlayer { Stream = GD.Load<AudioStream>("res://snd_street.wav"), VolumeDb = -17f };
        AddChild(street);
        street.Finished += () => street.Play();
        street.Play();
    }

    public override void _ExitTree()
    {
        if (_here == this)
            _here = null;
    }

    public static void Play(string name, float volumeDb = 0f, float pitch = 1f, double delay = 0)
    {
        if (_here == null)
            return;
        if (delay > 0)
        {
            Tween wait = _here.CreateTween();
            wait.TweenInterval(delay);
            wait.TweenCallback(Callable.From(() => Play(name, volumeDb, pitch)));
            return;
        }
        AudioStreamPlayer player = _here._players[_here._next];
        _here._next = (_here._next + 1) % _here._players.Length;
        player.Stream = GD.Load<AudioStream>($"res://snd_{name}.wav");
        player.VolumeDb = volumeDb;
        player.PitchScale = pitch * (float)GD.RandRange(0.95, 1.05); // never twice exactly the same
        player.Play();
    }
}
