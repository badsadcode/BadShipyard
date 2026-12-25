using System.Diagnostics;
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using Avalonia.Rendering;
using Avalonia.Threading;
using BadShipyard.Core;
using BadShipyard.Rendering;
using Rect = Avalonia.Rect;

namespace BadShipyard.App;

/// <summary>Camera, input and walking on board. The GL calls live in <see cref="ShipRenderer"/>.</summary>
public sealed class ShipViewport : OpenGlControlBase, ICustomHitTest
{
    private const float AboardAngle = 1.2f, Near = 0.05f;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly HashSet<Key> _keys = [];
    private ShipRenderer? _renderer;
    private bool _upload;
    private float _yaw = 0.84f, _pitch = 0.3f, _distance = 20, _eyeHeight;
    private Vector3 _target;
    private Point _lastPointer;
    private TimeSpan _lastFrame, _lastReport;
    private Passenger? _person;
    private Core.Control? _steering;
    private Pose? _pose;
    private Matrix4x4 _ride = Matrix4x4.Identity;

    public Ship? Ship { get; private set; }
    public Motion Motion { get; } = new();
    public ViewMode Mode { get; set; }
    public Section Section { get; set; }
    public bool Placeholders { get; set; } = true;
    /// <summary>-1 picks levels by distance, like a game would.</summary>
    public int Level { get; set; } = -1;
    public float WaveStrength { get; set; } = 0.3f;

    public bool Aboard => _person is not null;
    /// <summary>The part within reach on board, what E and F would do with it, or null.</summary>
    public string? Hint { get; private set; }
    public Pose? Pose => _pose;

    public event Action<FrameStats>? FrameRendered;
    public event Action? Drawn;
    public event Action? AboardChanged;
    public event Action<string>? Failed;

    public ShipViewport() => Focusable = true;

    public bool HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    public void Show(Ship ship)
    {
        bool first = Ship is null || Ship.Design.IsWreck != ship.Design.IsWreck;
        float before = Ship is null ? 0 : Cameras.Frame(Ship).Radius, after = Cameras.Frame(ship).Radius;
        var place = _person?.Feet;
        Ship = ship;
        _upload = true;
        Motion.Use(ship.Structure);
        if (ship.Design.IsWreck) Leave();
        if (_person is not null) { _person = new Passenger(ship, place); _steering = null; }
        // A much larger or smaller ship gets a new view; small changes leave the camera alone.
        else if (first || after > before * 1.25f || after < before * 0.8f) Look("quarter");
        RequestNextFrameRendering();
    }

    public void Look(string view)
    {
        if (Ship is null) return;
        Leave();
        var (eye, target) = Cameras.Get(Ship, view);
        // Leave room for the bars above and below.
        Aim(target + (eye - target) * 1.06f, target);
    }

    private void Aim(Vector3 eye, Vector3 target)
    {
        var back = eye - target;
        _distance = back.Length();
        _yaw = MathF.Atan2(back.X, back.Z);
        _pitch = MathF.Asin(Math.Clamp(back.Y / _distance, -0.999f, 0.999f));
        _target = target;
        RequestNextFrameRendering();
    }

    // ---------------------------------------------------------------- on board

    public void Board()
    {
        if (Ship is null || Ship.Design.IsWreck || _person is not null) return;
        _person = new Passenger(Ship);
        _eyeHeight = _person.Eye.Y;
        // Looking towards the longer side of the deck.
        _yaw = _person.Feet.Z > 0 ? 0 : MathF.PI;
        _pitch = 0.12f;
        AboardChanged?.Invoke();
        Focus();
    }

    public void Leave()
    {
        if (_person is null) return;
        _person = null; _steering = null; Hint = null;
        AboardChanged?.Invoke();
    }

    /// <summary>Uses what is within reach. A second thing at the same place has its own key.</summary>
    private void Use(int which)
    {
        if (_person is null || Ship is null) return;
        if (_steering is not null) { _steering = null; return; }
        if (_person.Within(Ahead3()) is not { } part) return;
        var controls = Passenger.ControlsAt(Ship.Structure, part.Id);
        if (part.Type is "seat" or "bed" && which == 0) { _person.Sit(part); return; }
        if (which >= controls.Count) return;
        if (controls[which].Id == "steer") _steering = controls[which]; else Motion.Toggle(controls[which]);
    }

