using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Vk.Core;
using Vk.Core.Edit;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Skeda "3D" e dritares: shufrat e elementit (kolona në gjithë lartësinë, muri) me betonin gjysmë të tejdukshëm.
/// E majta rrotullon, rrota zmadhon, e djathta / e mesit lëviz, klikimi dyfish kalon nga kati i hapur te gjithë elementi dhe anasjelltas.
/// </summary>
public sealed class Rebar3DView : Border
{
    readonly Viewport3D _vp = new() { ClipToBounds = true };
    readonly PerspectiveCamera _cam = new() { FieldOfView = 40, NearPlaneDistance = 0.05, FarPlaneDistance = 2000 };
    readonly ModelVisual3D _content = new();
    /// <summary>Copat e modelit për klikimin: rrjeta → (kulmi i parë, elementi), në rritje. Null = 3D pa zgjedhje.</summary>
    public IReadOnlyDictionary<MeshGeometry3D, List<(int First, string Id)>>? Parts { get; set; }
    /// <summary>Klikim pa lëvizje mbi një element (id, ose null në bosh); true = butoni i djathtë.</summary>
    public event Action<string?, bool>? Picked;
    public string EmptyText { get => _empty.Text; set => _empty.Text = value; }
    bool _movedNow;

    readonly TextBlock _empty = new() { Text = "3D: zgjidh një element me armim.", Foreground = Brushes.DimGray, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    Point3D _target;
    bool _whole;         // gjithë elementi, jo vetëm kati i hapur në panel
    bool _auto = true;   // pamja e plotë: ndjek madhësinë e dritares derisa përdoruesi ta lëvizë
    double _dist = 10, _yaw = -35, _pitch = 22;
    Point _last;
    bool _rot, _pan;

    public Rebar3DView()
    {
        Background = new LinearGradientBrush(Color.FromRgb(236, 238, 240), Color.FromRgb(214, 218, 222), 90);
        _vp.Camera = _cam;
        var lights = new Model3DGroup();
        lights.Children.Add(new AmbientLight(Color.FromRgb(120, 120, 120)));
        lights.Children.Add(new DirectionalLight(Colors.White, new Vector3D(-0.5, -0.8, -0.6)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(140, 140, 140), new Vector3D(0.6, 0.4, 0.3)));
        _vp.Children.Add(new ModelVisual3D { Content = lights });
        _vp.Children.Add(_content);
        var g = new Grid();
        g.Children.Add(_vp);
        g.Children.Add(_empty);
        Child = g;
        MouseDown += (_, e) =>
        {
            Focus();
            _last = e.GetPosition(this); _movedNow = false;
            if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2) { _whole = _auto && !_whole; Fit(); return; }
            _rot = e.ChangedButton == MouseButton.Left;
            _pan = e.ChangedButton is MouseButton.Right or MouseButton.Middle;
            CaptureMouse();
        };
        MouseUp += (_, e) =>
        {
            bool click = !_movedNow && (_rot || _pan);
            _rot = _pan = false; ReleaseMouseCapture();
            if (click && Parts is not null && (e.ChangedButton == MouseButton.Left || e.ChangedButton == MouseButton.Right)) Picked?.Invoke(IdAt(e.GetPosition(_vp)), e.ChangedButton == MouseButton.Right);
        };
        MouseMove += (_, e) =>
        {
            if (!_rot && !_pan) return;
            var p = e.GetPosition(this);
            var d = p - _last; _last = p;
            if (d.LengthSquared < 0.5) return;   // kapja e mausit jep një lëvizje zero: klikimi dyfish do ta humbte pamjen
            _auto = false; _movedNow = true;
            if (_rot) { _yaw -= d.X * 0.4; _pitch = Math.Clamp(_pitch + d.Y * 0.4, -85, 85); }
            else
            {
                var (right, up, _) = Basis();
                double k = _dist * 0.0018;
                _target += right * (-d.X * k) + up * (d.Y * k);
            }
            Update();
        };
        SizeChanged += (_, _) => { if (_auto) Fit(); };
        MouseWheel += (_, e) => { _auto = false; _dist = Math.Clamp(_dist * (e.Delta > 0 ? 0.85 : 1.18), 0.3, 500); Update(); };
        Focusable = true;
    }

    /// <summary>Elementi i parë nën pikë (vijat e brinjëve kalohen).</summary>
    string? IdAt(Point p)
    {
        string? id = null;
        VisualTreeHelper.HitTest(_vp, null, r =>
        {
            if (r is not RayMeshGeometry3DHitTestResult { MeshHit: { } m } h || Parts is null || !Parts.TryGetValue(m, out var parts) || parts.Count == 0) return HitTestResultBehavior.Continue;
            int lo = 0, hi = parts.Count - 1;
            while (lo < hi) { int k = (lo + hi + 1) / 2; if (parts[k].First <= h.VertexIndex1) lo = k; else hi = k - 1; }
            id = parts[lo].Id;
            return HitTestResultBehavior.Stop;
        }, new PointHitTestParameters(p));
        return id;
    }

