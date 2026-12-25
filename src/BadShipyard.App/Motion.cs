using BadShipyard.Core;

namespace BadShipyard.App;

/// <summary>Where every control stands, and which ones are moving. Times run from 0 to 1.</summary>
public sealed class Motion
{
    private readonly Dictionary<string, float> _values = [];
    private readonly Dictionary<string, float> _goals = [];
    private readonly Dictionary<string, float> _playing = [];
    private IReadOnlyList<Control> _controls = [];

    public IReadOnlyDictionary<string, float> Values => _values;
    public bool Moving => _goals.Count > 0 || _playing.Count > 0;
    public event Action? Changed;

    /// <summary>A new ship keeps the positions of controls it also has.</summary>
    public void Use(ShipStructure ship)
    {
        _controls = ship.Controls;
        foreach (string id in _values.Keys.Concat(_playing.Keys).Concat(_goals.Keys).Distinct().Where(id => _controls.All(c => c.Id != id)).ToList()) { _values.Remove(id); _goals.Remove(id); _playing.Remove(id); }
        Changed?.Invoke();
    }

    public float this[Control c] => _values.GetValueOrDefault(c.Id, c.RestTime);
    public bool Playing(string id) => _playing.ContainsKey(id);

    public void Set(string id, float time)
    {
        _goals.Remove(id);
        _playing.Remove(id);
        _values[id] = Math.Clamp(time, 0, 1);
        Changed?.Invoke();
    }

    public void Go(Control c, float time) { _playing.Remove(c.Id); _goals[c.Id] = Math.Clamp(time, 0, 1); Changed?.Invoke(); }

    /// <summary>To the other end, or round and round.</summary>
    public void Toggle(Control c) { if (c.Loop) Play(c, !Playing(c.Id)); else Go(c, (_goals.TryGetValue(c.Id, out float goal) ? goal : this[c]) > 0.5f ? 0 : 1); }

    public void Play(Control c, bool on)
    {
        _goals.Remove(c.Id);
        if (on) _playing[c.Id] = 1; else _playing.Remove(c.Id);
        Changed?.Invoke();
    }

    /// <summary>Everything back to how the ship is exported.</summary>
    public void Rest() { _playing.Clear(); _goals.Clear(); foreach (var c in _controls) if (_values.ContainsKey(c.Id)) _goals[c.Id] = c.RestTime; Changed?.Invoke(); }

    public void Advance(float seconds)
    {
        if (!Moving) return;
        foreach (var c in _controls)
        {
            float step = seconds / c.Seconds, now = this[c];
            if (_goals.TryGetValue(c.Id, out float goal))
            {
                _values[c.Id] = now < goal ? MathF.Min(goal, now + step) : MathF.Max(goal, now - step);
                if (_values[c.Id] == goal) _goals.Remove(c.Id);
            }
            else if (_playing.TryGetValue(c.Id, out float way))
            {
                float next = now + step * way;
                if (c.Loop) next -= MathF.Floor(next);
                else if (next is < 0 or > 1) { _playing[c.Id] = -way; next = Math.Clamp(next, 0, 1); }
                _values[c.Id] = next;
            }
        }
        Changed?.Invoke();
    }
}
