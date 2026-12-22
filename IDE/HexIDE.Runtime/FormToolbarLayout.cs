using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Components.InBox;

namespace HexIDE.Runtime;

// #7310, ta1 in docs/vb6-fidelity-oracle/in-box-controls-the-toolbar.md.
internal sealed class FormToolbarLayout
{
    private readonly Window window;
    private readonly Menu menu;
    private readonly List<(Control Control, VBAlign Edge)> controls;
    private readonly Dictionary<Control, Point> savedPositions;
    private readonly HashSet<Control> defaultTabIndexes;
    private readonly HashSet<VBAlign> wrappedSeparateEdges = [];
    private readonly HashSet<VBToolbar> loaded = [];
    private double clientHeight;

    private FormToolbarLayout(Window window, Menu menu, List<(Control Control, VBAlign Edge)> controls,
        HashSet<Control> defaultTabIndexes)
    {
        this.window = window;
        this.menu = menu;
        this.controls = controls;
        this.defaultTabIndexes = defaultTabIndexes;
        savedPositions = controls.ToDictionary(entry => entry.Control,
            entry => new Point(Canvas.GetLeft(entry.Control), Canvas.GetTop(entry.Control)));
        clientHeight = ControlPositions.ClientPixels(window, true, menu);
        foreach (var (control, _) in controls)
        {
            control.PropertyChanged += HeightChanged;
            if (control is VBToolbar bar)
            {
                bar.WrappingChanged += WrappingChanged;
                if (VBProps.GetIndex(bar) is not null)
                    bar.RememberArrayTemplate();
            }
        }
        window.PropertyChanged += (_, e) =>
        {
            if (e.Property == Layoutable.WidthProperty || e.Property == TopLevel.ClientSizeProperty)
                foreach (var bar in loaded)
                    bar.SetFormWidth(ControlPositions.ClientPixels(window, false, menu), window.IsVisible);
            if (e.Property == Layoutable.HeightProperty || e.Property == TopLevel.ClientSizeProperty)
                ResizeClient();
        };
        menu.PropertyChanged += (_, e) =>
        {
            if (e.Property == Layoutable.HeightProperty || e.Property == Visual.IsVisibleProperty)
                ResizeClient();
        };
        Place(VBAlign.vbAlignTop);
        // #7402 and #7400, oracle PR #7716: a saved bottom stack starts at its .frm positions.
        // A single saved array element used the ordinary bottom anchor before this layout.
        var bottom = controls.Where(entry => entry.Edge == VBAlign.vbAlignBottom).Select(entry => entry.Control).ToArray();
        // With an initially hidden array element, main already closes up the bottom stack.
        if (bottom.Length == 1 || bottom.Any(IsWrapped) || bottom.Any(bar => IsArrayBar(bar) && !VBVisibility.GetOwn(bar)))
            Place(VBAlign.vbAlignBottom);
    }

    internal static FormToolbarLayout? Create(Window window, Menu menu, Canvas canvas,
        IReadOnlyDictionary<ComponentInstance, Control> placed, IEnumerable<string> carriedBlocks)
    {
        var aligned = placed.Where(entry => entry.Value.Parent == canvas)
            .Select(entry => (entry.Key, entry.Value, Edge: entry.Value is VBToolbar toolbar ? (VBAlign)toolbar.LoadedAlign
                : SavedEdge(entry.Key)))
            .Where(entry => entry.Edge != VBAlign.vbNone).ToArray();
        var pictureCount = aligned.Count(entry => entry.Value is VBPictureBox);
        var otherAligned = carriedBlocks.Any(block => block.Split('\n').Any(FormPictureBoxLayout.HasSavedAlignment));
        var controls = new List<(Control, VBAlign)>();
        foreach (var edge in aligned.Where(entry => entry.Edge is VBAlign.vbAlignTop or VBAlign.vbAlignBottom)
                     .GroupBy(entry => entry.Edge))
        {
            var bars = edge.Where(entry => entry.Value is VBToolbar).ToArray();
            if (bars.Length == 0)
                continue;
            var indexed = bars.Any(entry => VBProps.GetIndex(entry.Value) is not null);
            var picturePair = pictureCount == 1 && edge.Key == VBAlign.vbAlignTop && bars.Length == 1 && edge.Count() == 2
                && edge.Any(entry => entry.Value is VBPictureBox);
            if (!indexed && (otherAligned || (!picturePair && (bars.Length < 2 || bars.Length != edge.Count()))))
                continue;
            var stack = (picturePair ? edge.AsEnumerable() : bars)
                .Select(entry => (entry.Value, Position: AlignedControlLayout.SavedPosition(entry.Key, edge.Key)))
                .OrderBy(entry => entry.Position).ToArray();
            if (stack.Select(entry => entry.Position).Distinct().Count() != stack.Length)
                continue;
            controls.AddRange(stack.Select(entry => (entry.Value, edge.Key)));
        }
        if (controls.Count == 0)
            return null;
        var defaultTabIndexes = placed.Where(entry => entry.Value is VBToolbar
            && !entry.Key.TryGetProperty(VBProperties.TabIndexProperty, out _)).Select(entry => entry.Value).ToHashSet();
        return new FormToolbarLayout(window, menu, controls, defaultTabIndexes);
    }