    private string? Describe()
    {
        if (_person is null || Ship is null) return null;
        if (_steering is not null) return "A and D  steer      E  let go";
        if (_person.Within(Ahead3()) is not { } part) return null;
        if (_person.Seat is not null) return "E  get up";
        if (part.Type is "seat" or "bed") return $"E  {part.Use!.Verb.ToLowerInvariant()}: {part.Label}";
        var controls = Passenger.ControlsAt(Ship.Structure, part.Id);
        if (controls.Count == 0) return part.Label;
        if (controls.Count == 1) return $"E  {part.Use!.Verb.ToLowerInvariant()}: {part.Label}";
        return $"E  {controls[0].Label}      F  {controls[1].Label}";
    }

    private Vector3 Ahead3() => -new Vector3(MathF.Sin(_yaw) * MathF.Cos(_pitch), MathF.Sin(_pitch), MathF.Cos(_yaw) * MathF.Cos(_pitch));

    private void Walk(float seconds)
    {
        var move = Vector3.Zero;
        Vector3 right = new(MathF.Cos(_yaw), 0, -MathF.Sin(_yaw)), ahead = new(-MathF.Sin(_yaw), 0, -MathF.Cos(_yaw));
        bool left = _keys.Contains(Key.A) || _keys.Contains(Key.Left), rightKey = _keys.Contains(Key.D) || _keys.Contains(Key.Right);
        if (_steering is { } steer)
        {
            float to = steer.RestTime + ((rightKey ? 0.5f : 0) - (left ? 0.5f : 0)), now = Motion[steer], step = seconds / steer.Seconds;
            if (MathF.Abs(to - now) > 1e-4f) Motion.Set(steer.Id, now < to ? MathF.Min(to, now + step) : MathF.Max(to, now - step));
        }
        else
        {
            if (_keys.Contains(Key.W) || _keys.Contains(Key.Up)) move += ahead;
            if (_keys.Contains(Key.S) || _keys.Contains(Key.Down)) move -= ahead;
            if (rightKey) move += right;
            if (left) move -= right;
        }
        if (move != Vector3.Zero) move = Vector3.Normalize(move);
        if (_person is not null)
        {
            if (_pose is not null) _person.Move(new Vector2(move.X, move.Z) * seconds * 1.9f, _pose);
            // Steps are climbed, not jumped.
            _eyeHeight = Geo.Lerp(_eyeHeight, _person.Eye.Y, 1 - MathF.Exp(-seconds * 12));
        }
        else if (Ship is not null && move != Vector3.Zero)
        {
            float reach = Cameras.Frame(Ship).Radius;
            _target = Vector3.Clamp(_target + move * seconds * MathF.Max(2, _distance * 0.6f), new Vector3(-reach), new Vector3(reach));
        }
    }

    // ---------------------------------------------------------------- drawing

    private (Vector3 Eye, Vector3 Target, float Angle) Camera()
    {
        if (_person is not null)
        {
            var at = Vector3.Transform(_person.Eye with { Y = _eyeHeight }, _ride);
            return (at, at + Ahead3(), AboardAngle);
        }
        var eye = _target - Ahead3() * _distance;
        // The camera is not a diver.
        eye.Y = MathF.Max(eye.Y, 0.35f);
        return (eye, _target, View.FieldOfView);
    }

    /// <summary>Where a point of the ship is on the screen, or null if it is behind the camera.</summary>
    public Point? Project(Vector3 point)
    {
        if (Bounds.Height < 1) return null;
        var (eye, target, angle) = Camera();
        var view = Vector3.Transform(Vector3.Transform(point, _ride), Matrix4x4.CreateLookAt(eye, target, Vector3.UnitY));
        if (view.Z > -Near) return null;
        double scale = Bounds.Height / 2 / MathF.Tan(angle / 2) / -view.Z;
        return new Point(Bounds.Width / 2 + view.X * scale, Bounds.Height / 2 - view.Y * scale);
    }

    protected override void OnOpenGlInit(GlInterface gl)
    {
        try { _renderer = new ShipRenderer(gl.GetProcAddress, GlVersion.Type == GlProfileType.OpenGLES); }
        catch (Exception e) { Report(e); }
        _upload = Ship is not null;
    }

