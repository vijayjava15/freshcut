using Godot;

// Start menu and pause menu (Esc). Also keeps the settings.
public partial class GameMenu : CanvasLayer
{
    private const string SettingsFile = "user://settings.cfg";
    private const float NormalMouse = 0.002f;

    public static bool SkipOnce; // straight into a new shop, without the start menu

    private ShopGame _shop;
    private ShopBook _book;
    private Player _player;
    private VBoxContainer _lines;
    private bool _started;
    private float _volume = 0.8f, _mouse = 1f;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Layer = 20;
        _shop = GetParent<ShopGame>();
        _book = GetNode<ShopBook>("../Book");
        _player = GetNode<Player>("../Player");

        var dark = new ColorRect { Color = new Color(0.03f, 0.02f, 0.02f, 0.72f) };
        dark.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(dark);
        var middle = new CenterContainer();
        middle.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        dark.AddChild(middle);
        _lines = new VBoxContainer { CustomMinimumSize = new Vector2(440, 0) };
        _lines.AddThemeConstantOverride("separation", 12);
        middle.AddChild(_lines);

        LoadSettings();
        if (SkipOnce)
        {
            SkipOnce = false;
            _started = true;
            Visible = false;
        }
        else
        {
            CallDeferred(nameof(Open)); // after the player has taken the mouse
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } || _book.Visible)
            return;
        if (!Visible) Open();
        else if (_started) Close();
        GetViewport().SetInputAsHandled();
    }

    private void Open()
    {
        Visible = true;
        GetTree().Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        MainPage();
    }

    private void Close()
    {
        _started = true;
        SaveSettings();
        Visible = false;
        GetTree().Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    // ---- Pages ----

    private void MainPage()
    {
        Clear();
        Line(_started ? "PAUSED" : "FIRST CUT", 52);
        if (_started)
        {
            Button("Back to the shop", Close);
        }
        else if (ShopGame.HasSave)
        {
            Button("Continue", () =>
            {
                if (_shop.LoadGame()) Close();
                else Line("The saved game could not be read", 18);
            });
        }
        Button("New game", () =>
        {
            if (ShopGame.HasSave || _started) AskNewGame();
            else Close();
        });
        Button("How to play", HelpPage);
        Slider("Sound", 0f, 1f, _volume, v => { _volume = v; Apply(); });
        Slider("Mouse speed", 0.3f, 2.5f, _mouse, v => { _mouse = v; Apply(); });
        Button("Quit", () => { SaveSettings(); GetTree().Quit(); });
        Line("The shop is saved every evening, when you close the day.", 16);
    }

    private void AskNewGame()
    {
        Clear();
        Line("Start again?", 36);
        Line("Your saved shop will be lost.", 20);
        Button("Yes, a new shop", () =>
        {
            ShopGame.DeleteSave();
            SaveSettings();
            _shop.ResetPrices();
            SkipOnce = true;
            GetTree().Paused = false;
            GetTree().ReloadCurrentScene();
        });
        Button("No", MainPage);
    }

    private void HelpPage()
    {
        Clear();
        Line("How to play", 36);
        foreach (string help in new[]
        {
            "W A S D: walk          Mouse: look around",
            "F: pick up, put down, pack, hand over, take money, wash",
            "Left click: cut          Right click: turn the blade lengthwise",
            "Q / E or mouse wheel: turn the blade a little",
            "1 Slicer: big boneless pieces          2 Cleaver: bone          3 Small knife: trimming",
            "X: no stock, or no to an offer",
            "Tab: shop book (vendor, prices, upgrades, closing the day)          Esc: this menu",
        })
            Line(help, 18);
        Button("Back", MainPage);
    }

    // ---- Settings ----

    private void LoadSettings()
    {
        var file = new ConfigFile();
        if (file.Load(SettingsFile) == Error.Ok)
        {
            _volume = file.GetValue("game", "volume", _volume).AsSingle();
            _mouse = file.GetValue("game", "mouse", _mouse).AsSingle();
        }
        Apply();
    }

    private void SaveSettings()
    {
        var file = new ConfigFile();
        file.SetValue("game", "volume", _volume);
        file.SetValue("game", "mouse", _mouse);
        file.Save(SettingsFile);
    }

    private void Apply()
    {
        AudioServer.SetBusVolumeDb(0, _volume <= 0.01f ? -80f : Mathf.LinearToDb(_volume));
        _player.MouseSensitivity = NormalMouse * _mouse;
    }

    // ---- Building blocks ----

    private void Clear()
    {
        foreach (Node line in _lines.GetChildren())
        {
            _lines.RemoveChild(line);
            line.QueueFree();
        }
    }

    private void Line(string text, int size)
    {
        var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
        label.AddThemeFontSizeOverride("font_size", size);
        _lines.AddChild(label);
    }

    private void Button(string text, System.Action action)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.AddThemeFontSizeOverride("font_size", 24);
        button.Pressed += action;
        _lines.AddChild(button);
    }

    private void Slider(string text, float from, float to, float now, System.Action<float> changed)
    {
        var row = new HBoxContainer();
        var label = new Label { Text = text, CustomMinimumSize = new Vector2(150, 0) };
        label.AddThemeFontSizeOverride("font_size", 20);
        var slider = new HSlider { MinValue = from, MaxValue = to, Step = 0.01, Value = now, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        slider.ValueChanged += v => changed((float)v);
        row.AddChild(label);
        row.AddChild(slider);
        _lines.AddChild(row);
    }
}
