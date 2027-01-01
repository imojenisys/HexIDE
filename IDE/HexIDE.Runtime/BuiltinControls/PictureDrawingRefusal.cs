using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime.AvaloniaInterop;

namespace HexIDE.Runtime.BuiltinControls;

internal sealed class PictureDrawingRefusal(NotImplementedException refusal)
{
    internal static readonly AttachedProperty<PictureDrawingRefusal?> Property =
        AvaloniaProperty.RegisterAttached<VBProps, Control, PictureDrawingRefusal?>("PictureDrawingRefusal");

    private readonly NotImplementedException error = refusal;
    private bool reported;

    static PictureDrawingRefusal()
    {
        VBVisibility.HiddenProperty.Changed.AddClassHandler<Control>((container, change) =>
        {
            if (change.GetNewValue<bool>())
                return;

            // Showing a VB container restores its opacity. Children with cached drawing commands need another render.
            foreach (var child in container.GetSelfAndVisualDescendants().OfType<Control>())
                if (child.GetValue(Property) is { reported: false })
                    child.InvalidateVisual();
        });
    }

    internal static void Set(Control control, NotImplementedException? refusal)
    {
        if (refusal is null)
            control.ClearValue(Property);
        else
            control.SetValue(Property, new PictureDrawingRefusal(refusal));
    }

    internal static void Report(Control control)
    {
        // Hidden VB containers stay in the visual tree at zero opacity so their children can still run.
        if (control.GetValue(Property) is not { reported: false } drawing || !control.IsEffectivelyVisible
            || control.GetSelfAndVisualAncestors().OfType<Control>().Any(c => c.GetValue(VBVisibility.HiddenProperty)))
            return;
        if (RuntimePaint.Form(control) is not { } form)
            throw drawing.error;

        // Let the run handle the refusal after this render pass, when it can close its window safely.
        drawing.reported = true;
        Dispatcher.UIThread.Post(() => form.Context.ReportDrawingRefusal(drawing.error));
    }
}
