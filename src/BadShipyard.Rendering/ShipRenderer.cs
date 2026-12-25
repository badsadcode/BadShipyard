using System.Numerics;
using BadShipyard.Core;
using Silk.NET.OpenGL;
using CoreImage = BadShipyard.Core.Image;

namespace BadShipyard.Rendering;

public enum ViewMode { Shaded, Wireframe }

/// <summary>Whole, without the port half, or without everything above the deck.</summary>
public enum Section { Whole, Lengthwise, BelowDeck }

public readonly record struct FrameStats(int Triangles, int DrawCalls, int Level);

/// <param name="Level">Fixed level of detail, or -1 to choose by distance.</param>
/// <param name="Controls">For each control a time from 0 to 1; missing ones rest.</param>
/// <param name="Waves">0 is a mirror, 1 a fresh breeze.</param>
public readonly record struct View(uint Framebuffer, int Width, int Height, Vector3 Eye, Vector3 Target)
{
    public const float FieldOfView = 0.75f;
    public float Angle { get; init; } = FieldOfView;
    public ViewMode Mode { get; init; }
    public Section Section { get; init; }
    public int Level { get; init; } = -1;
    public float Time { get; init; }
    public float Waves { get; init; }
    public bool Water { get; init; } = true;
    /// <summary>Shows plain shapes where the game puts its own things.</summary>
    public bool Placeholders { get; init; }
    public IReadOnlyDictionary<string, float>? Controls { get; init; }

    public Matrix4x4 Projection => Matrix4x4.CreatePerspectiveFieldOfView(Angle, Width / (float)Math.Max(1, Height), Math.Clamp(Vector3.Distance(Eye, Target) * 0.02f, 0.05f, 0.5f), 1500);
    public Matrix4x4 Camera => Matrix4x4.CreateLookAt(Eye, Target, Vector3.UnitY);
}

/// <summary>Draws one ship on water with a shadow map and 4x MSAA. Works on GL 3.3 and GLES 3.0.</summary>
public sealed unsafe class ShipRenderer : IDisposable
{
    private const int Samples = 4, ShadowSize = 4096;
    private static readonly Vector3 Sun = Vector3.Normalize(new Vector3(0.62f, 0.66f, 0.30f));

    private sealed record GpuMesh(uint Vao, uint LineVao, uint[] Buffers, int Count);

    private readonly GL _gl;
    private readonly bool _es;
    private readonly uint _object, _depth, _sky, _water, _sand, _emptyVao, _shadowMap, _shadowTarget, _atlas, _normal, _waterVao, _waterVertices, _waterIndices;
    private readonly int _waterCount;
    private readonly List<GpuMesh> _all = [];
    private readonly Dictionary<(uint, string), int> _locations = [];
    private Dictionary<string, GpuMesh>[] _levels = [];
    private Dictionary<string, GpuMesh> _placeholders = [];
    private Ship? _ship;
    private Vector3 _centre;
    private float _radius;
    private uint _cut, _msaa, _msaaColor, _msaaDepth;
    private (int Width, int Height) _size;

