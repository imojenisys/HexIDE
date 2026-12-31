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

namespace HexIDE.Runtime;

// #9319: an Align assignment lays out both edges at once, including the other kinds of aligned control.
internal sealed class FormToolbarLayout(Window window, Menu menu, Canvas canvas, bool hasUnsupportedAlignment)
{
    private readonly List<Control> controls = [];
    private readonly HashSet<VBToolbar> joinInsideOnShow = [];
    private FormPictureBoxLayout? pictures;
    private bool placing;
    internal bool IsActive { get; private set; }

    internal static FormToolbarLayout? Create(Window window, Menu menu, Canvas canvas,
        IReadOnlyDictionary<ComponentInstance, Control> placed, IEnumerable<string> carriedBlocks)
    {
        if (!placed.Values.Any(control => control is VBToolbar && control.Parent == canvas))
            return null;

        var unsupported = placed.Any(entry => entry.Value.Parent == canvas
            && entry.Value is not (VBToolbar or VBStatusBar or VBPictureBox)
            && (entry.Key.GetPropertyOrDefault(VBProperties.AlignProperty) != VBAlign.vbNone
                || UserControlMembers.TryGet(entry.Value, "Align", out var align) && align.Value is short value && value != 0
                || entry.Key.UnknownRawProperties.Any(property => property.Lines.Any(FormPictureBoxLayout.HasSavedAlignment))));
        return new FormToolbarLayout(window, menu, canvas,
            unsupported || carriedBlocks.Any(block => block.Split('\n').Any(FormPictureBoxLayout.HasSavedAlignment)));
    }

    internal static FormToolbarLayout? Of(Control control) =>
        RuntimePaint.Form(control)?.Context.ToolbarLayout is { } layout && control.Parent == layout.Host ? layout : null;

    private Canvas Host => canvas;

    internal void StartAtLoad(FormPictureBoxLayout pictureLayout, IEnumerable<Control> savedOrder)
    {
        pictures = pictureLayout;
        controls.AddRange(savedOrder);
        foreach (var bar in controls.Where(control => control is VBToolbar or VBStatusBar))
            bar.PropertyChanged += ControlChanged;
        // VBWindowContext runs form Resize before placing the boxes and bars on this path.
        IsActive = true;
    }

    internal void AddAlignedPicture(VBPictureBox picture) => controls.Add(picture);

    internal bool HasBarOn(VBAlign edge) =>
        controls.Any(control => control is VBToolbar or VBStatusBar && EdgeOf(control) == edge);

    internal void Assign(VBToolbar bar, int align)
    {
        if (hasUnsupportedAlignment)
            throw new NotImplementedException("Setting the Toolbar's Align beside an unsupported aligned control is not implemented (#9319)");

        if (!IsActive)
        {
            // Start from the current edge order, which an array's visibility or a form resize may already have changed.
            foreach (var control in canvas.Children.Where(control => control is VBToolbar or VBStatusBar or VBPictureBox)
                .OrderBy(control => AlignedControlLayout.SavedPosition(EdgeOf(control), Canvas.GetTop(control), control.Height,
                    Canvas.GetLeft(control), control.Width)))
            {
                controls.Add(control);
                control.PropertyChanged += ControlChanged;
            }
            window.PropertyChanged += (_, e) =>
            {
                if (e.Property == Layoutable.WidthProperty || e.Property == Layoutable.HeightProperty
                    || e.Property == TopLevel.ClientSizeProperty)
                    Place();
            };
            menu.PropertyChanged += (_, e) =>
            {
                if (e.Property == Layoutable.HeightProperty || e.Property == Visual.IsVisibleProperty)
                    Place();
            };
            IsActive = true;
        }

        // A bar assigned to an occupied edge goes inside its neighbours, even if it came from that edge before.
        controls.Remove(bar);
        controls.Add(bar);
        if (pictures is not null && align != 0 && !VBVisibility.GetOwn(bar))
            joinInsideOnShow.Add(bar);
        else
            joinInsideOnShow.Remove(bar);
        Relayout(() => bar.ApplyAlign(align), bar, double.PositiveInfinity);
    }

    internal void AddArrayElement(VBToolbar bar)
    {
        if (!IsActive)
            return;
        // #7400: a newly loaded element starts at the outside of its stack.
        controls.Insert(0, bar);
        bar.PropertyChanged += ControlChanged;
    }

