using BadShipyard.Core;

namespace BadShipyard.App;

/// <summary>The document: current recipe, undo history, locks and the generated ship. Knows nothing about controls.</summary>
public sealed class EditorSession
{
    private readonly Stack<ShipRecipe> _undo = new(), _redo = new();
    private string? _lastEdit;
    private DateTime _lastEditTime;
    private bool _busy, _dirty;

    /// <summary>What Surprise me varies: the last preset or file, so a sloop stays a sloop.</summary>
    private ShipRecipe _base = ShipPreset.Get("sloop").Recipe;

    /// <summary>Choices that Surprise me may change. The others decide what kind of ship it is.</summary>
    public static readonly string[] Loose = ["palette", "sailPattern", "figurehead"];

    public ShipRecipe Recipe { get; private set; } = ShipPreset.Get("sloop").Recipe;
    /// <summary>The recipe as last saved, opened or taken from a preset.</summary>
    public ShipRecipe Saved { get; private set; } = ShipPreset.Get("sloop").Recipe;
    public Ship? Ship { get; private set; }
    /// <summary>Settings that Surprise me must leave alone.</summary>
    public HashSet<string> Locked { get; } = [];
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public bool Busy => _busy;
    public bool Unsaved => Recipe != Saved && ShipPreset.All.All(p => p.Recipe with { Look = Recipe.Look } != Recipe);

    /// <summary>The recipe was edited or replaced.</summary>
    public event Action? RecipeChanged;
    /// <summary>A new ship is ready, or generating started or stopped.</summary>
    public event Action? ShipChanged;
    public event Action<Exception>? Failed;

    /// <summary>Applies one edit. Quick repeats of the same edit (dragging a slider) become one undo step.</summary>
    public void Edit(string key, Func<ShipRecipe, ShipRecipe> change)
    {
        var next = change(Recipe);
        if (next == Recipe) return;
        var now = DateTime.UtcNow;
        if (key != _lastEdit || now - _lastEditTime > TimeSpan.FromSeconds(1)) _undo.Push(Recipe);
        (_lastEdit, _lastEditTime) = (key, now);
        _redo.Clear();
        Set(next);
    }

    /// <summary>An edit that is always its own undo step.</summary>
    public void Replace(ShipRecipe recipe)
    {
        _lastEdit = null;
        Edit("", _ => recipe);
        _lastEdit = null;
    }

    /// <summary>A preset or a file becomes the new starting point.</summary>
    public void Open(ShipRecipe recipe)
    {
        Saved = _base = recipe;
        Replace(recipe);
        RecipeChanged?.Invoke();
    }

    public void MarkSaved(ShipRecipe recipe)
    {
        Saved = recipe;
        RecipeChanged?.Invoke();
    }

    public void Shuffle() => Replace(Recipe with { Seed = NewSeed() });

    /// <summary>New random values for everything that is not locked, around those of the last preset or file.</summary>
    public void Surprise()
    {
        var random = Random.Shared;
        var next = Recipe with { Seed = NewSeed() };
        foreach (var p in ShipParameters.Numbers)
        {
            if (!p.Shuffles || Locked.Contains(p.Key) || p.Applies?.Invoke(next) == false) continue;
            float usual = p.Get(_base), roll = random.NextSingle() + random.NextSingle() - 1; // small changes are likelier
            // Up to a third of the value or a fifth of the range, whichever is smaller: further away ships stop looking like ships.
            float reach = MathF.Min((p.Max - p.Min) * 0.2f, MathF.Max(MathF.Abs(usual) * 0.35f, p.Step * 2));
            next = p.With(next, Math.Clamp(usual + roll * reach, p.Min, p.Max));
        }
        foreach (var p in ShipParameters.Choices.Where(p => Loose.Contains(p.Key) && !Locked.Contains(p.Key) && p.Applies?.Invoke(next) != false))
            next = p.With(next, p.Options[random.Next(p.Options.Length)].Id);
        Replace(next);
    }

    private ulong NewSeed() => Locked.Contains("seed") ? Recipe.Seed : (ulong)Random.Shared.Next(1, 1_000_000);

    public void Undo() => Step(_undo, _redo);
    public void Redo() => Step(_redo, _undo);
    public void Start() => Set(Recipe);

    private void Step(Stack<ShipRecipe> from, Stack<ShipRecipe> to)
    {
        if (!from.TryPop(out var recipe)) return;
        to.Push(Recipe);
        _lastEdit = null;
        Set(recipe);
    }

    private void Set(ShipRecipe recipe)
    {
        bool visible = Ship is null || recipe with { Name = "" } != Recipe with { Name = "" };
        Recipe = recipe;
        RecipeChanged?.Invoke();
        if (visible) _ = Regenerate();
    }

    /// <summary>Generates off the UI thread. While one is running, newer edits collapse into a single rerun.</summary>
    private async Task Regenerate()
    {
        _dirty = true;
        if (_busy) return;
        _busy = true;
        try
        {
            while (_dirty)
            {
                _dirty = false;
                var recipe = Recipe;
                Ship = await Task.Run(() => Ship.Generate(recipe));
                ShipChanged?.Invoke();
            }
        }
        catch (Exception e) { Failed?.Invoke(e); }
        finally { _busy = false; ShipChanged?.Invoke(); }
    }
}
