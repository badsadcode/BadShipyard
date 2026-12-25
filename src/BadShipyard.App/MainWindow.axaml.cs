using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using BadShipyard.Core;
using BadShipyard.Rendering;

namespace BadShipyard.App;

public sealed partial class MainWindow : Window
{
    private static readonly FilePickerFileType RecipeType = new("BadShipyard recipe") { Patterns = ["*.ship-recipe.json", "*.json"] };
    private static readonly string[] Views = Cameras.Outside;

    private readonly EditorSession _session = new();
    private readonly List<(Button Tile, ShipPreset Preset)> _presets = [];
    private readonly Dictionary<string, TextBlock> _facts = [];
    private string? _folder;
    private bool _updating, _closing;
    private FrameStats _stats;

    public MainWindow() : this(null) { }

    public MainWindow(string? file)
    {
        InitializeComponent();
        Marks.Viewport = View;
        BuildPresets();
        foreach (string fact in new[] { "Triangles", "All levels", "Draw calls", "Collision", "Size", "Mass", "Stability" }) AddFact(fact);
        Parameters.Bind(_session);
        Controls.Bind(View.Motion);
        SeedLock.Content = ParameterPanel.Lock(_session, "seed", "Seed");

        NameBox.TextChanged += (_, _) => { if (!_updating) _session.Edit("name", r => r with { Name = NameBox.Text ?? "" }); };
        SeedBox.ValueChanged += (_, e) => { if (!_updating && e.NewValue is { } v) _session.Edit("seed", r => r with { Seed = (ulong)v }); };
        UndoButton.Click += (_, _) => _session.Undo();
        RedoButton.Click += (_, _) => _session.Redo();
        ShuffleButton.Click += (_, _) => _session.Shuffle();
        SurpriseButton.Click += (_, _) => _session.Surprise();
        OpenButton.Click += (_, _) => Try(Open);
        SaveButton.Click += (_, _) => Try(async () => { await Save(); });
        ExportNowButton.Click += (_, _) => Try(Export);
        ArcadeOption.IsCheckedChanged += (_, _) => UsePreset();
        UsePreset();

        Button[] views = [QuarterButton, SideButton, BowButton, SternButton, TopButton];
        for (int i = 0; i < views.Length; i++) { string name = Views[i]; views[i].Click += (_, _) => { View.Look(name); View.Focus(); }; }
        BoardButton.IsCheckedChanged += (_, _) => { if (BoardButton.IsChecked == true) View.Board(); else if (View.Aboard) View.Look("quarter"); };
        View.AboardChanged += () => { BoardButton.IsChecked = View.Aboard; BoardButton.Content = View.Aboard ? "Leave the ship" : "Go on board"; Help(); };
        ShowPlaceholders.IsCheckedChanged += (_, _) => View.Placeholders = ShowPlaceholders.IsChecked == true;
        ShowPlaces.IsCheckedChanged += (_, _) => Marks.Places = ShowPlaces.IsChecked == true;
        ShowFloating.IsCheckedChanged += (_, _) => Marks.Floating = ShowFloating.IsChecked == true;
        ShowCollision.IsCheckedChanged += (_, _) => Marks.Collision = ShowCollision.IsChecked == true;
        SectionList.SelectionChanged += (_, _) => View.Section = (Section)SectionList.SelectedIndex;
        LevelList.SelectionChanged += (_, _) => View.Level = LevelList.SelectedIndex - 1;
        ModeList.SelectionChanged += (_, _) => View.Mode = (ViewMode)ModeList.SelectedIndex;
        WaveSlider.ValueChanged += (_, e) => View.WaveStrength = (float)e.NewValue;
        PlayAllButton.Click += (_, _) => { if (_session.Ship is { } ship) { bool on = !ship.Structure.Controls.Any(c => View.Motion.Playing(c.Id)); foreach (var c in ship.Structure.Controls) View.Motion.Play(c, on); } };
        RestButton.Click += (_, _) => View.Motion.Rest();
        View.Motion.Changed += () => PlayAllButton.Content = _session.Ship?.Structure.Controls.Any(c => View.Motion.Playing(c.Id)) == true ? "Stop" : "Play all";

        View.FrameRendered += stats => { _stats = stats; ShowStats(); HintBox.IsVisible = View.Hint is not null; HintText.Text = View.Hint; };
        View.Drawn += () => { if (Marks.Places || Marks.Floating || Marks.Collision) Marks.InvalidateVisual(); };
        View.Failed += message => Status("The picture cannot be drawn: " + message);
        foreach (var box in new[] { ShowPlaces, ShowFloating, ShowCollision }) box.IsCheckedChanged += (_, _) => Marks.InvalidateVisual();

        _session.RecipeChanged += ShowRecipe;
        _session.ShipChanged += ShowShip;
        _session.Failed += e => Status("This ship cannot be built: " + e.Message);
        Help();
        AddHandler(KeyDownEvent, Shortcut, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _session.Start();
        if (file is not null) Try(() => { OpenFile(file); return Task.CompletedTask; });
        Opened += (_, _) => View.Focus();
    }

    private void BuildPresets()
    {
        foreach (var group in ShipPreset.All.GroupBy(p => p.Group))
        {
            var grid = new UniformGrid { Columns = 3 };
            PresetList.Children.Add(new TextBlock { Text = group.Key, Classes = { "muted" }, Margin = new Thickness(3, 6, 0, 1) });
            PresetList.Children.Add(grid);
            foreach (var p in group) AddTile(grid, p);
        }
    }

    private void AddTile(UniformGrid grid, ShipPreset p)
    {
        var tile = new Button { Classes = { "tile" } };
        using var picture = AssetLoader.Open(new Uri($"avares://BadShipyard/Assets/{p.Id}.png"));
        tile.Content = new StackPanel { Children = { new Avalonia.Controls.Image { Source = new Bitmap(picture), Height = 58 }, new TextBlock { Text = p.Label, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 1) } } };
        ToolTip.SetTip(tile, p.About);
        AutomationProperties.SetName(tile, p.Label);
        tile.Click += (_, _) => _session.Open(p.Recipe with { Look = _session.Recipe.Look });
        grid.Children.Add(tile);
        _presets.Add((tile, p));
    }