    internal void RemoveArrayElement(VBToolbar bar)
    {
        if (!controls.Remove(bar))
            return;
        joinInsideOnShow.Remove(bar);
        bar.PropertyChanged -= ControlChanged;
        Place();
    }

    internal static VBAlign EdgeOf(Control control) => control switch
    {
        VBToolbar toolbar => (VBAlign)toolbar.Align,
        VBStatusBar status => (VBAlign)status.Align,
        VBPictureBox picture => picture.LoadedAlign ?? VBAlign.vbNone,
        _ => VBAlign.vbNone,
    };

    private static bool IsSide(VBAlign edge) => edge is VBAlign.vbAlignLeft or VBAlign.vbAlignRight;

    private void ControlChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (placing)
            return;
        var control = (Control)sender!;
        var edge = EdgeOf(control);
        if (edge == VBAlign.vbNone)
            return;
        if (e.Property == Visual.IsVisibleProperty || e.Property == VBVisibility.HiddenProperty)
        {
            var showing = VBVisibility.GetOwn(control);
            // A hidden Toolbar's Align assignment still joins the inside when the Toolbar is shown (#9319).
            var joinInside = showing && control is VBToolbar bar && joinInsideOnShow.Remove(bar);
            var preferred = showing && (window.IsVisible || joinInside) ? control : null;
            Relayout(null, preferred, joinInside ? double.PositiveInfinity : null);
        }
        else if (e.Property == (IsSide(edge) ? Layoutable.WidthProperty : Layoutable.HeightProperty))
            Place();
    }

    internal void Place() => Relayout(null);

    private void Relayout(Action? change, Control? preferred = null, double? position = null)
    {
        if (pictures is { } layout)
            layout.ResizeForBars(change, preferred, position);
        else
            Place(change);
    }

    internal AlignedControlLayout.Entry[] PlacePictureBox(VBPictureBox? box, double? thickness, Action? change,
        Control? preferred, double? position) => Place(change, orderByPosition: true, box, thickness, preferred, position);

    private AlignedControlLayout.Entry[] Place(Action? change, bool orderByPosition = false, VBPictureBox? box = null,
        double? thickness = null, Control? preferred = null, double? position = null)
    {
        if (placing)
            return [];
        placing = true;
        try
        {
            change?.Invoke();
            var client = new Size(ControlPositions.ClientPixels(window, false, menu), ControlPositions.ClientPixels(window, true, menu));
            var entries = new List<AlignedControlLayout.Entry>();
            foreach (var control in controls)
            {
                var edge = EdgeOf(control);
                if (edge == VBAlign.vbNone || control.Parent != canvas)
                    continue;
                var size = control == box && thickness is { } sizeAssigned ? sizeAssigned
                    : control is VBToolbar toolbar ? toolbar.AlignmentThickness
                    : IsSide(edge) ? control.Width : control.Height;
                entries.Add(new AlignedControlLayout.Entry(control, edge, VBVisibility.GetOwn(control), size));
            }

            var ordered = orderByPosition ? AlignedControlLayout.OrderOnForm(entries, preferred, position) : entries.ToArray();
            for (var i = 0; i < ordered.Length; i++)
            {
                var entry = ordered[i];
                if (entry.Control is VBToolbar bar)
                {
                    bar.SetFormWidth(IsSide(entry.Edge) ? entry.Thickness : client.Width, window.IsVisible);
                    ordered[i] = entry with { Thickness = bar.AlignmentThickness };
                }
                if (entry.Control == box && !entry.Visible && thickness is { } size)
                {
                    var side = IsSide(entry.Edge);
                    box.SetAlignedBounds(new Rect(Canvas.GetLeft(box), Canvas.GetTop(box),
                        side ? size : box.Width, side ? box.Height : size));
                }
            }

            var bounds = new Rect[ordered.Length];
            AlignedControlLayout.Place(client, ordered, bounds, resizeHidden: true, repositionHiddenVertical: pictures is not null);
            for (var i = 0; i < ordered.Length; i++)
            {
                var control = ordered[i].Control;
                var rect = bounds[i];
                if (control is VBPictureBox picture)
                    picture.SetAlignedBounds(rect);
                else
                {
                    Canvas.SetLeft(control, rect.X);
                    Canvas.SetTop(control, rect.Y);
                    control.Width = rect.Width;
                    control.Height = rect.Height;
                }
            }
            return ordered;
        }
        finally
        {
            placing = false;
        }
    }
}
