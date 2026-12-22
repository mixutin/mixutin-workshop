using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

namespace MixutinWorkshop {
  /// <summary>The black hole of the website, worked out live on the graphics card. The program for it is ui/hole.fx.</summary>
  class HoleEffect : ShaderEffect {
    static DependencyProperty Value<T>(string name, int slot) { return DependencyProperty.Register(name, typeof(T), typeof(HoleEffect), new UIPropertyMetadata(default(T), PixelShaderConstantCallback(slot))); }
    public static readonly DependencyProperty Grain = RegisterPixelShaderSamplerProperty("Grain", typeof(HoleEffect), 0, SamplingMode.Bilinear), Size = Value<Point>("Size", 0), Place = Value<Point3D>("Place", 1), Time = Value<double>("Time", 2), Dim = Value<double>("Dim", 3), Tilt = Value<double>("Tilt", 4), Look = Value<Point>("Look", 5);
    const int Slots = 560; // what fxc says the program needs
    public static bool Works { get { return RenderCapability.Tier >> 16 > 1 && RenderCapability.IsPixelShaderVersionSupported(3, 0) && RenderCapability.MaxPixelShaderInstructionSlots(3, 0) >= Slots; } }
    public HoleEffect() {
      var p = new PixelShader { ShaderRenderMode = ShaderRenderMode.HardwareOnly }; using (var s = typeof(HoleEffect).Assembly.GetManifestResourceStream("hole.ps")) p.SetStreamSource(s); PixelShader = p; SetValue(Grain, new ImageBrush(Noise()));
      foreach (var x in new[] { Grain, Size, Place, Time, Dim, Tilt, Look }) UpdateShaderValue(x);
    }
    /// <summary>64 by 64 random heights with smooth hills between them, repeating at the edges.</summary>
    static BitmapSource Noise() {
      const int cells = 64, px = 512; var r = new Random(5); var h = new double[cells, cells]; for (int y = 0; y < cells; y++) for (int x = 0; x < cells; x++) h[x, y] = r.NextDouble(); var b = new byte[px * px * 4];
      for (int y = 0; y < px; y++) for (int x = 0; x < px; x++) { double u = x / 8.0, v = y / 8.0; int i = (int)u, j = (int)v; u -= i; v -= j; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); int k = (i + 1) % cells, l = (j + 1) % cells; byte n = (byte)(255 * ((h[i, j] * (1 - u) + h[k, j] * u) * (1 - v) + (h[i, l] * (1 - u) + h[k, l] * u) * v)); int o = (y * px + x) * 4; b[o] = b[o + 1] = b[o + 2] = n; b[o + 3] = 255; }
      var s = BitmapSource.Create(px, px, 96, 96, PixelFormats.Bgra32, null, b, px * 4); s.Freeze(); return s;
    }
  }

  /// <summary>The stars and the black hole. One clock turns everything, and it stands still while another window, such as a game, is in front.</summary>
  static class Space {
    /// <summary>Follows "Animation effects" in the Windows settings.</summary>
    public static bool Moving = SystemParameters.ClientAreaAnimation && RenderCapability.Tier > 0;
    static readonly List<Action<double>> parts = new List<Action<double>>(); static TimeSpan last; static double time = 40, clock; static bool on;
    static readonly ScaleTransform drift = new ScaleTransform(1.04, 1.04); static FrameworkElement drifting;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
    public static void Attach(Window w) { Dark(w); w.Activated += (s, e) => Run(true); w.Deactivated += (s, e) => Run(false); parts.Add(t => drift.ScaleX = drift.ScaleY = 1.04 + .04 * Math.Sin(t * .22)); }
    /// <summary>Gives a window a dark title bar. Older Windows 10 versions ignore it.</summary>
    public static void Dark(Window w) { w.SourceInitialized += (s, e) => { int yes = 1; try { DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref yes, 4); } catch (DllNotFoundException) { } }; }
    static void Run(bool go) { go &= Moving; if (go == on) return; on = go; last = TimeSpan.Zero; if (go) CompositionTarget.Rendering += Tick; else CompositionTarget.Rendering -= Tick; }
    static void Tick(object s, EventArgs e) {
      var now = ((RenderingEventArgs)e).RenderingTime; if (last == TimeSpan.Zero) last = now; double d = (now - last).TotalSeconds; if (d < .022) return; // about 40 pictures a second is plenty
      last = now; d = Math.Min(d, .1); time += d; foreach (var p in parts) p(time); Fly(d, d);
    }
    /// <summary>Lets the game's picture breathe slowly. Only the newest picture is kept.</summary>
    public static void Drift(FrameworkElement x) { if (drifting != null) drifting.RenderTransform = null; drifting = x; x.RenderTransformOrigin = new Point(.5, .5); x.RenderTransform = drift; }
    /// <summary>Slides something in once, a little after the one before it.</summary>
    public static void Arrive(UIElement x, int order) {
      if (!Moving) return; var move = new TranslateTransform(); x.RenderTransform = move; x.BeginAnimation(UIElement.OpacityProperty, After(70 * order, 0, 1)); move.BeginAnimation(TranslateTransform.YProperty, After(70 * order, 46, 0));
    }

    /// <summary>Holds the first value until it's this one's turn. BeginTime would show the finished place while waiting.</summary>
    static DoubleAnimationUsingKeyFrames After(int wait, double from, double to) { var a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop }; a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, TimeSpan.Zero)); a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, TimeSpan.FromMilliseconds(wait))); a.KeyFrames.Add(new EasingDoubleKeyFrame(to, TimeSpan.FromMilliseconds(wait + 520), new QuinticEase { EasingMode = EasingMode.EaseOut })); return a; }

    // ---- the live black hole behind the window ----
    static HoleEffect hole; static double[] at = { .73, .33, .62, 1, .1 }; static bool front = true; static UIElement stars; static double scroll, flare, dive; static Point mouse, look; public static bool Working;
    public static bool Live { get { return hole != null; } }
    /// <summary>What fills the back of the window: the live black hole, or stars on a PC that can't draw it.</summary>
    public static UIElement Back(Window w, ScrollViewer page) {
      if (!HoleEffect.Works) return Stars();
      hole = new HoleEffect(); var sky = new Rectangle { Fill = Brushes.Black, Effect = hole }; sky.SizeChanged += (s, e) => { hole.SetValue(HoleEffect.Size, new Point(e.NewSize.Width, e.NewSize.Height)); if (!on) Fly(9, 0); };
      page.ScrollChanged += (s, e) => { scroll = Math.Min(1, e.VerticalOffset / 320); if (!on) Fly(9, 0); }; w.PreviewMouseMove += (s, e) => { var p = e.GetPosition(w); mouse = new Point((p.X / w.ActualWidth - .5) * .2, (p.Y / w.ActualHeight - .5) * -.12); }; w.Activated += (s, e) => dive = 0;
      return new Border { Child = sky, IsHitTestVisible = false, CacheMode = new BitmapCache(.75) };
    }
    /// <summary>On the home page the hole has the stage. Everywhere else it moves aside and dims, so nothing cuts through it.</summary>
    public static void Stage(bool home) { front = home; if (!on) Fly(9, 0); }
    /// <summary>Changes what's behind the window when a setting changes.</summary>
    public static void Choose(Border back, UIElement live, bool wanted) { back.Child = Live && !(wanted && HoleEffect.Works) ? stars ?? (stars = Stars()) : live; }
    public static void Move(bool yes) { Moving = yes; Run(yes); }
    /// <summary>Lifts a card a little while the mouse is on it.</summary>
    public static void Lift(FrameworkElement x) { x.MouseEnter += (s, e) => Rise(x, -5); x.MouseLeave += (s, e) => Rise(x, 0); }
    static void Rise(FrameworkElement x, double y) { if (!Moving) return; var m = x.RenderTransform as TranslateTransform; if (m == null || m.IsFrozen) x.RenderTransform = m = new TranslateTransform(); m.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(y, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); }
    /// <summary>Lights the disk up for a moment.</summary>
    public static void Flare() { if (Moving) flare = 1; }
    /// <summary>Falls into the hole while a game starts, until the window is used again.</summary>
    public static void Dive() { if (Moving) dive = 1; }
    /// <summary>Moves the view on by d seconds. Gas and stars move by their own time, which stands still when animations are off.</summary>
    static void Fly(double d, double gas) {
      if (hole == null) return; double e = scroll * scroll * (3 - 2 * scroll); clock += Working ? gas * 5 : dive > 0 ? gas * 3 : gas; flare = Math.Max(0, flare - d / 1.3);
      double[] to = dive > 0 ? new[] { .62, .5, 5, 1.2, .1 } : front ? new[] { .73 + .1 * e, .33, .62, 1 - .75 * e, .1 + .3 * e } : new[] { .93, .2, .5, .3, .3 }; double k = 1 - Math.Exp(-d / (dive > 0 ? .55 : .16)); for (int i = 0; i < 5; i++) at[i] += (to[i] - at[i]) * k;
      k = 1 - Math.Exp(-d / .5); look = new Point(look.X + (mouse.X - look.X) * k, look.Y + (mouse.Y - look.Y) * k);
      hole.SetValue(HoleEffect.Place, new Point3D(at[0], at[1], at[2])); hole.SetValue(HoleEffect.Dim, at[3] * (1 + .9 * flare)); hole.SetValue(HoleEffect.Tilt, at[4]); hole.SetValue(HoleEffect.Look, look); hole.SetValue(HoleEffect.Time, 40 + clock);
    }
    // ---- light running around the cards. One brush for all, and only the cards on screen hold on to it ----
    static readonly RotateTransform around = new RotateTransform(0, .5, .5); static readonly List<Border> lit = new List<Border>(); static LinearGradientBrush edge;
    public static void Glow(Border x) {
      if (edge == null) { edge = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1), RelativeTransform = around }; foreach (var g in new[] { "#39427A,0", "#39427A,.6", "#FF6A2B,.8", "#FFF1D2,.92", "#39427A,1" }) { var a = g.Split(','); edge.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(a[0]), double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture))); } parts.Add(t => around.Angle = t * 50 % 360); }
      lit.Add(x); x.BorderBrush = edge;
    }
    public static void Unglow() { foreach (var x in lit) x.BorderBrush = null; lit.Clear(); }

    /// <summary>Puts the app's font where Windows can read it, because it can't be read from inside the program.</summary>
    public static string Font(string data) {
      try {
        string dir = System.IO.Path.Combine(data, "fonts"); System.IO.Directory.CreateDirectory(dir);
        foreach (string n in new[] { "Regular", "SemiBold", "ExtraBold" }) using (var s = typeof(Space).Assembly.GetManifestResourceStream(n + ".ttf")) { string f = System.IO.Path.Combine(dir, "Rubik-" + n + ".ttf"); if (System.IO.File.Exists(f) && new System.IO.FileInfo(f).Length == s.Length) continue; using (var o = System.IO.File.Create(f)) s.CopyTo(o); }
        return new Uri(dir + "\\").AbsoluteUri.Replace(",", "%2C") + "#Rubik, Segoe UI";
      } catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException) { return "Segoe UI Variable Text, Segoe UI"; }
    }

    public static UIElement Stars() {
      var g = new Grid { IsHitTestVisible = false, ClipToBounds = true }; var r = new Random(11);
      for (int layer = 0; layer < 2; layer++) {
        const int size = 1700; int far = layer; var v = new DrawingVisual(); using (var c = v.RenderOpen()) for (int i = 0; i < (far == 0 ? 520 : 150); i++) { double light = r.NextDouble(), s = (far == 0 ? .5 : .9) + light * (far == 0 ? .6 : 1.1); var k = light > .7 ? Color.FromRgb(255, 224, 186) : Color.FromRgb(188, 204, 255); k.A = (byte)(60 + 170 * light); c.DrawEllipse(new SolidColorBrush(k), null, new Point(r.Next(size), r.Next(size)), s, s); }
        var turn = new RotateTransform(); double speed = far == 0 ? .35 : .9; parts.Add(t => turn.Angle = t * speed);
        var field = new Canvas { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Width = 0, Height = 0, Margin = new Thickness(124, 0, 0, 170) }; var pic = new Image { Source = Paint(v, size), Width = size * 1.7, Height = size * 1.7, RenderTransformOrigin = new Point(.5, .5), RenderTransform = turn }; Canvas.SetLeft(pic, -size * .85); Canvas.SetTop(pic, -size * .85); field.Children.Add(pic); g.Children.Add(field);
      }
      return g;
    }

    /// <summary>A black hole: the back of the disk, the light bent around the hole, the hole, and the front of the disk.</summary>
    public static FrameworkElement Hole(double width) {
      double r = width / 2, dark = r * .33, flat = .17; var all = new Grid { Width = width, Height = width * .84, IsHitTestVisible = false, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new RotateTransform(-14) };
      var disk = Ring(.4, 3); var halo = Ring(.74, 7);
      all.Children.Add(Half(disk, r, flat, true, 26)); all.Children.Add(Turned(halo, dark * 1.36, 1, 17)); all.Children.Add(new Ellipse { Width = dark * 2.02, Height = dark * 2.02, Fill = new SolidColorBrush(Color.FromRgb(2, 3, 8)), Stroke = new SolidColorBrush(Color.FromRgb(255, 233, 196)), StrokeThickness = Math.Max(.7, width / 260) }); all.Children.Add(Half(disk, r, flat, false, 26));
      return all;
    }
    static UIElement Half(ImageSource s, double r, double flat, bool back, double speed) { var x = Turned(s, r, flat, speed); var box = new Grid { Width = r * 2, Height = r * 2, Clip = new RectangleGeometry(back ? new Rect(0, 0, r * 2, r) : new Rect(0, r, r * 2, r)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -r, 0, -r) }; box.Children.Add(x); return box; }
    static FrameworkElement Turned(ImageSource s, double r, double flat, double speed) {
      var turn = new RotateTransform(40); parts.Add(t => turn.Angle = 40 - t * speed); var shape = new TransformGroup(); shape.Children.Add(turn); shape.Children.Add(new ScaleTransform(1, flat));
      return new Image { Source = s, Width = r * 2, Height = r * 2, RenderTransformOrigin = new Point(.5, .5), RenderTransform = shape, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    }
    /// <summary>Glowing gas drawn as many thin arcs, hottest at the inside.</summary>
    static ImageSource Ring(double inner, int seed) {
      const int size = 520; var rnd = new Random(seed); var v = new DrawingVisual(); var mid = new Point(size / 2, size / 2);
      using (var c = v.RenderOpen()) for (int i = 0; i < 560; i++) {
        double k = Math.Pow(rnd.NextDouble(), 1.35), r = (inner + (1 - inner) * k) * (size / 2 - 3), a = rnd.NextDouble() * 6.283, sweep = .3 + rnd.NextDouble() * 1.9; var col = k < .3 ? Mix(Color.FromRgb(255, 246, 226), Color.FromRgb(255, 184, 77), k / .3) : Mix(Color.FromRgb(255, 170, 66), Color.FromRgb(163, 36, 90), (k - .3) / .7); col.A = (byte)((35 + rnd.Next(150)) * (1 - k * .75));
        var g = new StreamGeometry(); using (var p = g.Open()) { p.BeginFigure(new Point(mid.X + r * Math.Cos(a), mid.Y + r * Math.Sin(a)), false, false); p.ArcTo(new Point(mid.X + r * Math.Cos(a + sweep), mid.Y + r * Math.Sin(a + sweep)), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false); } c.DrawGeometry(null, new Pen(new SolidColorBrush(col), 1 + rnd.NextDouble() * 4), g);
      }
      return Paint(v, size);
    }
    static Color Mix(Color a, Color b, double t) { t = Math.Max(0, Math.Min(1, t)); return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }
    static ImageSource Paint(Visual v, int size) { var b = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b; }
  }
}