    public ShipRenderer(Func<string, nint> getProcAddress, bool es)
    {
        _gl = GL.GetApi(getProcAddress);
        _es = es;
        string header = es ? "#version 300 es\nprecision highp float;\nprecision highp int;\n" : "#version 330 core\n";
        _object = Program(header, Shaders.ObjectVertex, Shaders.ObjectFragment);
        _depth = Program(header, Shaders.ObjectVertex, Shaders.DepthFragment);
        _sky = Program(header, Shaders.SkyVertex, Shaders.SkyFragment);
        _water = Program(header, Shaders.WaterVertex, Shaders.WaterFragment);
        _sand = Program(header, Shaders.SandVertex, Shaders.SandFragment);
        _emptyVao = _gl.GenVertexArray();
        _atlas = Texture(Atlas.Color, true);
        _normal = Texture(Atlas.Normal, false);

        _shadowMap = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _shadowMap);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.DepthComponent24, ShadowSize, ShadowSize, 0, PixelFormat.DepthComponent, PixelType.UnsignedInt, null);
        foreach (var (name, value) in new[] { (TextureParameterName.TextureMinFilter, GLEnum.Linear), (TextureParameterName.TextureMagFilter, GLEnum.Linear), (TextureParameterName.TextureWrapS, GLEnum.ClampToEdge), (TextureParameterName.TextureWrapT, GLEnum.ClampToEdge),
            (TextureParameterName.TextureCompareMode, GLEnum.CompareRefToTexture), (TextureParameterName.TextureCompareFunc, GLEnum.Lequal) }) Parameter(name, (int)value);
        _shadowTarget = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _shadowTarget);
        _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, TextureTarget.Texture2D, _shadowMap, 0);
        var none = GLEnum.None;
        _gl.DrawBuffers(1, &none);
        _gl.ReadBuffer(ReadBufferMode.None);
        CheckTarget();

        // Rings of water that get wider with the distance.
        const int around = 160, rings = 120;
        var points = new List<Vector2> { Vector2.Zero };
        var indices = new List<int>();
        for (int r = 1; r <= rings; r++)
            for (int a = 0; a < around; a++)
            {
                float radius = 0.28f * r + 0.6f * (MathF.Exp(r * 0.0625f) - 1), angle = MathF.Tau * a / around;
                points.Add(new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius);
                int here = 1 + (r - 1) * around + a, next = 1 + (r - 1) * around + (a + 1) % around;
                if (r == 1) indices.AddRange([0, next, here]); else indices.AddRange([here - around, next - around, next, here - around, next, here]);
            }
        _waterCount = indices.Count;
        _waterVertices = Buffer<Vector2>(BufferTargetARB.ArrayBuffer, [.. points]);
        _waterIndices = Buffer<int>(BufferTargetARB.ArrayBuffer, [.. indices]);
        _waterVao = _gl.GenVertexArray();
        _gl.BindVertexArray(_waterVao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _waterVertices);
        _gl.EnableVertexAttribArray(0);
        _gl.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 8, (void*)0);
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _waterIndices);
        _gl.BindVertexArray(0);
    }

    public void Upload(Ship ship)
    {
        Release();
        _ship = ship;
        (_centre, _radius) = Cameras.Frame(ship);
        _levels = [.. ship.Lods.Select(l => l.Meshes.ToDictionary(m => m.Key, m => Create(m.Value)))];
        _placeholders = Placeholders.For(ship).ToDictionary(m => m.Key, m => Create(m.Value));
        var w = ship.Water;
        float[] table = [.. w.CutOut.SelectMany(r => r)];
        _cut = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _cut);
        fixed (float* p = table) _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.R16f, (uint)w.CutOut[0].Length, (uint)w.CutOut.Length, 0, PixelFormat.Red, PixelType.Float, p);
        foreach (var name in new[] { TextureParameterName.TextureMinFilter, TextureParameterName.TextureMagFilter }) Parameter(name, (int)GLEnum.Linear);
        foreach (var name in new[] { TextureParameterName.TextureWrapS, TextureParameterName.TextureWrapT }) Parameter(name, (int)GLEnum.ClampToEdge);
    }

    public static int LevelFor(Ship ship, float distance) { int level = 0; while (level < ship.Lods.Count - 1 && distance > ship.Lods[level].Distance) level++; return level; }

    public FrameStats Render(View v)
    {
        if (_ship is not { } ship) return default;
        EnsureTarget(v.Width, v.Height);
        var projection = v.Camera * v.Projection;
        var ride = Waves.Ride(ship, v.Time, v.Waves);
        var pose = new Pose(ship.Structure, v.Controls);
        int level = v.Level >= 0 ? Math.Min(v.Level, ship.Lods.Count - 1) : LevelFor(ship, Vector3.Distance(v.Eye, _centre));
        var design = ship.Design;
        Vector4 clipA = new(0, 0, 0, 1), clipB = clipA;
        if (v.Section == Section.Lengthwise) clipA = new(-1, 0, 0, 0.004f);
        if (v.Section == Section.BelowDeck) clipA = new(0, -1, 0, design.Cabin is { } cut ? MathF.Min(design.DeckY(cut.Aft), design.DeckY(cut.Front)) - 0.12f : design.Tall is { } tall ? Enumerable.Range(0, 9).Min(i => design.DeckY(Geo.Lerp(tall.GunRoom.Z0, tall.GunRoom.Z1, i / 8f))) - 0.12f : design.Decks[0].Height(0) + 0.3f);

        Reset();
        var focus = _centre;
        float reach = _radius * 1.05f;
        var light = Matrix4x4.CreateLookAt(focus + Sun * reach * 3, focus, Vector3.UnitY) * Matrix4x4.CreateOrthographic(reach * 2, reach * 2, 0.1f, reach * 6);
        // GL wants depth from -1 to 1, System.Numerics gives 0 to 1. That only costs precision, and the shader accounts for it.
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _shadowTarget);
        _gl.Viewport(0, 0, ShadowSize, ShadowSize);
        _gl.Clear(ClearBufferMask.DepthBufferBit);
        if (v.Mode == ViewMode.Shaded)
        {
            _gl.Enable(EnableCap.PolygonOffsetFill);
            _gl.PolygonOffset(1.6f, 3);
            _gl.Disable(EnableCap.CullFace);
            Use(_depth, light);
            Draw(_depth, false);
            _gl.Disable(EnableCap.PolygonOffsetFill);
            _gl.Enable(EnableCap.CullFace);
        }

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _msaa);
        _gl.Viewport(0, 0, (uint)v.Width, (uint)v.Height);
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        if (v.Mode == ViewMode.Shaded)
        {
            _gl.Disable(EnableCap.DepthTest);
            _gl.UseProgram(_sky);
            Matrix4x4.Invert(projection, out var inverse);
            Set(_sky, "uInverse", inverse); Set(_sky, "uEye", v.Eye); Set(_sky, "uSun", Sun);
            _gl.BindVertexArray(_emptyVao);
            _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
            _gl.Enable(EnableCap.DepthTest);
        }

        Bind(0, _atlas); Bind(1, _normal); Bind(2, _shadowMap); Bind(3, _cut);
        Use(_object, projection);
        Lighting(_object);
        Set(_object, "uTexture", 0); Set(_object, "uNormal", 1);
        Set(_object, "uMode", v.Mode == ViewMode.Wireframe ? 1 : 0);
        Set(_object, "uPlain", design.R.Look == Look.LowPoly ? 1 : 0);
        Vector3 roomMin = new(1), roomMax = new(-1), lamp = Vector3.Zero;
        if (!design.IsWreck && design.Rooms.ToList() is { Count: > 0 } rooms)
        {
            // Only one room is lit by its lamp: the one the viewer is in, or else the first.
            var eye = Vector3.Transform(v.Eye, Matrix4x4.Invert(ride, out var back) ? back : Matrix4x4.Identity);
            var room = rooms.LastOrDefault(r => Vector3.Clamp(eye, r.Min, r.Max) == eye, rooms[0]);
            (roomMin, roomMax) = (room.Min, room.Max);
            if (ship.Structure.Parts.FirstOrDefault(p => p.Type == "lantern" && Vector3.Clamp(p.Position, roomMin, roomMax) == p.Position) is { } lantern) lamp = lantern.Position - new Vector3(0.1f, 0.2f, 0);
        }
        Set(_object, "uRoomMin", roomMin); Set(_object, "uRoomMax", roomMax); Set(_object, "uLamp", lamp);
        // A large room has several lamps; one that reaches further stands for them.
        Set(_object, "uFade", 0.7f * MathF.Min(1, 100 / MathF.Pow(MathF.Max(1, roomMax.Z - roomMin.Z), 2)));
        var stats = Draw(_object, true);

        if (v is { Water: true, Mode: ViewMode.Shaded } && design.IsWreck)
        {
            Use(_sand, projection);
            Lighting(_sand);
            _gl.Uniform2(At(_sand, "uCentre"), _centre.X, _centre.Z);
            Set(_sand, "uReach", _radius);
            _gl.Disable(EnableCap.CullFace);
            _gl.BindVertexArray(_waterVao);
            _gl.DrawElements(PrimitiveType.Triangles, (uint)_waterCount, DrawElementsType.UnsignedInt, null);
        }
        else if (v is { Water: true, Mode: ViewMode.Shaded })
        {
            Use(_water, projection);
            Lighting(_water);
            for (int i = 0; i < 4; i++) _gl.Uniform4(At(_water, $"uWaves[{i}]"), Waves.Trains[i]);
            Set(_water, "uTime", v.Time); Set(_water, "uStrength", v.Waves); Set(_water, "uChop", 0.35f + v.Waves);
            _gl.Uniform2(At(_water, "uCentre"), _centre.X, _centre.Z);
            Matrix4x4.Invert(ride, out var toShip);
            _gl.Uniform4(At(_water, "uClipA"), v.Section == Section.Lengthwise ? clipA : new Vector4(0, 0, 0, 1));
            Set(_water, "uToShip", toShip); Set(_water, "uCut", 3);
            var w = ship.Water;
            _gl.Uniform4(At(_water, "uCutRange"), w.CutOutAft, w.CutOutFore, w.CutOutHeights[0], w.CutOutHeights[^1]);
            _gl.Enable(EnableCap.Blend);
            _gl.BlendFuncSeparate(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);
            _gl.Disable(EnableCap.CullFace);
            _gl.BindVertexArray(_waterVao);
            _gl.DrawElements(PrimitiveType.Triangles, (uint)_waterCount, DrawElementsType.UnsignedInt, null);
            _gl.Disable(EnableCap.Blend);
        }

        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _msaa);
        _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, v.Framebuffer);
        if (_es) _gl.Disable(EnableCap.Dither);
        _gl.BlitFramebuffer(0, 0, v.Width, v.Height, 0, 0, v.Width, v.Height, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, v.Framebuffer);
        _gl.BindVertexArray(0);
        _gl.UseProgram(0);
        var error = _gl.GetError();
        if (error != GLEnum.NoError) throw new InvalidOperationException($"OpenGL error {error} while drawing.");
        return stats with { Level = level };

        void Use(uint program, Matrix4x4 viewProjection)
        {
            _gl.UseProgram(program);
            Set(program, "uViewProjection", viewProjection);
            if (program == _water || program == _sand) return;
            Set(program, "uShip", ride);
            _gl.Uniform4(At(program, "uClipA"), clipA);
            _gl.Uniform4(At(program, "uClipB"), clipB);
        }

        void Lighting(uint program)
        {
            Set(program, "uLight", light); Set(program, "uSun", Sun); Set(program, "uEye", v.Eye); Set(program, "uTexel", reach * 2 / ShadowSize); Set(program, "uShadow", 2);
        }

        FrameStats Draw(uint program, bool color)
        {
            int triangles = 0, calls = 0;
            bool wire = v.Mode == ViewMode.Wireframe;
            foreach (var part in ship.Structure.Parts)
            {
                if (!_levels[level].TryGetValue(part.Id, out var mesh)) continue;
                bool cloth = part.Surface == Surface.Cloth;
                Set(program, "uPart", pose[part.Id]);
                Set(program, "uFill", pose.Fill(part.Id));
                if (color)
                {
                    Set(program, "uCloth", cloth ? 1 : 0);
                    Set(program, "uTint", wire ? part.Id == "hull" ? new Vector3(0.62f, 0.72f, 0.78f) : new Vector3(0.95f, 0.70f, 0.32f) : Vector3.One);
                    // A cut ship shows the backs of its faces.
                    if (cloth || v.Section != Section.Whole) _gl.Disable(EnableCap.CullFace); else _gl.Enable(EnableCap.CullFace);
                }
                _gl.BindVertexArray(wire ? mesh.LineVao : mesh.Vao);
                _gl.DrawElements(wire ? PrimitiveType.Lines : PrimitiveType.Triangles, (uint)(wire ? mesh.Count * 2 : mesh.Count), DrawElementsType.UnsignedInt, null);
                triangles += mesh.Count / 3;
                calls++;
            }
            // Not part of the ship, so they do not count.
            foreach (var (id, mesh) in v.Placeholders && level < 2 ? _placeholders : [])
            {
                Set(program, "uPart", pose[id]);
                Set(program, "uFill", 1f);
                if (color) { Set(program, "uCloth", 0); Set(program, "uTint", wire ? new Vector3(0.36f, 0.72f, 0.95f) : Vector3.One); }
                _gl.BindVertexArray(wire ? mesh.LineVao : mesh.Vao);
                _gl.DrawElements(wire ? PrimitiveType.Lines : PrimitiveType.Triangles, (uint)(wire ? mesh.Count * 2 : mesh.Count), DrawElementsType.UnsignedInt, null);
            }
            _gl.Enable(EnableCap.CullFace);
            return new FrameStats(triangles, calls, 0);
        }
    }

    // Avalonia shares its context, so nothing about the state can be taken for granted.
    private void Reset()
    {
        foreach (var cap in new[] { EnableCap.ScissorTest, EnableCap.StencilTest, EnableCap.Blend }) _gl.Disable(cap);
        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Lequal);
        _gl.DepthMask(true);
        _gl.ColorMask(true, true, true, true);
        _gl.Enable(EnableCap.CullFace);
        _gl.CullFace(TriangleFace.Back);
        _gl.FrontFace(FrontFaceDirection.Ccw);
        _gl.ClearColor(0.075f, 0.095f, 0.11f, 1);
        for (uint unit = 0; unit < 4; unit++) _gl.BindSampler(unit, 0);
    }

    // ---------------------------------------------------------------- resources

    private GpuMesh Create(MeshData mesh)
    {
        var lines = new int[mesh.Indices.Length * 2];
        for (int i = 0, o = 0; i < mesh.Indices.Length; i += 3)
            for (int e = 0; e < 3; e++) { lines[o++] = mesh.Indices[i + e]; lines[o++] = mesh.Indices[i + (e + 1) % 3]; }
        uint vertices = Buffer(BufferTargetARB.ArrayBuffer, mesh.Vertices), indices = Buffer(BufferTargetARB.ArrayBuffer, mesh.Indices), lineIndices = Buffer(BufferTargetARB.ArrayBuffer, lines);
        uint morph = mesh.Morph is { } m ? Buffer(BufferTargetARB.ArrayBuffer, m) : 0;
        var gpu = new GpuMesh(Vao(vertices, indices, morph), Vao(vertices, lineIndices, morph), morph == 0 ? [vertices, indices, lineIndices] : [vertices, indices, lineIndices, morph], mesh.Indices.Length);
        _all.Add(gpu);
        return gpu;
    }

    private uint Vao(uint vertices, uint indices, uint morph)
    {
        uint vao = _gl.GenVertexArray();
        _gl.BindVertexArray(vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, vertices);
        uint stride = (uint)sizeof(Vertex);
        for (uint i = 0; i < 4; i++) _gl.EnableVertexAttribArray(i);
        _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, (void*)0);
        _gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, (void*)12);
        _gl.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride, (void*)24);
        _gl.VertexAttribPointer(3, 4, VertexAttribPointerType.UnsignedByte, true, stride, (void*)32);
        if (morph != 0)
        {
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, morph);
            for (uint i = 0; i < 2; i++) { _gl.EnableVertexAttribArray(4 + i); _gl.VertexAttribPointer(4 + i, 3, VertexAttribPointerType.Float, false, 24, (void*)(i * 12)); }
        }
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, indices);
        _gl.BindVertexArray(0);
        return vao;
    }

    private uint Buffer<T>(BufferTargetARB target, T[] data) where T : unmanaged
    {
        _gl.BindVertexArray(0);
        uint buffer = _gl.GenBuffer();
        _gl.BindBuffer(target, buffer);
        fixed (T* p = data) _gl.BufferData(target, (nuint)(data.Length * sizeof(T)), p, BufferUsageARB.StaticDraw);
        return buffer;
    }

    private uint Texture(CoreImage image, bool color)
    {
        uint texture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, texture);
        fixed (byte* p = image.Pixels) _gl.TexImage2D(TextureTarget.Texture2D, 0, color ? InternalFormat.Srgb8Alpha8 : InternalFormat.Rgba8, (uint)image.Width, (uint)image.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, p);
        _gl.GenerateMipmap(TextureTarget.Texture2D);
        Parameter(TextureParameterName.TextureMinFilter, (int)GLEnum.LinearMipmapLinear);
        Parameter(TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
        Parameter(TextureParameterName.TextureWrapS, (int)GLEnum.Repeat);
        Parameter(TextureParameterName.TextureWrapT, (int)GLEnum.Repeat);
        _gl.TexParameter(TextureTarget.Texture2D, (TextureParameterName)0x84FE, 8f); // anisotropy: decks are seen at flat angles
        _gl.GetError(); // not every GLES driver knows it
        return texture;
    }

    private void Bind(int unit, uint texture) { _gl.ActiveTexture(TextureUnit.Texture0 + unit); _gl.BindTexture(TextureTarget.Texture2D, texture); }
    private void Parameter(TextureParameterName name, int value) => _gl.TexParameter(TextureTarget.Texture2D, name, value);

    private void EnsureTarget(int width, int height)
    {
        if (_size == (width, height)) return;
        ReleaseTarget();
        _size = (width, height);
        _msaaColor = Storage(InternalFormat.Rgba8);
        _msaaDepth = Storage(InternalFormat.DepthComponent24);
        _msaa = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _msaa);
        _gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, RenderbufferTarget.Renderbuffer, _msaaColor);
        _gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, _msaaDepth);
        CheckTarget();

        uint Storage(InternalFormat format)
        {
            uint buffer = _gl.GenRenderbuffer();
            _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, buffer);
            _gl.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, Samples, format, (uint)width, (uint)height);
            return buffer;
        }
    }

    private void CheckTarget()
    {
        var status = _gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != GLEnum.FramebufferComplete) throw new InvalidOperationException($"Framebuffer incomplete: {status}");
    }

    private uint Program(string header, string vertex, string fragment)
    {
        uint program = _gl.CreateProgram();
        foreach (var (type, source) in new[] { (ShaderType.VertexShader, vertex), (ShaderType.FragmentShader, fragment) })
        {
            uint shader = _gl.CreateShader(type);
            _gl.ShaderSource(shader, header + source);
            _gl.CompileShader(shader);
            if (_gl.GetShader(shader, ShaderParameterName.CompileStatus) == 0) throw new InvalidOperationException($"{type}: {_gl.GetShaderInfoLog(shader)}");
            _gl.AttachShader(program, shader);
            _gl.DeleteShader(shader);
        }
        _gl.LinkProgram(program);
        if (_gl.GetProgram(program, ProgramPropertyARB.LinkStatus) == 0) throw new InvalidOperationException(_gl.GetProgramInfoLog(program));
        return program;
    }

    private int At(uint program, string name) => _locations.TryGetValue((program, name), out int at) ? at : _locations[(program, name)] = _gl.GetUniformLocation(program, name);
    private void Set(uint program, string name, Matrix4x4 value) => _gl.UniformMatrix4(At(program, name), 1, false, (float*)&value);
    private void Set(uint program, string name, Vector3 value) => _gl.Uniform3(At(program, name), value.X, value.Y, value.Z);
    private void Set(uint program, string name, float value) => _gl.Uniform1(At(program, name), value);
    private void Set(uint program, string name, int value) => _gl.Uniform1(At(program, name), value);

    private void Release()
    {
        foreach (var m in _all)
        {
            _gl.DeleteVertexArray(m.Vao); _gl.DeleteVertexArray(m.LineVao);
            foreach (uint buffer in m.Buffers) _gl.DeleteBuffer(buffer);
        }
        _all.Clear();
        if (_cut != 0) _gl.DeleteTexture(_cut);
        _cut = 0;
        _ship = null;
    }

    private void ReleaseTarget()
    {
        if (_msaa == 0) return;
        _gl.DeleteFramebuffer(_msaa);
        _gl.DeleteRenderbuffer(_msaaColor); _gl.DeleteRenderbuffer(_msaaDepth);
        _msaa = 0;
        _size = default;
    }

    public void Dispose()
    {
        Release();
        ReleaseTarget();
        _gl.DeleteFramebuffer(_shadowTarget);
        foreach (uint texture in new[] { _shadowMap, _atlas, _normal }) _gl.DeleteTexture(texture);
        foreach (uint program in new[] { _object, _depth, _sky, _water, _sand }) _gl.DeleteProgram(program);
        _gl.DeleteVertexArray(_emptyVao); _gl.DeleteVertexArray(_waterVao);
        _gl.DeleteBuffer(_waterVertices); _gl.DeleteBuffer(_waterIndices);
        _gl.Dispose();
    }
}
