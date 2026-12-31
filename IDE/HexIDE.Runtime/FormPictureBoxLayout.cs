using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime;

// Ordinary-form PictureBox alignment measured in VB6 SP6, native and p-code (#7126, oracle PR #7166).
internal sealed class FormPictureBoxLayout(Window window, Menu menu, Canvas canvas, (VBPictureBox Control, VBAlign Edge)[] pictures)
{
    private bool raisedInitialResize;
    internal FormToolbarLayout? BarLayout { get; private set; }
    internal bool AllowsAlignTop { get; private init; }

    internal static FormPictureBoxLayout? Create(Window window, Menu menu, Canvas canvas,
        IReadOnlyDictionary<ComponentInstance, Control> placed, IReadOnlyList<string> carriedBlocks)
    {
        var aligned = new SortedDictionary<(VBAlign Edge, double Position), Control>();
        var bars = new List<Control>();
        foreach (var (component, control) in placed)
        {
            // #7168 measured that a Frame drops its PictureBox's Align. It therefore leaves the form's own
            // alignment alone, inferred because the measured form had no boxes outside the Frame.
            if (control is VBPictureBox { IsInFrame: true })
                continue;
            var edge = control is VBToolbar toolbar ? (VBAlign)toolbar.LoadedAlign
                : component.GetPropertyOrDefault(VBProperties.AlignProperty);
            if (control is VBPictureBox picture && edge != VBAlign.vbNone)
            {
                if (picture.Parent != canvas
                    || edge is not (VBAlign.vbAlignTop or VBAlign.vbAlignBottom or VBAlign.vbAlignLeft or VBAlign.vbAlignRight))
                    return null;
            }
            else if (control.Parent == canvas && VBProps.GetIndex(control) is null
                && control is VBToolbar or VBStatusBar
                && (control is VBToolbar || edge is VBAlign.vbNone or VBAlign.vbAlignTop or VBAlign.vbAlignBottom))
                bars.Add(control);
            else if (edge != VBAlign.vbNone
                || UserControlMembers.TryGet(control, "Align", out var align) && align.Value is short value && value != 0
                || component.UnknownRawProperties.Any(property => property.Lines.Any(HasSavedAlignment)))
                return null;

            if (edge != VBAlign.vbNone && !aligned.TryAdd((edge, AlignedControlLayout.SavedPosition(component, edge)), control))
                return null;
        }

        var pictures = aligned.Where(entry => entry.Value is VBPictureBox)
            .Select(entry => ((VBPictureBox)entry.Value, entry.Key.Edge)).ToArray();
        if (pictures.Length == 0 && (aligned.Count != 0
            || !placed.Values.Any(control => control is VBPictureBox && control.Parent == canvas)))
            return null;
        if (carriedBlocks.Any(block => block.Split('\n').Any(HasSavedAlignment)))
            return null;

        // #9117 measured assigning a PictureBox's Align on a form whose aligned controls were all boxes.
        var layout = new FormPictureBoxLayout(window, menu, canvas, pictures) { AllowsAlignTop = aligned.Count == pictures.Length };
        // FormT (#7168) shares the saved edge stacks between the bars and the boxes from load onward.
        if (pictures.Length > 0 && bars.Count > 0)
        {
            var barLayout = new FormToolbarLayout(window, menu, canvas, hasUnsupportedAlignment: false);
            barLayout.StartAtLoad(layout, aligned.Values.Concat(bars.Where(bar => FormToolbarLayout.EdgeOf(bar) == VBAlign.vbNone)));
            layout.BarLayout = barLayout;
        }
        return layout;
    }

    internal static bool HasSavedAlignment(string line)
    {
        var equals = line.IndexOf('=');
        return equals >= 0 && line.AsSpan(0, equals).Trim().Equals("Align", StringComparison.OrdinalIgnoreCase)
            && VBLoader.DesignTimeValue(line[(equals + 1)..].Split('\'', 2)[0].Trim()).Value is not (0d or 0L);
    }