    private void AddFact(string name)
    {
        int row = _facts.Count;
        Facts.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        var label = new TextBlock { Text = name, Classes = { "muted" }, Margin = new Thickness(0, 1) };
        var value = new TextBlock { HorizontalAlignment = HorizontalAlignment.Right };
        Grid.SetRow(label, row); Grid.SetRow(value, row); Grid.SetColumn(value, 1);
        Facts.Children.Add(label); Facts.Children.Add(value);
        _facts[name] = value;
    }

    private void ShowRecipe()
    {
        _updating = true;
        var r = _session.Recipe;
        if (NameBox.Text != r.Name) NameBox.Text = r.Name;
        SeedBox.Value = r.Seed;
        UndoButton.IsEnabled = _session.CanUndo;
        RedoButton.IsEnabled = _session.CanRedo;
        Title = $"{(_session.Unsaved ? "● " : "")}{r.Name} · BadShipyard";
        foreach (var (tile, p) in _presets)
        {
            bool chosen = p.Recipe.Name == r.Name;
            if (chosen && !tile.Classes.Contains("chosen")) tile.BringIntoView();
            tile.Classes.Set("chosen", chosen);
        }
        _updating = false;
    }

    private void ShowShip()
    {
        if (_session.Ship is not { } ship) return;
        if (View.Ship != ship)
        {
            View.Show(ship);
            Controls.Show(ship.Structure);
            var w = ship.Water;
            bool wreck = ship.Design.IsWreck;
            ShowPlaceholders.IsEnabled = ship.Structure.Props.Any(p => p.Empty);
            BoardButton.IsEnabled = ShowPlaces.IsEnabled = ShowFloating.IsEnabled = SectionList.IsEnabled = WaveSlider.IsEnabled = PlayAllButton.IsEnabled = RestButton.IsEnabled = !wreck;
            if (wreck) SectionList.SelectedIndex = 0;
            _facts["All levels"].Text = string.Join(" / ", ship.Lods.Select(l => l.Triangles));
            _facts["Collision"].Text = $"{ship.Walk.TriangleCount} triangles";
            _facts["Size"].Text = $"{ship.Design.R.Length:F1} x {ship.Design.R.Beam:F1} m";
            _facts["Mass"].Text = wreck ? "–" : w.Mass < 1000 ? $"{w.Mass:F0} kg" : $"{w.Mass / 1000:F1} t";
            _facts["Stability"].Text = wreck ? "a wreck" : $"{w.Stability:F2} m, {(w.Stability <= 0 ? "capsizes" : w.Stability < 0.35f ? "tender" : w.Stability < 1.3f ? "steady" : "stiff")}";
            NotesText.Text = string.Join("\n", ship.Notes);
            ShowStats();
        }
    }

    private void ShowStats()
    {
        _facts["Triangles"].Text = $"{_stats.Triangles} of {_session.Recipe.TriangleBudget}, {(_stats.Level switch { 0 => "close", 1 => "middle", _ => "far" })}";
        _facts["Draw calls"].Text = _stats.DrawCalls.ToString();
    }

    private void Help() => HelpText.Text = View.Aboard ? "W A S D walk · drag to look around · E use · Esc leave" : "Drag to turn · right-drag to move · wheel to zoom · double-click to reset";

    private void Status(string text) => StatusText.Text = text;