    Box3D _bounds = Box3D.Empty, _focus = Box3D.Empty;

    /// <summary>Vendos modelin (i ndërtuar në sfond me <see cref="Build"/>); null = bosh.</summary>
    public void Show(Model3DGroup? model, Rect3D bounds, Rect3D focus)
    {
        _content.Content = model;
        _empty.Visibility = model is null ? Visibility.Visible : Visibility.Collapsed;
        bool other = !focus.Equals(_focus.Rect);   // kat ose element tjetër: pamja shkon te ai
        _bounds = new Box3D(bounds);
        _focus = new Box3D(focus);
        if (other || _auto) Fit(); else Update();
    }

    /// <summary>Butonat − dhe + të shiritit sipër.</summary>
    public void Zoom(double k) { _auto = false; _dist = Math.Clamp(_dist / k, 0.3, 500); Update(); }

    public void Fit()
    {
        if (_bounds.IsEmpty) return;
        var r = _whole || _focus.IsEmpty ? _bounds.Rect : _focus.Rect;
        _target = new Point3D(r.X + r.SizeX / 2, r.Y + r.SizeY / 2, r.Z + r.SizeZ / 2);
        // hapi i kamerës është horizontal: në një dritare të gjerë lartësia ka kënd më të vogël, ndaj llogariten të 8 qoshet
        var (right, up, dir) = Basis();
        double tanH = Math.Tan(_cam.FieldOfView * Math.PI / 360), aspect = ActualHeight > 1 ? ActualWidth / ActualHeight : 1.5;
        double d = 0;
        for (int i = 0; i < 8; i++)
        {
            var c = new Vector3D((i & 1) == 0 ? -r.SizeX / 2 : r.SizeX / 2, (i & 2) == 0 ? -r.SizeY / 2 : r.SizeY / 2, (i & 4) == 0 ? -r.SizeZ / 2 : r.SizeZ / 2);
            double x = Math.Abs(Vector3D.DotProduct(c, right)), y = Math.Abs(Vector3D.DotProduct(c, up)), z = Vector3D.DotProduct(c, dir);
            d = Math.Max(d, z + Math.Max(x / tanH, y * aspect / tanH));
        }
        _dist = Math.Max(1.5, d * 1.06);
        _auto = true;
        Update();
    }

    (Vector3D Right, Vector3D Up, Vector3D Dir) Basis()
    {
        double y = _yaw * Math.PI / 180, p = _pitch * Math.PI / 180;
        var dir = new Vector3D(Math.Cos(p) * Math.Cos(y), Math.Cos(p) * Math.Sin(y), Math.Sin(p));   // nga target te kamera
        var right = Vector3D.CrossProduct(new Vector3D(0, 0, 1), dir); right.Normalize();
        var up = Vector3D.CrossProduct(dir, right); up.Normalize();
        return (right, up, dir);
    }

    void Update()
    {
        var (_, up, dir) = Basis();
        _cam.Position = _target + dir * _dist;
        _cam.LookDirection = -dir * _dist;
        _cam.UpDirection = up;
    }

    readonly struct Box3D
    {
        public readonly Rect3D Rect;
        public Box3D(Rect3D r) => Rect = r;
        public bool IsEmpty => Rect.IsEmpty || Rect.SizeZ <= 0 && Rect.SizeX <= 0;
        public static Box3D Empty => new(Rect3D.Empty);
    }

    // ================================================================= ndërtimi (në sfond)

