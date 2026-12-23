using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MrezhovaKarta.Core;
using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Topology;

namespace MrezhovaKarta.App;

/// <summary>
/// Top-down tree (ПОУКИ R7): gateway on top and bigger (green), routers/switches orange, Wi-Fi nodes blue with an icon,
/// cable lines grey, Wi-Fi lines blue dotted, dashed + faded only for offline devices, "?" on guesses (hover → why).
/// Leaves stand in columns under their parent so the tree grows down, not sideways.
/// Wheel / pinch = zoom around the pointer, drag = pan, drag a box onto another = move it there, right click = menu.
/// </summary>
public sealed class TopologyView : FrameworkElement
{
    // ---------- look ----------
    private static readonly Brush Orange = Frozen("#FF8C00"), Green = Frozen("#2E7D32"), Blue = Frozen("#1E88E5"), Purple = Frozen("#8E24AA"),
        Red = Frozen("#C62828"), Muted = Frozen("#5F6B7A"), Text = Frozen("#1F2933"), Card = Frozen("#FFFFFF"), WifiFill = Frozen("#E8F2FC"),
        Line = Frozen("#8A96A3"), GuessBg = Frozen("#FFF3E0"), Weak = Frozen("#E08600"), Bg = Frozen("#F4F6F9");
    private static readonly Typeface Face = new("Segoe UI"), Bold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
        Icons = new("Segoe MDL2 Assets");
    private const double GX = 12, GY = 26, GS = 6, Stub = 12, GC = 14, Margin0 = 20;

    private static SolidColorBrush Frozen(string hex)
    {
        var b = (SolidColorBrush)new BrushConverter().ConvertFrom(hex)!;
        b.Freeze();
        return b;
    }

    private sealed class V
    {
        public required TopoNode T;
        public double W, H, X, Y, SW;
        public List<V> Kids = [];
        public List<object> Items = []; // V or Block
        public FormattedText? Title;
        public string? Info, Sig;
        public Brush? SigBrush;
        public Rect Box => new(X - W / 2, Y, W, H);
    }

    private sealed class Block
    {
        public required List<List<V>> Cols;
        public required List<double> ColW;
        public double SW;
        public List<double> Spines = [];
    }

    private V? _root;
    private readonly List<V> _all = [];
    private double _scale = 1;
    private Vector _off = new(0, 0);
    private bool _fitted;
    private double _dpi = 1;

    public event Action<TopoNode>? NodeDoubleClicked;
    public event Action<TopoNode, Point>? NodeMenuRequested;
    public event Action<TopoNode, TopoNode>? NodeDropped;

    public TopologyView()
    {
        ClipToBounds = true;
        Focusable = true;
        IsManipulationEnabled = true;
        ToolTipService.SetInitialShowDelay(this, 250);
        ToolTipService.SetShowDuration(this, 20000);
        Loaded += (_, _) => _dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
    }

    // ---------- data ----------
    public void SetTree(TopoNode? root, Func<TopoNode, bool>? include = null)
    {
        _all.Clear();
        _root = root is null ? null : Make(root, include ?? (_ => true));
        if (_root is not null)
        {
            Measure(_root);
            Place(_root, Margin0, Margin0);
        }
        if (!_fitted && _root is not null && ActualWidth > 0) { CenterOnRoot(); _fitted = true; }
        InvalidateVisual();
    }

    private V Make(TopoNode t, Func<TopoNode, bool> include)
    {
        var v = new V { T = t };
        _all.Add(v);
        foreach (var c in t.Children.Where(include)) v.Kids.Add(Make(c, include));
        Size(v);
        return v;
    }