    internal static FormPictureBoxLayout? Of(Control control) =>
        RuntimePaint.Form(control)?.Context.PictureBoxLayout;

    // #9117: the first aligned box can arrive in Form_Load. It goes inside any already on this edge (#7168).
    internal void AlignTop(VBPictureBox control)
    {
        control.LoadedAlign = VBAlign.vbAlignTop;
        var index = Array.FindLastIndex(pictures, picture => picture.Edge == VBAlign.vbAlignTop) + 1;
        pictures = [.. pictures[..index], (control, VBAlign.vbAlignTop), .. pictures[index..]];
        BarLayout?.AddAlignedPicture(control);
        Layout(raiseEvents: true, preferred: control, position: double.PositiveInfinity);
    }

    // Apply the saved client's layout at load. The first event pass is at Show or a size assignment from VB.
    // A Visible assignment can also start that pass (#7168).
    internal void PlaceAtLoad()
    {
        // #922, oracle PR #6663: AutoSize supplies the top box's height and the form supplies its width.
        foreach (var (picture, edge) in pictures)
            if (edge == VBAlign.vbAlignTop && picture.AutoSize
                && PictureBoxComponentClass.AutoSizePixels(picture.PictureData, picture.ClientBorderStyle,
                    PictureBoxComponentClass.AutoSizeContext.Load) is { } fitted)
                picture.Height = fitted.Height;

        ResizeClient(raiseEvents: false);
    }

    internal bool TryFitTopBox(VBPictureBox control, double height)
    {
        if (control.Parent != canvas)
            return false;

        var index = Array.FindIndex(pictures, picture => picture.Control == control && picture.Edge == VBAlign.vbAlignTop);
        if (index < 0)
            return false;

        // The layout leaves a hidden box the height it has, and gives it that when it shows.
        if (!VBVisibility.GetOwn(control))
            control.Height = height;
        Layout(raiseEvents: true, index, height);
        return true;
    }

    internal void Shown()
    {
        if (!raisedInitialResize)
            ResizeClient(raiseEvents: true);
    }

    internal void ResizeClient(bool raiseEvents) => Layout(raiseEvents);

    internal void ResizeForBars(Action? change, Control? preferred, double? position) =>
        Layout(raiseEvents: true, change: change, preferred: preferred, position: position);

    internal bool TryMove(VBPictureBox control, ReadOnlySpan<double> values)
    {
        var index = Array.FindIndex(pictures, picture => picture.Control == control && control.Parent == canvas);
        if (index < 0)
            return false;

        var edge = pictures[index].Edge;
        var side = ThicknessProperty(edge) == VBProperties.WidthProperty;
        var thicknessIndex = side ? 2 : 3;
        double? thickness = values.Length > thicknessIndex ? values[thicknessIndex] : null;
        // #7168: an aligned PictureBox on an ordinary form takes only the thickness supplied to Move.
        // For the right box that is Width, inferred from the measured Move on the left box.
        // #9362 also takes the across-edge position on a shared edge.
        if (SharesEdge(index) && (side || values.Length >= 2))
        {
            if (values.Length is not (2 or 4) || !window.IsVisible || !VBVisibility.GetOwn(control))
                throw SharedEdgeRefusal("Move");
            PlaceAcrossEdge(index, values[side ? 0 : 1], thickness);
        }
        else if (thickness.HasValue)
            Layout(raiseEvents: true, index, thickness);
        return true;
    }

    private void PlaceAcrossEdge(int index, double coordinate, double? thickness = null)
    {
        var (control, edge) = pictures[index];
        var side = ThicknessProperty(edge) == VBProperties.WidthProperty;
        var position = AlignedControlLayout.SavedPosition(edge, side ? Canvas.GetTop(control) : coordinate,
            side ? control.Height : thickness ?? control.Height, side ? coordinate : Canvas.GetLeft(control),
            side ? thickness ?? control.Width : control.Width);
        Layout(raiseEvents: true, index, thickness, preferred: control, position: position);
    }

