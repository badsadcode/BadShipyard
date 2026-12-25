using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using BadShipyard.Core;

namespace BadShipyard.App;

/// <summary>A row per entry in <see cref="ShipParameters"/>, so new settings show up without touching the UI.</summary>
public sealed class ParameterPanel : StackPanel
{
    private const string LockIcon = "M4 6V4a4 4 0 0 1 8 0v2h1v9H3V6h1zm2 0h4V4a2 2 0 0 0-4 0v2z";
    private static readonly string[] Open = ["Build", "Look", "Size"];
    private readonly List<Action<ShipRecipe>> _refresh = [];
    private bool _updating;

    public void Bind(EditorSession session)
    {
        foreach (string group in ShipParameters.Choices.Select(p => p.Group).Concat(ShipParameters.Numbers.Select(p => p.Group)).Distinct())
        {
            var rows = new StackPanel { Spacing = 2 };
            foreach (var p in ShipParameters.Choices.Where(p => p.Group == group)) rows.Children.Add(Row(session, p));
            if (group == "Look") foreach (var (key, label, get, with) in ShipParameters.Colors) rows.Children.Add(ColorRow(session, key, label, get, with));
            foreach (var p in ShipParameters.Numbers.Where(p => p.Group == group)) rows.Children.Add(Row(session, p));
            Children.Add(new Expander { Header = group, Content = rows, IsExpanded = Open.Contains(group) });
        }
        session.RecipeChanged += () =>
        {
            _updating = true;
            foreach (var refresh in _refresh) refresh(session.Recipe);
            _updating = false;
        };
    }

    private Grid Row(EditorSession session, NumberParameter p)
    {
        int decimals = p.Step >= 1 ? 0 : p.Step * 10 % 1 == 0 ? 1 : 2;
        var slider = new Slider { Minimum = p.Min, Maximum = p.Max, SmallChange = p.Step, LargeChange = p.Step * 5 };
        if (p.Step >= 1 && p.Max - p.Min <= 32) { slider.TickFrequency = p.Step; slider.IsSnapToTickEnabled = true; }
        AutomationProperties.SetName(slider, p.Label);
        var box = new NumericUpDown
        {
            Minimum = (decimal)p.Min, Maximum = (decimal)p.Max, Increment = (decimal)p.Step, FormatString = "F" + decimals, ShowButtonSpinner = false, NumberFormat = NumberFormatInfo.InvariantInfo,
            MinWidth = 0, MinHeight = 24, Height = 24, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(6, 2), Margin = new Thickness(6, 0, 0, 0),
        };
        AutomationProperties.SetName(box, p.Label + " value");
        void Changed(double v) { if (!_updating) session.Edit(p.Key, r => p.With(r, MathF.Round((float)v / p.Step) * p.Step)); }
        slider.ValueChanged += (_, e) => Changed(e.NewValue);
        box.ValueChanged += (_, e) => { if (e.NewValue is { } v) Changed((double)v); };
        var row = Cells(p.Label, p.Help, slider, box);
        if (p.Shuffles) Place(row, Lock(session, p.Key, p.Label), 3);
        _refresh.Add(r =>
        {
            float v = p.Get(r);
            slider.Value = v;
            box.Value = Math.Clamp(Math.Round((decimal)v, decimals), (decimal)p.Min, (decimal)p.Max);
            row.IsVisible = p.Applies?.Invoke(r) ?? true;
        });
        return row;
    }