    private void Size(V v)
    {
        var t = v.T;
        var (w, size, face, brush) = t.Kind switch
        {
            NodeKind.Gateway => (260.0, 15.0, Bold, Text),
            NodeKind.Router or NodeKind.HiddenSwitch or NodeKind.ManualNode => (176.0, 12.5, Bold, (Brush)Orange),
            NodeKind.WifiNet => (170.0, 12.0, Bold, (Brush)Blue),
            NodeKind.Group => (170.0, 12.0, Bold, (Brush)Muted),
            NodeKind.Vm => (148.0, 11.5, Face, (Brush)Purple),
            _ => (148.0, 11.5, Face, (Brush)Text),
        };
        var pad = t.Kind == NodeKind.WifiNet ? 30 : 14;
        var ft = new FormattedText(t.Name, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, _dpi)
        {
            MaxTextWidth = w - pad, MaxLineCount = t.Kind == NodeKind.Gateway ? 2 : 2, Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = t.Kind == NodeKind.WifiNet ? TextAlignment.Left : TextAlignment.Center,
        };
        if (t.NameGuess || t.Kind == NodeKind.HiddenSwitch) ft.SetFontStyle(FontStyles.Italic);
        v.Title = ft;
        v.W = w;
        var d = t.Device;
        if (d?.Ip is { } ip) v.Info = ip + (t.Port is { } p ? " · " + p : "");
        else if (t.Port is { } p2) v.Info = Loc.T("TreePort") + " " + p2;
        if (d is not null && t.ViaWifi)
        {
            if (d.SignalDbm is { } s)
            {
                var q = SignalQuality.Of(s);
                v.Sig = $"{s} dBm · {Loc.T(SignalQuality.LangKey(q))}";
                v.SigBrush = q switch { SignalLevel.Bad => Red, SignalLevel.Weak => Weak, _ => Green };
            }
            else
            {
                v.Sig = d.ApSource == ApSource.Exclusion ? Loc.T("NoSignalData") : d.ApStale ? Loc.T("TreeStale") : Loc.T("NoSignalData");
                v.SigBrush = Muted;
            }
        }
        else if (t.Kind == NodeKind.WifiNet && v.Kids.Count == 0) { v.Sig = Loc.T("TreeNoClients"); v.SigBrush = Muted; }
        v.H = (t.Kind == NodeKind.Gateway ? 16 : 9) + ft.Height + (v.Info is null ? 0 : 15) + (v.Sig is null ? 0 : 14) + (t.Kind == NodeKind.Gateway ? 12 : 7);
    }

    // ---------- layout (leaves in columns under the parent; branches side by side) ----------
    private void Measure(V n)
    {
        var leaves = n.Kids.Where(k => k.Kids.Count == 0).ToList();
        var others = n.Kids.Where(k => k.Kids.Count > 0).ToList();
        others.ForEach(Measure);
        n.Items.Clear();
        if (leaves.Count > 0)
        {
            var cols = leaves.Count <= 8 ? 1 : Math.Min(3, (int)Math.Ceiling(leaves.Count / 8.0));
            var per = (int)Math.Ceiling(leaves.Count / (double)cols);
            var colList = Enumerable.Range(0, cols).Select(i => leaves.Skip(i * per).Take(per).ToList()).Where(c => c.Count > 0).ToList();
            var colW = colList.Select(c => Stub + c.Max(k => k.W)).ToList();
            n.Items.Add(new Block { Cols = colList, ColW = colW, SW = colW.Sum() + GC * (colList.Count - 1) });
        }
        n.Items.AddRange(others);
        var s = n.Items.Sum(SwOf) + GX * Math.Max(0, n.Items.Count - 1);
        n.SW = Math.Max(n.W, s);
    }

    private static double SwOf(object it) => it is Block b ? b.SW : ((V)it).SW;

