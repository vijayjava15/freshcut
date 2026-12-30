using Godot;
using System.Linq;

// The shop book (Tab): stock, vendor orders, your prices, the shops opposite and today's money.
// The same page shows the profit and loss report at closing. The game stands still while it is open.
public partial class ShopBook : CanvasLayer
{
    private ShopGame _shop;
    private Control _page;
    private VBoxContainer _lines;
    private bool _report;
    private string _note = "";

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Layer = 10;
        Visible = false;
        _shop = GetParent<ShopGame>();

        _page = new ColorRect { Color = new Color(0, 0, 0, 0.6f) };
        _page.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_page);

        var middle = new CenterContainer();
        middle.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _page.AddChild(middle);

        var paper = new StyleBoxFlat { BgColor = new Color(0.1f, 0.12f, 0.13f) };
        paper.SetCornerRadiusAll(8);
        paper.SetContentMarginAll(26);
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", paper);
        middle.AddChild(panel);

        _lines = new VBoxContainer();
        _lines.AddThemeConstantOverride("separation", 10);
        panel.AddChild(_lines);
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;
        if (GetTree().Paused && !Visible)
            return; // the menu is open
        bool tab = key.PhysicalKeycode == Key.Tab;
        if (!Visible && tab)
        {
            _note = "";
            Open(false);
            GetViewport().SetInputAsHandled();
        }
        else if (Visible && !_report && (tab || key.PhysicalKeycode == Key.Escape))
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
    }

    public void ShowReport(Ledger day, bool closedDown)
    {
        Open(true);
        ReportPage(day, closedDown);
    }

    private void Open(bool report)
    {
        _report = report;
        Visible = true;
        GetTree().Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (!report)
            BookPage();
    }

    private void Close()
    {
        Visible = false;
        _report = false;
        GetTree().Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    // ---- Shop book ----

    private void BookPage()
    {
        Clear();
        _lines.AddChild(Text($"SHOP BOOK   Day {_shop.Today.Day}, {_shop.DayName}", 28));

        var table = new GridContainer { Columns = 8 };
        table.AddThemeConstantOverride("h_separation", 26);
        table.AddThemeConstantOverride("v_separation", 12);
        _lines.AddChild(table);

        foreach (string head in new[] { "Meat", "In storage", "Packs 1/2 + 1 kg", "Vendor rate", "Order", "My rate / kg" }.Concat(_shop.Rivals.Select(r => r.ShopName)))
            table.AddChild(Text(head, 17, new Color(0.62f, 0.7f, 0.72f)));

        foreach (MeatType type in _shop.Menu)
        {
            MeatType meat = type;
            table.AddChild(Text(meat.DisplayName, 21));

            string old = _shop.OldestMeat(meat) >= 2 ? $", {_shop.OldestMeat(meat)} days old" : "";
            string coming = _shop.Coming(meat) > 0 ? $"  (+{_shop.Coming(meat)} coming)" : "";
            table.AddChild(Text($"{_shop.StockKg(meat):0.0} kg{old}{coming}", 21, _shop.StockPieces(meat) + _shop.Coming(meat) <= 1 ? new Color(1f, 0.45f, 0.35f) : null));
            table.AddChild(Text(_shop.PackCount(meat), 21));
            table.AddChild(Text($"₹{_shop.VendorPrice(meat)}", 21));

            string pieces = meat.PiecesPerOrder == 1 ? "1 piece" : $"{meat.PiecesPerOrder} pieces";
            table.AddChild(Press($"Buy {pieces}  {ShopGame.Rupees(_shop.OrderCost(meat))}", () =>
            {
                string problem = _shop.OrderFromVendor(meat);
                _note = problem == "" ? $"{meat.DisplayName} ordered. The van comes about {_shop.VendorSeconds:0} seconds after you close the book." : problem;
                BookPage();
            }));

            var price = new HBoxContainer();
            price.AddThemeConstantOverride("separation", 8);
            price.AddChild(Press("-", () => { _shop.ChangePrice(meat, -10); BookPage(); }));
            price.AddChild(Text($"₹{meat.PricePerKg:0}", 21));
            price.AddChild(Press("+", () => { _shop.ChangePrice(meat, 10); BookPage(); }));
            table.AddChild(price);

            foreach (RivalShop rival in _shop.Rivals)
                table.AddChild(Text($"₹{rival.PriceOf(meat)}", 21));
        }

        string opposite = string.Join("     ", _shop.Rivals.Select(r => $"{r.ShopName}: {r.Stars:0.0} stars, {r.ServedToday} customers today"));
        _lines.AddChild(Text($"You: {_shop.Stars:0.0} stars, {_shop.Today.Served} customers today     {opposite}", 17, new Color(0.62f, 0.7f, 0.72f)));
        _lines.AddChild(Text(_shop.NeighbourNews(), 17, new Color(0.62f, 0.7f, 0.72f)));
        _lines.AddChild(new HSeparator());

        var better = new HBoxContainer();
        better.AddThemeConstantOverride("separation", 14);
        foreach (var upgrade in ShopGame.Upgrades)
        {
            if (_shop.Owns(upgrade.Id))
            {
                better.AddChild(Text($"{upgrade.Name}: yours", 17, new Color(0.45f, 0.9f, 0.5f)));
                continue;
            }
            Button buy = Press($"{upgrade.Name}  {ShopGame.Rupees(upgrade.Price)}", () => { _note = _shop.BuyUpgrade(upgrade.Id, upgrade.Price); BookPage(); });
            buy.TooltipText = upgrade.Does;
            better.AddChild(buy);
        }
        Button helper = Press(_shop.HasHelper ? "Let the helper go" : $"Hire a helper  {ShopGame.Rupees(_shop.HelperWage)} a day", () => { _shop.HireHelper(!_shop.HasHelper); BookPage(); });
        helper.TooltipText = "packs 1/2 kg and 1 kg from your storage";
        better.AddChild(helper);
        _lines.AddChild(better);
        _lines.AddChild(new HSeparator());
        _lines.AddChild(Text($"Cash {ShopGame.Rupees(_shop.Cash)}      Sales today {ShopGame.Rupees(_shop.Today.Sales)}      Paid to vendor {ShopGame.Rupees(_shop.Today.Bought)}      Rent and electricity at closing {ShopGame.Rupees(_shop.RentPerDay + _shop.PowerPerDay)}", 19));
        if (_note != "")
            _lines.AddChild(Text(_note, 19, new Color(1f, 0.85f, 0.4f)));
        _lines.AddChild(Press("Back to the shop  (Tab)", Close));
        if (_shop.CanCloseDay)
        {
            string left = _shop.LeftOutside();
            if (left != "")
                _lines.AddChild(Text(left, 19, new Color(1f, 0.45f, 0.35f)));
            _lines.AddChild(Press("Close the shop for today and see the report", () => _shop.CloseShop()));
        }
        else
        {
            _lines.AddChild(Text("To close the shop: after 7 AM, when no customer is waiting, the button appears here.", 17, new Color(0.62f, 0.7f, 0.72f)));
        }
    }

    // ---- Closing report ----

    private void ReportPage(Ledger day, bool closedDown)
    {
        Clear();
        _lines.AddChild(Text($"DAY {day.Day} CLOSED", 28));
        if (!closedDown)
            _lines.AddChild(Text("Your shop is saved", 17, new Color(0.62f, 0.7f, 0.72f)));

        var table = new GridContainer { Columns = 2 };
        table.AddThemeConstantOverride("h_separation", 90);
        table.AddThemeConstantOverride("v_separation", 8);
        _lines.AddChild(table);
        void Row(string name, string value, Color? colour = null)
        {
            table.AddChild(Text(name, 20, colour));
            Label right = Text(value, 20, colour);
            right.HorizontalAlignment = HorizontalAlignment.Right;
            right.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            table.AddChild(right);
        }

        var good = new Color(0.45f, 0.9f, 0.5f);
        var bad = new Color(1f, 0.45f, 0.35f);
        var quiet = new Color(0.62f, 0.7f, 0.72f);
        Row("Sales", ShopGame.Rupees(day.Sales));
        Row("Meat used", ShopGame.Rupees(-day.MeatUsed));
        Row("     of this, thrown away", ShopGame.Rupees(day.Wasted), quiet);
        Row("Rent", ShopGame.Rupees(-day.Rent));
        Row("Electricity", ShopGame.Rupees(-day.Power));
        if (day.Wages > 0) Row("Helper", ShopGame.Rupees(-day.Wages));
        if (day.Improvements > 0) Row("Upgrades", ShopGame.Rupees(-day.Improvements));
        Row(day.Profit >= 0 ? "PROFIT" : "LOSS", ShopGame.Rupees(Mathf.Abs(day.Profit)), day.Profit >= 0 ? good : bad);
        Row("Cash in hand", ShopGame.Rupees(_shop.Cash));
        Row("Meat in storage, value", ShopGame.Rupees(day.ClosingStock));
        Row("Customers served", $"{day.Served}  ({day.ReadySold} ready packs)");
        Row("Left: too slow / no stock", $"{day.LostSlow} / {day.LostNoStock}");
        Row("Went straight to the shops opposite", day.WentOpposite.ToString());
        Row("Extra meat given free", $"{day.ExtraGrams} g");
        if (_shop.DaysDone > 1)
        {
            float total = _shop.TotalProfit;
            Row($"Total over {_shop.DaysDone} days", (total >= 0 ? "Profit " : "Loss ") + ShopGame.Rupees(Mathf.Abs(total)), total >= 0 ? good : bad);
        }

        if (closedDown)
        {
            _lines.AddChild(Text("You owe too much. The shop has to close down.", 20, bad));
            _lines.AddChild(Press("Start a new shop", () =>
            {
                _shop.ResetPrices();
                GameMenu.SkipOnce = true;
                GetTree().Paused = false;
                GetTree().ReloadCurrentScene();
            }));
        }
        else
        {
            _lines.AddChild(Press("Open the shop tomorrow", () => { _shop.NextDay(); Close(); }));
        }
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

    private static Label Text(string text, int size, Color? colour = null)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", size);
        if (colour != null)
            label.AddThemeColorOverride("font_color", colour.Value);
        return label;
    }

    private static Button Press(string text, System.Action action)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.AddThemeFontSizeOverride("font_size", 19);
        button.Pressed += action;
        return button;
    }
}