    private Grid Row(EditorSession session, ChoiceParameter p)
    {
        Avalonia.Controls.Control input;
        if (p.Options is [("false", _), ("true", _)])
        {
            var check = new CheckBox { MinHeight = 24 };
            check.IsCheckedChanged += (_, _) => { if (!_updating) session.Edit(p.Key, r => p.With(r, check.IsChecked == true ? "true" : "false")); };
            _refresh.Add(r => check.IsChecked = p.Get(r) == "true");
            input = check;
        }
        else
        {
            var list = new ComboBox { ItemsSource = p.Options.Select(o => o.Label).ToList(), HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 26 };
            list.SelectionChanged += (_, _) => { if (!_updating && list.SelectedIndex >= 0) session.Edit(p.Key, r => p.With(r, p.Options[list.SelectedIndex].Id)); };
            _refresh.Add(r => list.SelectedIndex = Array.FindIndex(p.Options, o => o.Id.Equals(p.Get(r), StringComparison.OrdinalIgnoreCase)));
            input = list;
        }
        AutomationProperties.SetName(input, p.Label);
        var row = Cells(p.Label, p.Help, input, null);
        if (EditorSession.Loose.Contains(p.Key)) Place(row, Lock(session, p.Key, p.Label), 3);
        _refresh.Add(r => row.IsVisible = p.Applies?.Invoke(r) ?? true);
        return row;
    }

    private Grid ColorRow(EditorSession session, string key, string label, Func<ShipRecipe, string> get, Func<ShipRecipe, string, ShipRecipe> with)
    {
        var picker = new ColorPicker { IsAlphaEnabled = false, HorizontalAlignment = HorizontalAlignment.Stretch, Height = 26 };
        AutomationProperties.SetName(picker, label + " colour");
        var clear = new Button { Content = "Clear", Padding = new Thickness(6, 2), Margin = new Thickness(6, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Stretch };
        ToolTip.SetTip(clear, "Back to the colour of the set");
        picker.ColorChanged += (_, e) => { if (!_updating) session.Edit(key, r => with(r, $"#{e.NewColor.R:x2}{e.NewColor.G:x2}{e.NewColor.B:x2}")); };
        clear.Click += (_, _) => session.Edit(key, r => with(r, ""));
        var row = Cells(label, "Your own colour in place of the one from the set", picker, clear);
        _refresh.Add(r =>
        {
            string own = get(r);
            clear.IsVisible = own != "";
            picker.Opacity = own == "" ? 0.55 : 1;
            if (own != "") picker.Color = Color.Parse(own);
        });
        // Until there is an own colour, the picker shows the one in use.
        session.ShipChanged += () =>
        {
            if (get(session.Recipe) != "" || session.Ship is not { } ship) return;
            var c = ship.Design.Colors;
            var v = key switch { "hullColor" => c.Hull, "trimColor" => c.Trim, "sailColor" => c.Sail, _ => c.Accent };
            _updating = true;
            picker.Color = Color.FromRgb((byte)(v.X * 255 + 0.5f), (byte)(v.Y * 255 + 0.5f), (byte)(v.Z * 255 + 0.5f));
            _updating = false;
        };
        return row;
    }

    private static Grid Cells(string label, string help, Avalonia.Controls.Control input, Avalonia.Controls.Control? extra)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(extra is null ? "104,*,0,26" : "104,*,62,26"), Margin = new Thickness(0, 1), Background = Brushes.Transparent };
        ToolTip.SetTip(grid, help);
        Place(grid, new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis }, 0);
        Place(grid, input, 1);
        if (extra is not null) Place(grid, extra, 2);
        return grid;
    }

    private static void Place(Grid grid, Avalonia.Controls.Control c, int column)
    {
        c.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(c, column);
        grid.Children.Add(c);
    }

    public static ToggleButton Lock(EditorSession session, string key, string label)
    {
        var button = new ToggleButton { Classes = { "lock" }, Content = new PathIcon { Data = Geometry.Parse(LockIcon) }, HorizontalAlignment = HorizontalAlignment.Right };
        ToolTip.SetTip(button, $"Keep {label.ToLowerInvariant()} when shuffling");
        AutomationProperties.SetName(button, "Lock " + label);
        button.IsCheckedChanged += (_, _) => { if (button.IsChecked == true) session.Locked.Add(key); else session.Locked.Remove(key); };
        return button;
    }
}