    private void Place(V n, double left, double y)
    {
        n.Y = y;
        if (n.Items.Count == 0) { n.X = left + n.SW / 2; return; }
        var s = n.Items.Sum(SwOf) + GX * (n.Items.Count - 1);
        var l = left + (n.SW - s) / 2;
        var cy = y + n.H + GY;
        var attach = new List<double>();
        foreach (var it in n.Items)
        {
            if (it is Block b)
            {
                b.Spines.Clear();
                var cl = l;
                for (var ci = 0; ci < b.Cols.Count; ci++)
                {
                    var sx = cl + 2;
                    var ly = cy;
                    foreach (var k in b.Cols[ci]) { k.Y = ly; k.X = sx + Stub + k.W / 2; ly += k.H + GS; }
                    b.Spines.Add(sx);
                    attach.Add(sx);
                    cl += b.ColW[ci] + GC;
                }
            }
            else
            {
                var k = (V)it;
                Place(k, l, cy);
                attach.Add(k.X);
            }
            l += SwOf(it) + GX;
        }
        n.X = (attach[0] + attach[^1]) / 2;
        n.X = Math.Min(left + n.SW - n.W / 2, Math.Max(left + n.W / 2, n.X));
    }

    // ---------- drawing ----------
    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Bg, null, new Rect(RenderSize));
        if (_root is null) return;
        dc.PushTransform(new MatrixTransform(_scale, 0, 0, _scale, _off.X, _off.Y));
        DrawEdges(dc, _root);
        foreach (var v in _all) DrawNode(dc, v);
        if (_dragTarget is { } dt) dc.DrawRoundedRectangle(null, new Pen(Blue, 3), Inflate(dt.Box, 4), 10, 10);
        dc.Pop();
    }

    private static Rect Inflate(Rect r, double d) { r.Inflate(d, d); return r; }

    private static Pen EdgePen(TopoNode child, TopoNode parent)
    {
        if (child.ViaWifi || parent.Kind == NodeKind.WifiNet)
            return new Pen(Blue, 1.8) { DashStyle = new DashStyle([0.1, 2.6], 0), DashCap = PenLineCap.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        return new Pen(Line, child.Confidence == Confidence.Probable ? 1.0 : 1.5);
    }

    private void DrawEdges(DrawingContext dc, V n)
    {
        var pb = n.Y + n.H;
        var mid = pb + GY / 2;
        foreach (var it in n.Items)
        {
            if (it is Block b)
            {
                for (var ci = 0; ci < b.Cols.Count; ci++)
                {
                    var col = b.Cols[ci];
                    var sx = b.Spines[ci];
                    var pen = EdgePen(col[0].T, n.T);
                    var last = col[^1];
                    Poly(dc, pen, new Point(n.X, pb), new Point(n.X, mid), new Point(sx, mid), new Point(sx, last.Y + last.H / 2));
                    foreach (var k in col) dc.DrawLine(EdgePen(k.T, n.T), new Point(sx, k.Y + k.H / 2), new Point(k.X - k.W / 2, k.Y + k.H / 2));
                }
            }
            else
            {
                var k = (V)it;
                Poly(dc, EdgePen(k.T, n.T), new Point(n.X, pb), new Point(n.X, mid), new Point(k.X, mid), new Point(k.X, k.Y));
                DrawEdges(dc, k);
            }
        }
    }

    private static void Poly(DrawingContext dc, Pen pen, params Point[] pts)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(pts[0], false, false);
            c.PolyLineTo(pts[1..], true, false);
        }
        g.Freeze();
        dc.DrawGeometry(null, pen, g);
    }

    private void DrawNode(DrawingContext dc, V v)
    {
        var t = v.T;
        var r = v.Box;
        var off = t.Online == false;
        if (off) dc.PushOpacity(0.55);
        Brush stroke = t.Kind switch
        {
            NodeKind.Gateway => Green,
            NodeKind.Router or NodeKind.HiddenSwitch or NodeKind.ManualNode => Orange,
            NodeKind.WifiNet => Blue,
            _ => Frozen("#C9D1DB"),
        };
        var thick = t.Kind switch { NodeKind.Gateway => 3.5, NodeKind.Router or NodeKind.HiddenSwitch or NodeKind.ManualNode => 2.2, NodeKind.WifiNet => 1.6, _ => 1.1 };
        var pen = new Pen(off ? Muted : stroke, thick);
        if (off || t.Kind == NodeKind.Group) pen.DashStyle = new DashStyle([4, 3], 0);
        Brush fill = t.Kind == NodeKind.WifiNet ? WifiFill : t.Kind == NodeKind.Group ? Bg : Card;
        dc.DrawRoundedRectangle(fill, pen, r, t.Kind == NodeKind.Gateway ? 12 : 7, t.Kind == NodeKind.Gateway ? 12 : 7);

        var top = r.Y + (t.Kind == NodeKind.Gateway ? 12 : 6);
        if (t.Kind == NodeKind.WifiNet)
        {
            var icon = new FormattedText("", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Icons, 15, Blue, _dpi);
            dc.DrawText(icon, new Point(r.X + 7, r.Y + r.Height / 2 - icon.Height / 2));
            dc.DrawText(v.Title!, new Point(r.X + 28, top));
        }
        else dc.DrawText(v.Title!, new Point(r.X + 7, top));
        var y = top + v.Title!.Height + 1;

        if (v.Info is not null)
        {
            var info = new FormattedText(v.Info, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Face, 10.5, Muted, _dpi);
            var dot = t.Online switch { true => Green, false => Red, _ => null };
            var total = info.Width + (dot is null ? 0 : 12);
            var x0 = v.X - total / 2;
            if (dot is not null) dc.DrawEllipse(dot, null, new Point(x0 + 4, y + info.Height / 2), 4, 4);
            dc.DrawText(info, new Point(x0 + (dot is null ? 0 : 12), y));
            y += 15;
        }
        if (v.Sig is not null)
        {
            var sig = new FormattedText(v.Sig, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Bold, 10.5, v.SigBrush ?? Muted, _dpi);
            dc.DrawText(sig, new Point(t.Kind == NodeKind.WifiNet ? r.X + 28 : v.X - sig.Width / 2, y));
        }
        if (t.Confidence == Confidence.Probable && t.Kind != NodeKind.Group && t.Kind != NodeKind.WifiNet)
        {
            var c = new Point(r.Right - 2, r.Top + 2);
            dc.DrawEllipse(GuessBg, new Pen(Weak, 1), c, 8, 8);
            var q = new FormattedText("?", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Bold, 11, Weak, _dpi);
            dc.DrawText(q, new Point(c.X - q.Width / 2, c.Y - q.Height / 2));
        }
        if (off) dc.Pop();
    }

    // ---------- zoom & pan ----------
    public void ZoomBy(double f, Point? around = null)
    {
        var p = around ?? new Point(ActualWidth / 2, ActualHeight / 2);
        var ns = Math.Clamp(_scale * f, 0.2, 3);
        var world = (Vector)(p - _off) / _scale;
        _scale = ns;
        _off = (Vector)p - world * _scale;
        InvalidateVisual();
    }

    public void ResetZoom() { _scale = 1; CenterOnRoot(); InvalidateVisual(); }

    public void Fit()
    {
        if (_root is null || ActualWidth <= 0) return;
        var w = _root.SW + 2 * Margin0;
        var h = _all.Max(v => v.Y + v.H) + Margin0;
        _scale = Math.Clamp(Math.Min(ActualWidth / w, ActualHeight / h), 0.2, 1.5);
        _off = new Vector((ActualWidth - w * _scale) / 2, 0);
        InvalidateVisual();
    }

    private void CenterOnRoot()
    {
        if (_root is null) return;
        _off = new Vector(ActualWidth / 2 - _root.X * _scale, 0);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        if (!_fitted && _root is not null) { CenterOnRoot(); _fitted = true; }
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        ZoomBy(e.Delta > 0 ? 1.1 : 1 / 1.1, e.GetPosition(this));
        e.Handled = true;
    }

    private Point? _down;
    private Vector _downOff;
    private V? _dragNode, _dragTarget;
    private bool _moved;

    private V? HitNode(Point screen)
    {
        var w = (Point)((Vector)(screen - _off) / _scale);
        for (var i = _all.Count - 1; i >= 0; i--) if (_all[i].Box.Contains(w)) return _all[i];
        return null;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        if (e.StylusDevice is not null) return; // touch is handled by manipulation
        var p = e.GetPosition(this);
        var hit = HitNode(p);
        if (e.ClickCount == 2 && hit is not null) { NodeDoubleClicked?.Invoke(hit.T); e.Handled = true; return; }
        _down = p;
        _downOff = _off;
        _dragNode = hit is { T.Kind: not NodeKind.Gateway and not NodeKind.WifiNet and not NodeKind.Group } ? hit : null;
        _moved = false;
        CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        if (_down is { } d && e.LeftButton == MouseButtonState.Pressed && e.StylusDevice is null)
        {
            if (!_moved && (p - d).Length > 6) _moved = true;
            if (!_moved) return;
            if (_dragNode is null) { _off = _downOff + (p - d); InvalidateVisual(); }
            else
            {
                var target = HitNode(p);
                _dragTarget = target is not null && target != _dragNode && !IsUnder(target, _dragNode) ? target : null;
                Cursor = _dragTarget is null ? Cursors.No : Cursors.Hand;
                InvalidateVisual();
            }
            return;
        }
        var hit = HitNode(p);
        var tip = hit is null ? null : TipFor(hit.T);
        if (!Equals(ToolTip, tip)) ToolTip = tip;
    }

    private static bool IsUnder(V maybeChild, V parent) =>
        parent.Kids.Contains(maybeChild) || parent.Kids.Any(k => IsUnder(maybeChild, k));

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ReleaseMouseCapture();
        if (_dragNode is not null && _dragTarget is not null) NodeDropped?.Invoke(_dragNode.T, _dragTarget.T);
        _down = null; _dragNode = null; _dragTarget = null;
        Cursor = null;
        InvalidateVisual();
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        var p = e.GetPosition(this);
        if (HitNode(p) is { } hit) { NodeMenuRequested?.Invoke(hit.T, p); e.Handled = true; }
    }

    protected override void OnManipulationStarting(ManipulationStartingEventArgs e)
    {
        e.ManipulationContainer = this;
        e.Mode = ManipulationModes.Scale | ManipulationModes.Translate;
        e.Handled = true;
    }

    protected override void OnManipulationDelta(ManipulationDeltaEventArgs e)
    {
        var d = e.DeltaManipulation;
        var o = e.ManipulationOrigin;
        var f = (d.Scale.X + d.Scale.Y) / 2;
        if (Math.Abs(f - 1) > 0.001) ZoomBy(f, o);
        _off += d.Translation;
        InvalidateVisual();
        e.Handled = true;
    }

    public static string TipFor(TopoNode t)
    {
        var conf = t.Confidence switch
        {
            Confidence.Confirmed => Loc.T("TreeConfirmed"),
            Confidence.Manual => Loc.T("TreeManual"),
            _ => Loc.T("TreeGuess"),
        };
        var lines = new List<string> { t.Name, $"{conf}: {t.Why}" };
        if (t.Device is { } d)
        {
            lines.Add($"{d.Ip} · {d.Mac}{(d.Vendor is null ? "" : " · " + d.Vendor)}");
            if (d.Model is not null) lines.Add(d.Model);
            if (d.RoleWhy is not null) lines.Add(Loc.T("TreeRoleWhy") + ": " + d.RoleWhy);
            if (d.Ssid is not null && t.ViaWifi) lines.Add(Tr.T($"Wi-Fi „{d.Ssid}“ · {Loc.T("SignalHeardByAp")}", $"Wi-Fi \"{d.Ssid}\" · {Loc.T("SignalHeardByAp")}"));
        }
        foreach (var l in t.Linked) lines.Add(Loc.T("TreeSecondMac") + ": " + l.Mac);
        return string.Join("\n", lines);
    }
}
