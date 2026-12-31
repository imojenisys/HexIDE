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
        Layout(raiseEvents: true);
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

    internal void ResizeForBars(Action? change) => Layout(raiseEvents: true, change: change);

    internal PropertyClass? MoveThicknessProperty(VBPictureBox control, bool includesTop)
    {
        var index = Array.FindIndex(pictures, picture => picture.Control == control && control.Parent == canvas);
        if (index < 0)
            return null;

        var thickness = ThicknessProperty(pictures[index].Edge);
        if (SharesEdge(index) && (thickness == VBProperties.WidthProperty || includesTop))
            throw SharedEdgeRefusal("Move");
        return thickness;
    }

    private static PropertyClass ThicknessProperty(VBAlign edge) =>
        edge is VBAlign.vbAlignLeft or VBAlign.vbAlignRight ? VBProperties.WidthProperty : VBProperties.HeightProperty;

    private bool SharesEdge(int index) =>
        pictures.Any(entry => entry.Control != pictures[index].Control && entry.Control.Parent == canvas
            && entry.Edge == pictures[index].Edge)
        || BarLayout?.HasBarOn(pictures[index].Edge) == true;

    private static NotImplementedException SharedEdgeRefusal(string member) =>
        new($"PictureBox.{member} (Align, #7168)");

    internal bool TryAssign(VBPictureBox control, PropertyClass property, object? value)
    {
        var index = Array.FindIndex(pictures, picture => picture.Control == control && control.Parent == canvas);
        if (index < 0)
            return false;

        if (property == VBProperties.VisibleProperty)
        {
            var visible = (bool)value!;
            // Only a re-show is unsettled: a box already showing keeps its place, inferred in #7168.
            if (visible && SharesEdge(index) && !VBVisibility.GetOwn(control))
                throw SharedEdgeRefusal("Visible = True");
            VBVisibility.Set(control, visible);
            Layout(raiseEvents: true, index);
            return true;
        }

        // #7168 infers the same thickness and error 387 rules for a box on a shared edge.
        var thickness = ThicknessProperty(pictures[index].Edge);
        if (property == thickness)
        {
            Layout(raiseEvents: true, index, (double)value!);
            return true;
        }

        // #7168 measured error 387 along the edge and ignored position changes across it.
        var vertical = thickness == VBProperties.WidthProperty;
        if (property == (vertical ? VBProperties.HeightProperty : VBProperties.WidthProperty)
            || property == (vertical ? VBProperties.TopProperty : VBProperties.LeftProperty))
            throw new VBRunTimeException(new VBStandardError(387, $"'{property.Name}' property can't be set on this control"));

        var acrossEdge = property == (vertical ? VBProperties.LeftProperty : VBProperties.TopProperty);
        if (acrossEdge && SharesEdge(index))
            throw SharedEdgeRefusal(property.Name);
        return acrossEdge;
    }

    private void Layout(bool raiseEvents, int assigned = -1, double? thickness = null, Action? change = null)
    {
        // Container keeps Align but the form can only lay out the PictureBoxes it currently holds (#7857).
        var active = pictures.Where(entry => entry.Control.Parent == canvas).ToArray();
        if (active.Length == 0)
        {
            if (BarLayout is { IsActive: true } bars)
                bars.PlacePictureBox(null, null, change);
            return;
        }
        assigned = assigned < 0 ? -1 : Array.FindIndex(active, entry => entry.Control == pictures[assigned].Control);
        var client = new Size(ControlPositions.ClientPixels(window, false, menu), ControlPositions.ClientPixels(window, true, menu));
        var entries = new AlignedControlLayout.Entry[active.Length];
        var bounds = new Rect[active.Length];
        var resized = new bool[active.Length];
        // The box that's assigned to raises one Resize where the form gives it another length, in its turn, and one at the end for its new thickness (measured, #9131).
        bool relaid = false, thicker = false;
        for (var i = 0; i < active.Length; i++)
        {
            var (control, edge) = active[i];
            var size = i == assigned && thickness is { } sizeAssigned ? sizeAssigned
                : ThicknessProperty(edge) == VBProperties.WidthProperty ? control.Width : control.Height;
            // #7168 infers that a box saved hidden on a shared edge takes no space, as a box hidden later does.
            entries[i] = new AlignedControlLayout.Entry(control, edge, VBVisibility.GetOwn(control), size);
        }

        var toolbarLayout = BarLayout ?? FormToolbarLayout.Of(active[0].Control);
        Size[]? previous = null;
        if (toolbarLayout is { IsActive: true })
        {
            previous = active.Select(entry => new Size(entry.Control.Width, entry.Control.Height)).ToArray();
            toolbarLayout.PlacePictureBox(assigned >= 0 ? active[assigned].Control : null, thickness, change);
            for (var i = 0; i < active.Length; i++)
                bounds[i] = new Rect(new Size(active[i].Control.Width, active[i].Control.Height));
        }
        else
            AlignedControlLayout.Place(client, entries, bounds, resizeHidden: true, repositionHiddenVertical: true);
        for (var i = 0; i < active.Length; i++)
        {
            var control = active[i].Control;
            var old = previous?[i] ?? new Size(control.Width, control.Height);
            resized[i] = bounds[i].Size != old;
            if (i == assigned)
                (thicker, relaid) = ThicknessProperty(active[i].Edge) == VBProperties.WidthProperty
                    ? (bounds[i].Width != old.Width, bounds[i].Height != old.Height)
                    : (bounds[i].Height != old.Height, bounds[i].Width != old.Width);
            if (previous is null)
                control.SetAlignedBounds(bounds[i]);
        }

        if (!raiseEvents)
            return;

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
            entries[assigned].Control.ExecuteSub(RuntimePaint.ResizeEvent);

        void RaiseResize(int start, int end, bool visible)
        {
            for (var i = start; i < end; i++)
                if (entries[i].Visible == visible && (initialResize || (i == assigned ? relaid : resized[i])))
                    entries[i].Control.ExecuteSub(RuntimePaint.ResizeEvent);
        }
    }
}
