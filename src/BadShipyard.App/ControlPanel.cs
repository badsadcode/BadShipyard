using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using BadShipyard.Core;

namespace BadShipyard.App;

/// <summary>A slider and a play button for every moving part of the ship.</summary>
public sealed class ControlPanel : StackPanel
{
    private const string PlayIcon = "M0 0L9 5.5L0 11z", PauseIcon = "M0 0h3v11H0zM6 0h3v11H6z";
    private readonly Dictionary<string, (Slider Slider, ToggleButton Play, TextBlock Value, Core.Control Control)> _rows = [];
    private Motion? _motion;
    private string _shown = "";
    private bool _updating;

    public void Bind(Motion motion)
    {
        _motion = motion;
        motion.Changed += Refresh;
    }

    public void Show(ShipStructure ship)
    {
        // The same rows as before keep their place, so a slider can be dragged while the ship changes.
        string now = string.Join("|", ship.Controls.Select(c => $"{c.Id} {c.Label} {c.Min} {c.Max}"));
        if (now != _shown)
        {
            _shown = now;
            _rows.Clear();
            Children.Clear();
            foreach (var c in ship.Controls) Children.Add(Row(c));
            if (ship.Controls.Count == 0) Children.Add(new TextBlock { Text = "Nothing here moves.", Classes = { "muted" } });
        }
        Refresh();
    }

    private Grid Row(Core.Control c)
    {
        var slider = new Slider { Minimum = 0, Maximum = 1, SmallChange = 0.02, LargeChange = 0.1 };
        AutomationProperties.SetName(slider, c.Label);
        slider.ValueChanged += (_, e) => { if (!_updating) _motion!.Set(c.Id, (float)e.NewValue); };
        var play = new ToggleButton { Classes = { "play" }, Content = new PathIcon { Data = Geometry.Parse(PlayIcon) } };
        AutomationProperties.SetName(play, "Play " + c.Label);
        ToolTip.SetTip(play, c.Loop ? "Round and round" : "Back and forth");
        play.IsCheckedChanged += (_, _) => { if (!_updating) _motion!.Play(c, play.IsChecked == true); };
        var value = new TextBlock { Classes = { "muted" }, TextAlignment = TextAlignment.Right };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("112,*,46,32"), Margin = new Thickness(0, 1), Background = Brushes.Transparent };
        ToolTip.SetTip(grid, $"In the exported file: control and clip \"{c.Id}\"");
        Avalonia.Controls.Control[] cells = [new TextBlock { Text = c.Label, TextTrimming = TextTrimming.CharacterEllipsis }, slider, value, play];
        for (int i = 0; i < cells.Length; i++)
        {
            cells[i].VerticalAlignment = VerticalAlignment.Center;
            if (i == 3) cells[i].HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(cells[i], i);
            grid.Children.Add(cells[i]);
        }
        _rows[c.Id] = (slider, play, value, c);
        return grid;
    }

    private void Refresh()
    {
        if (_motion is null) return;
        _updating = true;
        foreach (var (id, (slider, play, text, c)) in _rows)
        {
            float t = _motion[c], v = Geo.Lerp(c.Min, c.Max, t);
            slider.Value = t;
            text.Text = c.Unit switch { "degrees" => $"{v:F0}°", "metres" => $"{v:F1} m", _ => $"{v * 100:F0}%" };
            bool on = _motion.Playing(id);
            if (play.IsChecked != on || play.Tag is null)
            {
                play.Tag = on;
                play.IsChecked = on;
            }
            ((PathIcon)play.Content!).Data = on ? Pause : Play;
        }
        _updating = false;
    }

    private static readonly Geometry Play = Geometry.Parse(PlayIcon), Pause = Geometry.Parse(PauseIcon);
}