    protected override void OnOpenGlDeinit(GlInterface gl)
    {
        _renderer?.Dispose();
        _renderer = null;
    }

    protected override void OnOpenGlRender(GlInterface gl, int framebuffer)
    {
        if (_renderer is null || Ship is null) return;
        double scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        int width = Math.Max(1, (int)(Bounds.Width * scaling)), height = Math.Max(1, (int)(Bounds.Height * scaling));
        var now = _clock.Elapsed;
        float seconds = MathF.Min((float)(now - _lastFrame).TotalSeconds, 0.1f), time = (float)now.TotalSeconds;
        _lastFrame = now;
        Motion.Advance(seconds);
        _pose = new Pose(Ship.Structure, Motion.Values);
        _ride = Waves.Ride(Ship, time, WaveStrength);
        Walk(seconds);
        try
        {
            if (_upload) { _renderer.Upload(Ship); _upload = false; }
            var (eye, target, angle) = Camera();
            var stats = _renderer.Render(new View((uint)framebuffer, width, height, eye, target) { Mode = Mode, Placeholders = Placeholders, Section = Aboard ? Section.Whole : Section, Level = Aboard ? 0 : Level, Time = time, Waves = WaveStrength, Controls = Motion.Values, Angle = angle });
            if (now - _lastReport > TimeSpan.FromMilliseconds(200))
            {
                _lastReport = now;
                Hint = Describe();
                Dispatcher.UIThread.Post(() => FrameRendered?.Invoke(stats));
            }
            Dispatcher.UIThread.Post(() => Drawn?.Invoke());
        }
        catch (Exception e) { Report(e); _renderer = null; return; }
        RequestNextFrameRendering();
    }

    private void Report(Exception e) => Dispatcher.UIThread.Post(() => Failed?.Invoke(e.Message));

    // ---------------------------------------------------------------- input

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        Focus();
        _lastPointer = e.GetPosition(this);
        e.Pointer.Capture(this);
        if (e.ClickCount == 2 && !Aboard && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) Look("quarter");
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var p = e.GetCurrentPoint(this);
        var delta = p.Position - _lastPointer;
        _lastPointer = p.Position;
        if (Aboard)
        {
            // The ship follows the pointer. The eye stays where it is.
            if (!p.Properties.IsLeftButtonPressed && !p.Properties.IsRightButtonPressed) return;
            _yaw += (float)delta.X * 0.004f;
            _pitch = Math.Clamp(_pitch + (float)delta.Y * -0.004f, -1.5f, 1.5f);
        }
        else if (p.Properties.IsLeftButtonPressed)
        {
            _yaw -= (float)delta.X * 0.007f;
            _pitch = Math.Clamp(_pitch + (float)delta.Y * 0.007f, -0.3f, 1.55f);
        }
        else if ((p.Properties.IsRightButtonPressed || p.Properties.IsMiddleButtonPressed) && Ship is not null)
        {
            float scale = _distance * 2 * MathF.Tan(View.FieldOfView / 2) / MathF.Max((float)Bounds.Height, 1), reach = Cameras.Frame(Ship).Radius;
            Vector3 ahead = Ahead3(), right = new(MathF.Cos(_yaw), 0, -MathF.Sin(_yaw)), up = Vector3.Cross(right, ahead);
            _target = Vector3.Clamp(_target + (right * (float)-delta.X + up * (float)delta.Y) * scale, new Vector3(-reach), new Vector3(reach, reach * 2, reach));
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) => e.Pointer.Capture(null);

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        if (!Aboard) _distance = Math.Clamp(_distance * MathF.Pow(0.88f, (float)e.Delta.Y), 1.2f, 400);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyModifiers == KeyModifiers.None)
        {
            bool repeated = !_keys.Add(e.Key);
            e.Handled = true;
            switch (e.Key)
            {
                case Key.W or Key.A or Key.S or Key.D or Key.Up or Key.Down or Key.Left or Key.Right: break;
                case Key.E when Aboard: if (!repeated) Use(0); break;
                case Key.F when Aboard: if (!repeated) Use(1); break;
                case Key.Escape when Aboard: Look("quarter"); break;
                default: e.Handled = false; break;
            }
        }
        base.OnKeyDown(e);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        _keys.Remove(e.Key);
        base.OnKeyUp(e);
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        _keys.Clear();
        base.OnLostFocus(e);
    }
}