    /// <summary>
    /// Ndërton modelin nga shufrat (m, me qendër te elementi): një rrjetë për shufrat gjatësore, një për stafat, një për
    /// betonin. Thirret në sfond; gjithçka ngrihet (Freeze) që të përdoret në dritare.
    /// </summary>
    public static (Model3DGroup? Model, Rect3D Bounds, Rect3D Focus) Build(List<Components.Bar3D> bars, List<Components.Concrete3D> conc)
    {
        if (bars.Count == 0 && conc.Count == 0) return (null, Rect3D.Empty, Rect3D.Empty);
        // qendra në plan dhe baza e elementit
        double cx = 0, cy = 0; int n = 0;
        foreach (var c in conc) foreach (var q in c.Outline) { cx += q.X; cy += q.Y; n++; }
        if (n == 0) foreach (var b in bars) { cx += b.A.X; cy += b.A.Y; n++; }
        cx /= Math.Max(n, 1); cy /= Math.Max(n, 1);
        double z0 = conc.Count > 0 ? conc.Min(c => c.Z0) : bars.Min(b => Math.Min(b.A.Z, b.B.Z));
        Point3D P(double x, double y, double z) => new((x - cx) / 1000, (y - cy) / 1000, (z - z0) / 1000);

        var longM = new MeshGeometry3D();
        var stirM = new MeshGeometry3D();
        foreach (var b in bars)
            Tube(b.Stirrup ? stirM : longM, P(b.A.X, b.A.Y, b.A.Z), P(b.B.X, b.B.Y, b.B.Z), Math.Max(b.Dia, 6) / 1000);
        var concM = new MeshGeometry3D();
        foreach (var c in conc) Prism(concM, c.Outline.Select(q => P(q.X, q.Y, 0)).ToList(), (c.Z0 - z0) / 1000, (c.Z1 - z0) / 1000);

        var g = new Model3DGroup();
        Material Mat(Color col, double op = 1)
        {
            var mg = new MaterialGroup();
            var br = new SolidColorBrush(col) { Opacity = op }; br.Freeze();
            mg.Children.Add(new DiffuseMaterial(br));
            if (op >= 1) { var sb = new SolidColorBrush(Color.FromRgb(90, 90, 90)); sb.Freeze(); mg.Children.Add(new SpecularMaterial(sb, 25)); }
            mg.Freeze();
            return mg;
        }
        foreach (var m in new[] { longM, stirM, concM }) m.Freeze();
        if (longM.Positions.Count > 0) g.Children.Add(new GeometryModel3D(longM, Mat(Color.FromRgb(200, 30, 30))));
        if (stirM.Positions.Count > 0) g.Children.Add(new GeometryModel3D(stirM, Mat(Color.FromRgb(150, 20, 20))));
        if (concM.Positions.Count > 0)
        {
            var mat = Mat(Color.FromRgb(170, 170, 170), 0.22);
            g.Children.Add(new GeometryModel3D(concM, mat) { BackMaterial = mat });
        }
        g.Freeze();
        // kati i hapur në panel: kolona 7 kate e gjithë në një pamje del sa një fije
        var gb = g.Bounds;
        var here = conc.Where(c => c.Here).ToList();
        if (here.Count == 0 || gb.IsEmpty) return (g, gb, gb);
        double a = (here.Min(c => c.Z0) - z0) / 1000 - 0.4, e = (here.Max(c => c.Z1) - z0) / 1000 + 0.4;
        a = Math.Max(a, gb.Z); e = Math.Min(e, gb.Z + gb.SizeZ);
        return (g, gb, e > a ? new Rect3D(gb.X, gb.Y, a, gb.SizeX, gb.SizeY, e - a) : gb);
    }

    /// <summary>Shufra si tub katror (8 kulme, 8 trekëndësha anash) – i lehtë edhe me mijëra copa.</summary>
    static void Tube(MeshGeometry3D m, Point3D a, Point3D b, double d)
    {
        var ax = b - a;
        double len = ax.Length;
        if (len < 1e-6) return;
        ax /= len;
        var t = Math.Abs(ax.Z) < 0.9 ? new Vector3D(0, 0, 1) : new Vector3D(1, 0, 0);
        var u = Vector3D.CrossProduct(ax, t); u.Normalize();
        var v = Vector3D.CrossProduct(ax, u); v.Normalize();
        u *= d / 2; v *= d / 2;
        int i0 = m.Positions.Count;
        var c = new[] { u + v, -u + v, -u - v, u - v };
        foreach (var o in c) m.Positions.Add(a + o);
        foreach (var o in c) m.Positions.Add(b + o);
        for (int k = 0; k < 4; k++)
        {
            int k1 = (k + 1) % 4;
            m.TriangleIndices.Add(i0 + k); m.TriangleIndices.Add(i0 + k1); m.TriangleIndices.Add(i0 + 4 + k1);
            m.TriangleIndices.Add(i0 + k); m.TriangleIndices.Add(i0 + 4 + k1); m.TriangleIndices.Add(i0 + 4 + k);
        }
    }

    /// <summary>Betoni i katit: kontura e ngritur nga z0 deri z1 (anash dhe kapakët, trekëndëzim fan – kontura konvekse ose afër).</summary>
    static void Prism(MeshGeometry3D m, List<Point3D> outline, double z0, double z1)
    {
        int n = outline.Count;
        if (n < 3) return;
        int i0 = m.Positions.Count;
        foreach (var q in outline) m.Positions.Add(new Point3D(q.X, q.Y, z0));
        foreach (var q in outline) m.Positions.Add(new Point3D(q.X, q.Y, z1));
        for (int k = 0; k < n; k++)
        {
            int k1 = (k + 1) % n;
            m.TriangleIndices.Add(i0 + k); m.TriangleIndices.Add(i0 + k1); m.TriangleIndices.Add(i0 + n + k1);
            m.TriangleIndices.Add(i0 + k); m.TriangleIndices.Add(i0 + n + k1); m.TriangleIndices.Add(i0 + n + k);
        }
        for (int k = 1; k < n - 1; k++)
        {
            m.TriangleIndices.Add(i0); m.TriangleIndices.Add(i0 + k + 1); m.TriangleIndices.Add(i0 + k);
            m.TriangleIndices.Add(i0 + n); m.TriangleIndices.Add(i0 + n + k); m.TriangleIndices.Add(i0 + n + k + 1);
        }
    }
}