    private static PropertyClass ThicknessProperty(VBAlign edge) =>
        edge is VBAlign.vbAlignLeft or VBAlign.vbAlignRight ? VBProperties.WidthProperty : VBProperties.HeightProperty;

    private bool SharesEdge(int index) =>
        pictures.Any(entry => entry.Control != pictures[index].Control && entry.Control.Parent == canvas
            && entry.Edge == pictures[index].Edge)
        || BarLayout?.HasBarOn(pictures[index].Edge) == true;

    private static bool IsAlongEdge(VBAlign edge, PropertyClass property) => edge is VBAlign.vbAlignLeft or VBAlign.vbAlignRight
        ? property == VBProperties.HeightProperty || property == VBProperties.TopProperty
        : property == VBProperties.WidthProperty || property == VBProperties.LeftProperty;

    private static VBRunTimeException AlongEdgeRefusal(PropertyClass property) =>
        new(new VBStandardError(387, $"'{property.Name}' property can't be set on this control"));

    private static NotImplementedException SharedEdgeRefusal(string member) =>
        new($"PictureBox.{member} (Align, #9362)");

    internal bool TryAssign(VBPictureBox control, PropertyClass property, object? value)
    {
        var index = Array.FindIndex(pictures, picture => picture.Control == control);
        if (index < 0)
            return false;
        if (control.Parent != canvas)
        {
            // In another box it still can't be moved along its edge (Left of a top one measured, #7857), and nobody makes room for it.
            if (!control.IsInFrame && IsAlongEdge(pictures[index].Edge, property))
                throw AlongEdgeRefusal(property);
            return false;
        }

        if (property == VBProperties.VisibleProperty)
        {
            var visible = (bool)value!;
            // A box already showing keeps its place, inferred in #7168.
            var showing = visible && !VBVisibility.GetOwn(control);
            if (showing && !window.IsVisible && SharesEdge(index))
                throw SharedEdgeRefusal("Visible = True");
            VBVisibility.Set(control, visible);
            Layout(raiseEvents: true, index, preferred: showing ? control : null);
            return true;
        }

        // #7168 infers the same thickness and error 387 rules for a box on a shared edge.
        var thickness = ThicknessProperty(pictures[index].Edge);
        if (property == thickness)
        {
            Layout(raiseEvents: true, index, (double)value!);
            return true;
        }

        // #7168 measured error 387 along the edge and ignored position changes across an edge with one box.
        if (IsAlongEdge(pictures[index].Edge, property))
            throw AlongEdgeRefusal(property);

        var vertical = thickness == VBProperties.WidthProperty;
        var acrossEdge = property == (vertical ? VBProperties.LeftProperty : VBProperties.TopProperty);
        if (acrossEdge && SharesEdge(index))
        {
            if (!window.IsVisible || !VBVisibility.GetOwn(control))
                throw SharedEdgeRefusal(property.Name);
            PlaceAcrossEdge(index, (double)value!);
        }
        return acrossEdge;
    }

    // Where the window stays on its pixel, Left and the rest read as before (measured, #7857).
    private static double Kept(double old, double now) => Math.Round(old) == Math.Round(now) ? old : now;

    /// <summary>
    /// An aligned box has gone into another container or come back to the form. The others share the room within the statement, with a Resize for each that gets another size.
    /// The one that comes back takes its place by the Left and Top it has kept (measured, #7857).
    /// </summary>
    internal void ContainerChanged(VBPictureBox control)
    {
        if (Array.Exists(pictures, picture => picture.Control == control))
            Layout(raiseEvents: true, preferred: control.Parent == canvas ? control : null);
    }

