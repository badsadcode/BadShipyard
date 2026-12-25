using System.Numerics;
using BadShipyard.Core;
using BadShipyard.Rendering;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using CoreImage = BadShipyard.Core.Image;

namespace BadShipyard.Cli;

/// <summary>Renders pictures through a hidden window, with the same renderer the app uses.</summary>
internal sealed unsafe class Snapshot : IDisposable
{
    private readonly IWindow _window;
    private readonly GL _gl;
    private readonly ShipRenderer _renderer;

    public Snapshot()
    {
        _window = Window.Create(WindowOptions.Default with { IsVisible = false, Size = new Vector2D<int>(64, 64), API = new GraphicsAPI(ContextAPI.OpenGL, new APIVersion(3, 3)) });
        _window.Initialize();
        _gl = _window.CreateOpenGL();
        _renderer = new ShipRenderer(name => _window.GLContext!.TryGetProcAddress(name, out nint address) ? address : 0, false);
    }

    public void Show(Ship ship) => _renderer.Upload(ship);

    /// <param name="view">Its framebuffer is ignored.</param>
    public (CoreImage Picture, FrameStats Stats) Take(View view)
    {
        int width = view.Width, height = view.Height;
        uint color = _gl.GenRenderbuffer(), frame = _gl.GenFramebuffer();
        _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, color);
        _gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, InternalFormat.Rgba8, (uint)width, (uint)height);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, frame);
        _gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, RenderbufferTarget.Renderbuffer, color);
        var stats = _renderer.Render(view with { Framebuffer = frame });
        var raw = new byte[width * height * 4];
        fixed (byte* p = raw) _gl.ReadPixels(0, 0, (uint)width, (uint)height, PixelFormat.Rgba, PixelType.UnsignedByte, p);
        _gl.DeleteFramebuffer(frame);
        _gl.DeleteRenderbuffer(color);
        var image = new CoreImage(width, height);
        for (int y = 0; y < height; y++) Array.Copy(raw, (height - 1 - y) * width * 4, image.Pixels, y * width * 4, width * 4);
        return (image, stats);
    }

    public void Dispose()
    {
        _renderer.Dispose();
        _window.Dispose();
    }
}