    internal static void CheckControls(IReadOnlyList<ComponentInstance> components)
    {
        var bars = components.Where(component => component.BaseClass is ToolbarComponentClass)
            .Select(component => (Component: component, Edge: (VBAlign)(VBLoader.RawNumber(component, "Align") ?? 1),
                Indexed: component.IsControlArrayElement)).ToArray();
        if (!bars.Any(bar => bar.Indexed))
            return;

        var aligned = components.Where(component => component.BaseClass is not ToolbarComponentClass)
            .Select(component => (Component: component, Edge: SavedEdge(component)))
            .Where(entry => entry.Edge != VBAlign.vbNone).ToArray();
        if (aligned.Any(entry => entry.Component.BaseClass is PictureBoxComponentClass))
            throw Refusal("Toolbar array with an aligned PictureBox");

        foreach (var edge in bars.GroupBy(bar => bar.Edge))
        {
            var first = edge.FirstOrDefault(bar => bar.Indexed).Component;
            if (first is null)
                continue;
            var name = first.GetPropertyOrDefault(VBProperties.NameProperty);
            if (aligned.Any(entry => entry.Edge == edge.Key)
                || edge.Any(bar => !bar.Indexed || !string.Equals(name,
                    bar.Component.GetPropertyOrDefault(VBProperties.NameProperty), StringComparison.OrdinalIgnoreCase)))
                throw Refusal("Toolbar array sharing an edge with another aligned control");
            if (edge.Select(bar => AlignedControlLayout.SavedPosition(bar.Component, edge.Key)).Distinct().Count() != edge.Count())
                throw Refusal("Toolbar array elements with the same saved position");
        }
    }

    private static VBAlign SavedEdge(ComponentInstance component) =>
        VBLoader.RawNumber(component, "Align") is { } raw ? (VBAlign)raw : component.GetPropertyOrDefault(VBProperties.AlignProperty);

    internal static FormToolbarLayout? Of(Control control) =>
        RuntimePaint.Form(control)?.Context.ToolbarLayout;

    internal bool Contains(Control control) => controls.Any(entry => entry.Control == control);

    internal bool IsLoaded(VBToolbar bar) => loaded.Contains(bar);

    internal bool CanLoad(VBToolbar bar) => Contains(bar) && bar.CanCloneArrayTemplate;

    internal bool HasDefaultTabIndex(VBToolbar bar) => defaultTabIndexes.Contains(bar);

    internal static bool TrySetVisible(Control control, bool visible) =>
        control is VBToolbar or VBPictureBox && Of(control)?.SetVisible(control, visible) == true;

    private bool SetVisible(Control control, bool visible)
    {
        if (!Contains(control))
            return false;
        if (visible == VBVisibility.GetOwn(control))
            return true;
        var edge = EdgeOf(control);
        if (visible && IsArrayBar(control))
        {
            var stack = controls.Where(entry => entry.Edge == edge).Select(entry => entry.Control).ToArray();
            if (stack.Any(IsWrapped) && stack.Any(bar => bar != control && VBVisibility.GetOwn(bar)))
                throw Refusal("Toolbar shown again on a shared edge");
        }
        VBVisibility.Set(control, visible);
        Place(edge, keepOuterTop: true);
        return true;
    }