    private void Layout(bool raiseEvents, int assigned = -1, double? thickness = null, Action? change = null,
        Control? preferred = null, double? position = null)
    {
        // Container keeps Align but the form can only lay out the PictureBoxes it currently holds (#7857).
        var active = pictures.Where(entry => entry.Control.Parent == canvas).ToArray();
        if (active.Length == 0)
        {
            if (BarLayout is { IsActive: true } bars)
                bars.PlacePictureBox(null, null, change, preferred, position);
            return;
        }

        var box = assigned >= 0 ? pictures[assigned].Control : null;
        var previous = active.ToDictionary(entry => (Control)entry.Control,
            entry => new Size(entry.Control.Width, entry.Control.Height));
        AlignedControlLayout.Entry[] entries;
        var toolbarLayout = BarLayout ?? FormToolbarLayout.Of(active[0].Control);
        if (toolbarLayout is { IsActive: true })
            entries = toolbarLayout.PlacePictureBox(box, thickness, change, preferred, position)
                .Where(entry => previous.ContainsKey(entry.Control)).ToArray();
        else
        {
            var client = new Size(ControlPositions.ClientPixels(window, false, menu), ControlPositions.ClientPixels(window, true, menu));
            entries = AlignedControlLayout.OrderOnForm(active.Select(entry =>
            {
                var (control, edge) = entry;
                // In whole pixels, while the box goes on reading the twips it was given: beside a Height of 500 the next one is at 495 (measured, #7857).
                var size = Math.Round(control == box && thickness is { } sizeAssigned ? sizeAssigned
                    : ThicknessProperty(edge) == VBProperties.WidthProperty ? control.Width : control.Height);
                // #7168 infers that a box saved hidden on a shared edge takes no space, as a box hidden later does.
                return new AlignedControlLayout.Entry(control, edge, VBVisibility.GetOwn(control), size);
            }), preferred, position);
            var bounds = new Rect[entries.Length];
            AlignedControlLayout.Place(client, entries, bounds, resizeHidden: true, repositionHiddenVertical: true);
            for (var i = 0; i < entries.Length; i++)
            {
                var (control, edge, _, _) = entries[i];
                var side = ThicknessProperty(edge) == VBProperties.WidthProperty;
                var own = control == box && thickness is { } given ? given : side ? control.Width : control.Height;
                ((VBPictureBox)control).SetAlignedBounds(new Rect(Kept(Canvas.GetLeft(control), bounds[i].X), Kept(Canvas.GetTop(control), bounds[i].Y),
                    side ? own : Kept(control.Width, bounds[i].Width), side ? Kept(control.Height, bounds[i].Height) : own));
            }
        }

        if (!raiseEvents || entries.Length == 0)
            return;

        // The box that's assigned to raises one Resize where the form gives it another length, in its turn, and one at the end for its new thickness (measured, #9131).
        var resized = new bool[entries.Length];
        var thicker = false;
        for (var i = 0; i < entries.Length; i++)
        {
            var (control, edge, _, _) = entries[i];
            var old = previous[control];
            var newSize = new Size(control.Width, control.Height);
            if (control != box)
                resized[i] = newSize != old;
            else if (ThicknessProperty(edge) == VBProperties.WidthProperty)
                (thicker, resized[i]) = (newSize.Width != old.Width, newSize.Height != old.Height);
            else
                (thicker, resized[i]) = (newSize.Height != old.Height, newSize.Width != old.Width);
        }

        var initialResize = !raisedInitialResize;
        raisedInitialResize = true;
        for (var start = 0; start < entries.Length;)
        {
            var end = start + 1;
            while (end < entries.Length && entries[end].Edge == entries[start].Edge)
                end++;

            // The visible left box resized before the hidden one in FormS's second run (#7168).
            RaiseResize(start, end, visible: true);
            RaiseResize(start, end, visible: false);
            start = end;
        }

        if (thicker)
            box!.ExecuteSub(RuntimePaint.ResizeEvent);

        void RaiseResize(int start, int end, bool visible)
        {
            for (var i = start; i < end; i++)
                if (entries[i].Visible == visible && (initialResize || resized[i]))
                    entries[i].Control.ExecuteSub(RuntimePaint.ResizeEvent);
        }
    }
}