    private void Shortcut(object? sender, KeyEventArgs e)
    {
        bool typing = FocusManager?.GetFocusedElement() is TextBox;
        if (e.KeyModifiers == KeyModifiers.None && !typing && e.Key is >= Key.D1 and <= Key.D5) { View.Look(Views[e.Key - Key.D1]); e.Handled = true; return; }
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control)) return;
        bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        e.Handled = true;
        switch (e.Key)
        {
            // In a text box these belong to the text.
            case Key.Z when !typing: if (shift) _session.Redo(); else _session.Undo(); break;
            case Key.Y when !typing: _session.Redo(); break;
            case Key.O: Try(Open); break;
            case Key.S: Try(async () => { await Save(); }); break;
            case Key.E: ExportButton.Flyout!.ShowAt(ExportButton); break;
            case Key.R: if (shift) _session.Surprise(); else _session.Shuffle(); break;
            default: e.Handled = false; break;
        }
    }

    // ---------------------------------------------------------------- files

    private async void Try(Func<Task> action)
    {
        try { await action(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException or ArgumentException) { Status(e.Message); }
    }

    private async Task<IStorageFolder?> StartFolder() => _folder is null ? null : await StorageProvider.TryGetFolderFromPathAsync(_folder);

    private void OpenFile(string path)
    {
        _session.Open(ShipRecipe.FromJson(File.ReadAllText(path)));
        _folder = Path.GetDirectoryName(Path.GetFullPath(path));
        Status("Opened " + Path.GetFileName(path));
    }

    private async Task Open()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Open recipe", SuggestedStartLocation = await StartFolder(), FileTypeFilter = [RecipeType] });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path) OpenFile(path);
    }

    private async Task<bool> Save()
    {
        var recipe = _session.Recipe;
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = "Save recipe", SuggestedStartLocation = await StartFolder(), SuggestedFileName = Exporter.FileName(recipe.Name) + ".ship-recipe.json", FileTypeChoices = [RecipeType] });
        if (file?.TryGetLocalPath() is not { } path) return false;
        await File.WriteAllTextAsync(path, recipe.ToJson());
        _folder = Path.GetDirectoryName(path);
        _session.MarkSaved(recipe);
        Status("Saved " + Path.GetFileName(path));
        return true;
    }

    /// <summary>The two presets only set the boxes; every box can still be changed.</summary>
    private void UsePreset()
    {
        var o = ExportOptions.For(ArcadeOption.IsChecked == true ? ExportPreset.Arcade : ExportPreset.Decorative);
        (RoomsBox.IsChecked, PartsBox.IsChecked, AnimationsBox.IsChecked, PlacesBox.IsChecked) = (o.Rooms, o.MovingParts, o.Animations, o.Interactions);
        (PhysicsBox.IsChecked, CollisionBox.IsChecked, LodsBox.IsChecked) = (o.Physics, o.Collision, o.Lods);
        PropsBox.SelectedIndex = (int)(o.MovingParts ? PropExport.Separate : PropExport.Merged);
    }

    private async Task Export()
    {
        var options = new ExportOptions
        {
            Rooms = RoomsBox.IsChecked == true, MovingParts = PartsBox.IsChecked == true, Animations = AnimationsBox.IsChecked == true, Interactions = PlacesBox.IsChecked == true, Physics = PhysicsBox.IsChecked == true,
            Collision = CollisionBox.IsChecked == true, Lods = LodsBox.IsChecked == true, GodotCollision = GodotBox.IsChecked == true, SharedTexture = SharedBox.IsChecked == true, Props = (PropExport)PropsBox.SelectedIndex,
        };
        ExportButton.Flyout!.Hide();
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Choose a folder for the GLB files", SuggestedStartLocation = await StartFolder() });
        if (folders.Count == 0 || folders[0].TryGetLocalPath() is not { } folder) return;
        _folder = folder;
        var recipe = _session.Recipe;
        Status("Exporting…");
        var written = await Task.Run(() => Exporter.Save(recipe, options, folder));
        Status($"Exported {written.Count} files, {written.Sum(p => new FileInfo(p).Length) / 1024} KB, to {folder}");
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_closing || !_session.Unsaved || e.CloseReason == WindowCloseReason.OSShutdown) return;
        e.Cancel = true;
        var save = new Button { Content = "Save recipe", Classes = { "primary" } };
        var drop = new Button { Content = "Close without saving" };
        var stay = new Button { Content = "Keep editing" };
        var dialog = new Window
        {
            Title = "BadShipyard", SizeToContent = SizeToContent.WidthAndHeight, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Background,
            Content = new StackPanel { Margin = new Thickness(22), Spacing = 18, Children = { new TextBlock { Text = $"Save the changes to {_session.Recipe.Name}?" }, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { save, drop, stay } } } },
        };
        save.Click += (_, _) => { dialog.Close(); Try(async () => { if (await Save()) { _closing = true; Close(); } }); };
        drop.Click += (_, _) => { _closing = true; dialog.Close(); Close(); };
        stay.Click += (_, _) => dialog.Close();
        _ = dialog.ShowDialog(this);
    }
}