    internal void Add(VBToolbar bar)
    {
        var edge = (VBAlign)bar.LoadedAlign;
        var outer = controls.FindIndex(entry => entry.Edge == edge);
        var outside = controls[outer].Control;
        // #7400: Load inserts outside the stack but takes no space until the new bar is shown.
        Canvas.SetLeft(bar, 0);
        Canvas.SetTop(bar, edge == VBAlign.vbAlignTop ? 0 : Canvas.GetTop(outside) + Thickness(outside) - Thickness(bar));
        controls.Insert(outer, (bar, edge));
        loaded.Add(bar);
        bar.PropertyChanged += HeightChanged;
        bar.WrappingChanged += WrappingChanged;
    }

    internal void Remove(VBToolbar bar)
    {
        if (!loaded.Remove(bar))
            return;
        bar.PropertyChanged -= HeightChanged;
        bar.WrappingChanged -= WrappingChanged;
        var edge = EdgeOf(bar);
        controls.Remove((bar, edge));
        if (VBVisibility.GetOwn(bar))
            Place(edge);
    }

    private VBAlign EdgeOf(Control control) => controls.First(entry => entry.Control == control).Edge;

    private static bool IsArrayBar(Control control) => control is VBToolbar && VBProps.GetIndex(control) is not null;

    private static bool IsWrapped(Control control) => control is VBToolbar { WrapsButtons: true };

    private void WrappingChanged(VBToolbar bar) => Place(EdgeOf(bar));

    private void HeightChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Layoutable.HeightProperty && sender is Control control)
            Place(EdgeOf(control));
    }

    private void ResizeClient()
    {
        var height = ControlPositions.ClientPixels(window, true, menu);
        if (height == clientHeight)
            return;
        clientHeight = height;
        Place(VBAlign.vbAlignBottom);
    }

    private static double Thickness(Control control) => control is VBToolbar bar ? bar.LayoutHeight / 15d : control.Height;

    private void Place(VBAlign edge, bool keepOuterTop = false)
    {
        var entries = controls.Where(entry => entry.Edge == edge).Select(entry =>
            new AlignedControlLayout.Entry(entry.Control, edge, VBVisibility.GetOwn(entry.Control), Thickness(entry.Control))).ToArray();
        if (entries.Length == 0)
            return;

        // #7817: keep main's placement on an edge with wrapping buttons. Arrays stack using drawing height.
        var wrapped = entries.Any(entry => IsWrapped(entry.Control));
        if (wrapped && !entries.Any(entry => IsArrayBar(entry.Control)))
        {
            if (wrappedSeparateEdges.Add(edge))
                foreach (var entry in entries)
                {
                    var saved = savedPositions[entry.Control];
                    Canvas.SetLeft(entry.Control, saved.X);
                    Canvas.SetTop(entry.Control, saved.Y);
                }
            return;
        }
        wrappedSeparateEdges.Remove(edge);

        var client = new Size(ControlPositions.ClientPixels(window, false, menu), clientHeight);
        var bounds = new Rect[entries.Length];
        IReadOnlySet<VBAlign>? sharedEdge = entries.Length > 1 ? new HashSet<VBAlign> { edge } : null;
        AlignedControlLayout.Place(client, entries, bounds, resizeHidden: true, stackHiddenOnEdges: sharedEdge);
        // TrackToolbarWidth and the Toolbar itself own its width and height.
        for (var i = 0; i < entries.Length; i++)
        {
            var control = entries[i].Control;
            Canvas.SetLeft(control, bounds[i].X);
            // The outside bottom bar keeps its own Top when visibility changes (#7402 and #7400, oracle PR #7716).
            if (i != 0 || entries.Length == 1 || edge != VBAlign.vbAlignBottom || !keepOuterTop || wrapped)
                Canvas.SetTop(control, bounds[i].Y);
        }
    }

    private static NotImplementedException Refusal(string shape) =>
        new($"Form ({shape})");
}
