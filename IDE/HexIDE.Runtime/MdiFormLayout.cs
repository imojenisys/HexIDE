using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Running;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime;

internal sealed class MdiFormLayout(Window window, Menu menu, MdiWorkspace workspace,
    IReadOnlyList<(Control Control, VBAlign Edge, double Position)> reversedFileOrder, int sidePictures)
{
    // #7168 measured edge order for Show and form resizes. The assignment checks still use reversed file order.
    // rc, rc2 and rd measured the order within an edge. Hidden boxes follow the stack order by inference.
    private readonly (Control Control, VBAlign Edge, double Position)[] controls = reversedFileOrder
        .OrderBy(entry => entry.Edge).ThenBy(entry => entry.Position).ToArray();

    private readonly HashSet<VBAlign> sharedEdges = reversedFileOrder.GroupBy(entry => entry.Edge)
        .Where(edge => edge.Count() > 1).Select(edge => edge.Key).ToHashSet();

    private readonly VBPictureBox? rightBox = reversedFileOrder.Where(entry => entry.Edge == VBAlign.vbAlignRight)
        .Select(entry => entry.Control).OfType<VBPictureBox>().FirstOrDefault();

    internal bool HasRightPictureBox => rightBox is not null;
    internal bool HasSidePictureResize => sidePictures > 0;
    private bool initialPictureResizesRaised;
    private bool firstFormResize;
    internal bool AwaitingRestoreActivation { get; set; }
    internal Size AppliedWindowSize { get; private set; }

    internal static bool ScrollBarsEnabled(ComponentInstance root) =>
        VBLoader.RawNumber(root, "ScrollBars") != 0
        && !root.UnknownRawProperties.Any(property => property.Name.Equals("ScrollBars", StringComparison.OrdinalIgnoreCase)
            && property.Lines.Any(line => line[(line.IndexOf('=') + 1)..].Split('\'')[0].Trim()
                .Equals("False", StringComparison.OrdinalIgnoreCase)));

    internal static VBAlign SavedEdge(ComponentInstance component)
    {
        if (component.BaseClass is not StatusBarComponentClass)
            return component.GetPropertyOrDefault(VBProperties.AlignProperty);
        if (component.TryGetProperty(VBProperties.AlignProperty, out var edge))
            return edge;
        // st0 in the MDI alignment oracle loads on top. An unreadable saved Align still refuses.
        return component.UnknownRawProperties.Any(property => property.Name.Equals("Align", StringComparison.OrdinalIgnoreCase))
            ? VBAlign.vbNone : VBAlign.vbAlignTop;
    }

    private static bool Side(VBAlign edge) => edge is VBAlign.vbAlignLeft or VBAlign.vbAlignRight;

    // #7725: right stacks are ordered by saved Left, from the outside in. Stable sorting keeps the reverse file
    // order for the measured left-edge tie.
    internal static double SavedPosition(ComponentInstance component, VBAlign edge) =>
        edge == VBAlign.vbAlignRight && component.BaseClass is PictureBoxComponentClass
            ? -component.GetPropertyOrDefault(VBProperties.LeftProperty)
            : AlignedControlLayout.SavedPosition(component, edge);

    private static bool EmptyVisiblePicture(ComponentInstance picture) =>
        picture.GetPropertyOrDefault(VBProperties.VisibleProperty)
        && !picture.GetPropertyOrDefault(VBProperties.AutoSizeProperty)
        && !picture.IsControlArrayElement && picture.ContainedControls.Count == 0 && picture.PreservedChildSubtrees.Count == 0;

    internal static int SidePictureCount(FormDefinition definition)
    {
        var root = VBLoader.FormComponentOf(definition);
        var pictures = definition.Components.Where(component => component.BaseClass is PictureBoxComponentClass).ToArray();
        var sides = pictures.Count(picture => Side(SavedEdge(picture)));
        if (sides == 0 || !pictures.All(EmptyVisiblePicture) || root.PreservedChildSubtrees.Count != 0
            || definition.Components.Any(component => !ReferenceEquals(component, root)
                && component.BaseClass is not (PictureBoxComponentClass or MenuComponentClass or TimerComponentClass
                    or CommonDialogComponentClass or ImageListComponentClass)))
            return 0;
        return pictures.Length == sides || sides == 1 && pictures.Length == 3
            && pictures.Count(picture => SavedEdge(picture) == VBAlign.vbAlignTop) == 1
            && pictures.Count(picture => SavedEdge(picture) == VBAlign.vbAlignBottom) == 1 ? sides : 0;
    }

    // VB6 SP6, native and p-code: docs/vb6-fidelity-oracle/an-mdi-form-with-a-menu-and-aligned-pictureboxes.md.
    internal static void CheckControls(FormDefinition definition, ComponentInstance root)
    {
        var edges = new Dictionary<VBAlign, List<(IComponentClass Type, double Position, string? ToolbarArray)>>();
        var pictures = new List<ComponentInstance>();
        var hasWindowList = false;
        foreach (var component in definition.Components)
        {
            foreach (var block in component.PreservedChildSubtrees)
            {
                var begin = block.Text.AsSpan().TrimStart();
                var end = begin.IndexOfAny('\r', '\n');
                var type = (end < 0 ? begin : begin[..end]).ToString().Split((char[]?)null,
                    StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(1) ?? component.VBTypeName;
                if (!ReferenceEquals(component, root))
                {
                    if (IsInsideAlignedPictureBox(component))
                        continue;
                    throw MDIFormRunRefusal.For(RefusedShape(type, component));
                }

                if (!type.Equals(ToolbarComponentClass.Instance.VBTypeName, StringComparison.OrdinalIgnoreCase))
                {
                    var (carried, _) = new VbFrmFormatDeserializer().Deserialize(block.Text);
                    var align = carried.PropertyAssignments.LastOrDefault(property =>
                        property.Key.Equals("Align", StringComparison.OrdinalIgnoreCase)).Value;
                    // VB6 allows only aligned controls and controls invisible at run time directly on an MDI form.
                    // A VB6-saved block with no alignment there is invisible at run time (#7500).
                    if (align is null or 0)
                        continue;
                    throw MDIFormRunRefusal.For(RefusedShape(type, component));
                }

                var (toolbar, _) = new VbFrmFormatDeserializer().Deserialize(block.Text);
                var properties = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                foreach (var (name, value) in toolbar.PropertyAssignments)
                    properties[name] = value;
                if (toolbar.SubComponents.Any(child => child.Type.Equals("VB.Label", StringComparison.OrdinalIgnoreCase)
                    || child.Type.Equals("VB.Image", StringComparison.OrdinalIgnoreCase)
                    || child.Type.Equals("VB.Line", StringComparison.OrdinalIgnoreCase)
                    || child.Type.Equals("VB.Shape", StringComparison.OrdinalIgnoreCase)))
                    throw MDIFormRunRefusal.For("MDIForm (Toolbar hosting controls)");
                var inArray = properties.ContainsKey("Index");
                if (inArray && toolbar.SubComponents.Count > 0)
                    throw MDIFormRunRefusal.For("MDIForm (Toolbar in a control array)");
                var savedAlign = properties.GetValueOrDefault("Align", 0);
                if (savedAlign is 2 && toolbar.SubComponents.Count > 0)
                    throw MDIFormRunRefusal.For("MDIForm (Toolbar hosting controls)");
                if (savedAlign is not int toolbarAlign || toolbarAlign is not (1 or 2))
                    throw MDIFormRunRefusal.For($"MDIForm (Toolbar Align {savedAlign})");
                var hasButtons = properties.GetValueOrDefault("Buttons") is Dictionary<string, object> buttons
                    && buttons.GetValueOrDefault("NumButtons") is int count && count > 0;
                var style = properties.GetValueOrDefault("Style", 0);
                if (!hasButtons && style is not 0)
                {
                    if (style is not 1)
                        throw MDIFormRunRefusal.For($"MDIForm (empty Toolbar Style {style})");
                    // #7268's additional button heights were measured on ordinary forms only.
                    if (properties.GetValueOrDefault("ButtonHeight") is not (582 or 1005))
                        throw MDIFormRunRefusal.For("MDIForm (empty Toolbar Style 1)", 7268);
                }
                var toolbarEdge = (VBAlign)toolbarAlign;
                CheckEdge(toolbarEdge, ToolbarComponentClass.Instance,
                    AlignedControlLayout.SavedPosition(toolbarEdge, SavedPixels("Top"), SavedPixels("Height"), 0, 0),
                    properties.GetValueOrDefault("Visible") is not 0, inArray ? toolbar.Name : null);

                double SavedPixels(string name) => properties.GetValueOrDefault(name) switch
                {
                    int twips => twips / VBScaleModeExtensions.PixelToTwips,
                    double twips => twips / VBScaleModeExtensions.PixelToTwips,
                    _ => 0,
                };
            }

            switch (component.BaseClass)
            {
                case MDIFormRootClass:
                    continue;
                case MenuComponentClass:
                    if (component.GetPropertyOrDefault(VBProperties.WindowListProperty))
                    {
                        if (hasWindowList || !VBLoader.TopLevelMenus(definition).Contains(component))
                            throw MDIFormRunRefusal.For("Menu.WindowList (MDI form)");
                        hasWindowList = true;
                    }
                    continue;
                case TimerComponentClass or CommonDialogComponentClass or ImageListComponentClass:
                    continue;
                case PictureBoxComponentClass when ReferenceEquals(component.Container, root) || component.Container is null:
                case StatusBarComponentClass when ReferenceEquals(component.Container, root) || component.Container is null:
                    break;
                default:
                    // A project control whose .ctl didn't load is a placeholder for the same type (#7534).
                    if (component.BaseClass is not (UserControlComponentClass or PlaceholderComponentClass)
                        && component.GetPropertyOrDefault(VBProperties.AlignProperty) == VBAlign.vbNone
                        && VBLoader.RawNumber(component, "Align") is null or 0
                        && IsInsideAlignedPictureBox(component.Container))
                        continue;
                    var name = component.Container is null || ReferenceEquals(component.Container, root)
                        ? component.BaseClass.Name : ClassName(component);
                    throw MDIFormRunRefusal.For(RefusedShape(name, component.Container));
            }

            var edge = SavedEdge(component);
            if (component.BaseClass is StatusBarComponentClass)
            {
                if (edge is not (VBAlign.vbAlignTop or VBAlign.vbAlignBottom or VBAlign.vbAlignLeft or VBAlign.vbAlignRight))
                    throw MDIFormRunRefusal.For($"MDIForm (StatusBar Align {(int)edge})");
            }
            else if (edge is not (VBAlign.vbAlignTop or VBAlign.vbAlignBottom or VBAlign.vbAlignLeft or VBAlign.vbAlignRight))
                throw MDIFormRunRefusal.For($"MDIForm (PictureBox Align {(int)edge})");
            else if (edge == VBAlign.vbAlignRight && component.IsControlArrayElement)
                throw MDIFormRunRefusal.For("MDIForm (aligned PictureBox array on the right edge)");

            if (component.BaseClass is PictureBoxComponentClass)
                pictures.Add(component);
            CheckEdge(edge, component.BaseClass, SavedPosition(component, edge),
                component.GetPropertyOrDefault(VBProperties.VisibleProperty));
        }

        var sidePictures = pictures.Count(picture => Side(SavedEdge(picture)));
        var hasRightPicture = pictures.Any(picture => SavedEdge(picture) == VBAlign.vbAlignRight);
        if (sidePictures >= 2)
        {
            if (sidePictures != 2 || pictures.Count != 2 || SidePictureCount(definition) != 2
                || definition.Components.Count != 3)
                throw MDIFormRunRefusal.For("MDIForm (PictureBox.Align)");
            if ((VBLoader.RawNumber(root, "WindowState") ?? 0) != 0)
                throw MDIFormRunRefusal.For("MDIForm (WindowState)");
        }
        else if (hasRightPicture)
        {
            if (edges.ContainsKey(VBAlign.vbAlignLeft))
                throw MDIFormRunRefusal.For("MDIForm (aligned controls on the left and right edges)");
            var savedState = VBLoader.RawNumber(root, "WindowState") ?? 0;
            if (savedState != 0 && (pictures.Count != 1 || savedState is not (1 or 2)))
                throw RightBoxRefusal("saved WindowState");
            // #7495 ta, tb and tc: all three boxes, in either saved order, or just the right box.
            var savedOrder = pictures.Select(SavedEdge).ToArray();
            if (edges.Count != pictures.Count || edges.Values.Any(stack => stack.Count != 1)
                || savedOrder is not ([VBAlign.vbAlignRight]
                or [VBAlign.vbAlignRight, VBAlign.vbAlignBottom, VBAlign.vbAlignTop]
                or [VBAlign.vbAlignTop, VBAlign.vbAlignBottom, VBAlign.vbAlignRight]))
                throw RightBoxRefusal("PictureBox", "layout");
            foreach (var picture in pictures)
            {
                if (picture.GetPropertyOrDefault(VBProperties.AutoSizeProperty))
                    throw RightBoxRefusal("PictureBox", "AutoSize");
                if (!picture.GetPropertyOrDefault(VBProperties.VisibleProperty))
                    throw RightBoxRefusal("PictureBox", "Visible");
                if (picture.IsControlArrayElement)
                    throw RightBoxRefusal("PictureBox", "array");
                if (picture.ContainedControls.Count != 0 || picture.PreservedChildSubtrees.Count != 0)
                    throw RightBoxRefusal("PictureBox", "contents");
            }
            if (root.PreservedChildSubtrees.Count != 0 || definition.Components.Any(component =>
                    !ReferenceEquals(component, root) && !pictures.Contains(component)
                    && component.BaseClass is not (MenuComponentClass or TimerComponentClass or CommonDialogComponentClass
                        or ImageListComponentClass)))
                throw RightBoxRefusal("control", "at load");
        }

        bool IsInsideAlignedPictureBox(ComponentInstance? owner)
        {
            for (var container = owner; container is not null && !ReferenceEquals(container, root);
                container = container.Container)
            {
                if (container.BaseClass is PictureBoxComponentClass
                    && (container.Container is null || ReferenceEquals(container.Container, root)))
                    return container.GetPropertyOrDefault(VBProperties.AlignProperty) != VBAlign.vbNone;
            }
            return false;
        }

        string RefusedShape(string type, ComponentInstance? container) =>
            container is null || ReferenceEquals(container, root)
                ? $"MDIForm ({type})"
                : $"MDIForm ({type} inside {ClassName(container)})";

        static string ClassName(ComponentInstance component)
        {
            var type = component.VBTypeName;
            return type[(type.LastIndexOf('.') + 1)..];
        }

        void CheckEdge(VBAlign edge, IComponentClass type, double position, bool visible, string? toolbarArray = null)
        {
            // rd's hidden PH occupies no space. A PictureBox alone on its edge follows that rule by inference.
            if (!visible && type is not PictureBoxComponentClass)
                throw MDIFormRunRefusal.For("MDIForm (control hidden at load)");

            if (!edges.TryGetValue(edge, out var stack))
                edges.Add(edge, stack = []);
            if (stack.Count > 0)
            {
                if (edge != VBAlign.vbAlignBottom
                    && (type is StatusBarComponentClass || stack.Any(entry => entry.Type is StatusBarComponentClass)))
                {
                    var side = edge switch
                    {
                        VBAlign.vbAlignTop => "top",
                        VBAlign.vbAlignLeft => "left",
                        _ => "right",
                    };
                    throw MDIFormRunRefusal.For($"MDIForm (StatusBar sharing the {side} edge)");
                }
                var pictureStack = Side(edge) && type is PictureBoxComponentClass
                    && stack.All(entry => entry.Type is PictureBoxComponentClass);
                if (edge == VBAlign.vbAlignLeft && !pictureStack)
                    throw MDIFormRunRefusal.For("MDIForm (two aligned controls on the left edge)");
                if (edge == VBAlign.vbAlignRight && !pictureStack)
                    throw MDIFormRunRefusal.For("MDIForm (two aligned controls on the right edge)");
                if (edge == VBAlign.vbAlignBottom
                    && (type is ToolbarComponentClass || stack.Any(entry => entry.Type is ToolbarComponentClass))
                    && (toolbarArray is null || stack.Any(entry => !string.Equals(entry.ToolbarArray, toolbarArray, StringComparison.OrdinalIgnoreCase))))
                    throw MDIFormRunRefusal.For("MDIForm (Toolbar sharing the bottom edge)");
                if (type is StatusBarComponentClass && stack.Any(entry => entry.Type is StatusBarComponentClass))
                    throw MDIFormRunRefusal.For("MDIForm (two StatusBars on the bottom edge)");
                if (!(pictureStack && edge == VBAlign.vbAlignLeft) && stack.Any(entry => entry.Position == position))
                    throw MDIFormRunRefusal.For("MDIForm (aligned controls with the same saved position)");
            }
            stack.Add((type, position, toolbarArray));
        }
    }

    internal static MdiFormLayout? Of(Control control) =>
        RuntimePaint.Form(control)?.Context.MdiLayout;

    internal static MdiFormLayout? OfBar(Control control) =>
        control is VBToolbar or VBStatusBar && Of(control) is { } layout && layout.Contains(control) ? layout : null;

    internal bool Contains(Control control) => controls.Any(entry => entry.Control == control);

    internal bool SharesEdge(Control control) =>
        controls.Any(entry => entry.Control == control && sharedEdges.Contains(entry.Edge));

    // #7495 ta, tb and tc: first Show wraps the menu bar and uses the saved placement.
    internal VBPictureBox[] ResizeClient(bool preserveScrollBars = false, bool windowResize = false)
    {
        if (HasSidePictureResize && windowResize && window.WindowState != WindowState.Normal)
            CheckChange(window, "WindowState", windowResize: true);
        if (ReadsMinimized(window))
            return [];
        var client = ClientSize();
        if (HasSidePictureResize && menu is VBMenuBar bar)
        {
            if (windowResize)
                CheckChange(window, "Form resize", client.Width);
            bar.Rewrap(client.Width);
            client = ClientSize();
            AppliedWindowSize = new Size(WindowPixels(false), WindowPixels(true));
        }
        // #7725 rw1: the saved-minimized box is one pixel taller until its first layout on restore.
        if (rightBox is not null && controls.Length == 1 && !window.IsVisible && window.WindowState == WindowState.Minimized)
            client = client.WithHeight(client.Height + 1);
        // LayoutHeight uses the width when the existing button layout wraps a row.
        foreach (var (control, _, _) in controls)
            if (control is VBToolbar toolbar)
                toolbar.Width = client.Width;
        return Apply(Plan(client, resizeHidden: true), preserveScrollBars);
    }

    internal void BeginFirstFormResize() => firstFormResize = true;

    internal void EndFirstFormResize()
    {
        firstFormResize = false;
        RaiseInitialResize();
    }

    internal bool RaiseInitialResize()
    {
        if (initialPictureResizesRaised || HasSidePictureResize && window.WindowState == WindowState.Minimized)
            return false;
        initialPictureResizesRaised = true;
        RaiseResize(controls.Select(entry => entry.Control).OfType<VBPictureBox>());
        return true;
    }

    internal static void RaiseResize(IEnumerable<VBPictureBox> controls)
    {
        foreach (var control in controls)
            control.ExecuteSub(RuntimePaint.ResizeEvent);
    }

    internal bool TryAssign(VBPictureBox control, PropertyClass property, object? value)
    {
        if ((ControlPositions.IsPosition(property) || property == VBProperties.VisibleProperty)
            && CheckChange(control, property.Name, value as double?))
        {
            if (property == VBProperties.VisibleProperty)
            {
                var visible = (bool)value!;
                var plan = Plan(ClientSize(), changed: control, visibility: visible);
                VBVisibility.Set(control, visible);
                Apply(plan);
            }
            else
            {
                var plan = Plan(ClientSize(), changed: control, thickness: (double)value!);
                Apply(plan);
                if (firstFormResize || workspace.ParentForm.Context.Loading)
                    RaiseInitialResize();
                RaiseResize(plan.Changed);
            }
            return true;
        }
        if (property == VBProperties.TopProperty || property == VBProperties.LeftProperty)
        {
            if (SharesEdge(control))
                throw MDIFormRunRefusal.For($"MDIForm (PictureBox {property.Name} on a shared edge)");
            return false;
        }
        if (property != VBProperties.VisibleProperty && property != VBProperties.WidthProperty && property != VBProperties.HeightProperty)
            return false;
        if (!Contains(control))
            return false;

        if (property == VBProperties.VisibleProperty)
        {
            var visible = (bool)value!;
            if (!ShouldSetVisibility(control, visible, "PictureBox"))
                return true;
            var plan = Plan(ClientSize(), changed: control, visibility: visible);
            if (plan.Changed.Length > 1)
                throw MDIFormRunRefusal.For("MDIForm (PictureBox Visible assignment)");
            VBVisibility.Set(control, visible);
            var resized = Apply(plan);
            RaiseResize(resized);
            return true;
        }

        var planAfterSize = Plan(ClientSize(), changed: control, thickness: (double)value!);
        if (property == VBProperties.HeightProperty && SharesEdge(control)
            && planAfterSize.Changed.All(picture => picture == control))
        {
            RaiseResize(Apply(planAfterSize));
            return true;
        }

        // Step 4 settles the order only when the top at an earlier TabIndex and one left PictureBox resize.
        var top = controls.FirstOrDefault(entry => entry.Edge == VBAlign.vbAlignTop).Control;
        var side = rightBox ?? controls.FirstOrDefault(entry => entry.Edge == VBAlign.vbAlignLeft).Control;
        var resizeOrder = rightBox is null ? reversedFileOrder.Select(entry => entry.Control).OfType<VBPictureBox>()
            .Where(planAfterSize.Changed.Contains) : planAfterSize.Changed;
        if (property != VBProperties.HeightProperty || SharesEdge(control) || control != top || side is not VBPictureBox sideBox
            || !resizeOrder.SequenceEqual(new[] { control, sideBox }))
            throw MDIFormRunRefusal.For($"MDIForm (PictureBox {property.Name} assignment)");

        Apply(planAfterSize);
        RaiseResize([sideBox, control]);
        return true;
    }

    // #7725 records the measured changes and the first-Resize and Load exceptions. A null control is the form.
    internal bool CheckChange(Control? control, string member, double? size = null, int? menuRows = null,
        bool singleMenuVisibility = false, bool windowResize = false)
    {
        var form = control is null || control == window;
        var edge = controls.FirstOrDefault(entry => entry.Control == control).Edge;
        if (!HasSidePictureResize || !form && edge == VBAlign.vbNone)
            return false;
        var legacyLeft = sidePictures == 1 && !HasRightPictureBox;
        if (legacyLeft && control is VBPictureBox && Side(edge) && member == "Move")
            throw MDIFormRunRefusal.For("MDIForm (PictureBox.Move)");
        // Preserve the existing paths for a lone left PictureBox's other members and its horizontal neighbours.
        if (legacyLeft && !form && (!Side(edge) || member is not ("Width" or "Visible")))
            return false;
        if (legacyLeft && form && member == "menu bar height")
            return false;

        var loading = workspace.ParentForm.Context.Loading;
        var beforeShow = loading || !window.IsVisible;
        var early = beforeShow || firstFormResize;
        if (legacyLeft && early)
            return false;
        var normal = window.WindowState == WindowState.Normal;
        var admitsEarly = !early || sidePictures == 1 && (!beforeShow || loading && controls.Length == 1);
        switch (member)
        {
            case "Width" or "Height" or "Form resize" when form && (member == "Form resize" || admitsEarly && (normal || legacyLeft)):
                if (member != "Form resize")
                {
                    var current = WindowPixels(member == "Height");
                    if ((sidePictures == 2 || early) && size <= current || HasRightPictureBox && size == current)
                        break;
                }
                else if (sidePictures == 2 && initialPictureResizesRaised)
                {
                    var widthChange = WindowPixels(false) - AppliedWindowSize.Width;
                    var heightChange = WindowPixels(true) - AppliedWindowSize.Height;
                    if (widthChange < 0 || heightChange < 0 || widthChange > 0 && heightChange > 0)
                        break;
                }
                if (size is { } width && member != "Height" && menu is VBMenuBar { IsVisible: true } bar
                    && bar.RowCount(width: width) != bar.AppliedRows)
                    break;
                return false;
            case "Move" when form && !early && sidePictures == 1 && size is not < 0:
            case "WindowState" when form && sidePictures == 1 && (windowResize
                ? window.WindowState is WindowState.Minimized or WindowState.Maximized : !early):
                return false;
            case "menu bar height" when form && normal && !early && singleMenuVisibility && menuRows is 0 or 1:
                return false;
            case "Width" when control is VBPictureBox && Side(edge) && admitsEarly && size is >= 0
                && normal && VBVisibility.GetOwn(control) && (!early || size > control.Width):
                return true;
            case "Visible" when control is VBPictureBox && Side(edge) && normal && !early:
                return true;
            case "Height" when control is VBPictureBox && edge == VBAlign.vbAlignTop && normal && !early && size is >= 0:
                // ta and tc measured the side Resize followed by the assigned top box's Resize.
                return false;
        }

        if (HasRightPictureBox)
            throw RightBoxRefusal(form ? member : $"PictureBox {member}");
        var feature = form ? member == "Form resize" ? "Width, Height" : member : $"PictureBox.{member}";
        throw MDIFormRunRefusal.For($"MDIForm ({feature})");
    }

    private static MDIFormRunRefusal RightBoxRefusal(string type, string member) =>
        RightBoxRefusal($"{type} {member}");

    private static MDIFormRunRefusal RightBoxRefusal(string member) =>
        MDIFormRunRefusal.For($"MDIForm ({member} with a box on the right edge)");

    internal void SetBarVisible(Control control, bool visible)
    {
        CheckChange(control, "Visible");
        if (!ShouldSetVisibility(control, visible, control is VBToolbar ? "Toolbar" : "StatusBar"))
            return;
        var plan = Plan(ClientSize(), changed: control, visibility: visible);
        VBVisibility.Set(control, visible);
        RaiseResize(Apply(plan));
    }

    private bool ShouldSetVisibility(Control control, bool visible, string type)
    {
        if (!visible || !SharesEdge(control))
            return true;
        if (!VBVisibility.GetOwn(control))
            throw MDIFormRunRefusal.For($"MDIForm ({type} shown again on a shared edge)");
        return false;
    }

    private sealed record PlanResult(Rect Workspace, Rect[] Bounds, VBPictureBox[] Changed);

    // In whole pixels: at a fractional scaling the platform reports an unchanged side up to half a pixel off.
    internal double WindowPixels(bool vertical)
    {
        var size = workspace.ParentForm.ClientExtent;
        return Math.Round(vertical ? size.Height : size.Width);
    }

    internal static bool ReadsMinimized(Window window) =>
        window.IsVisible && window.WindowState == WindowState.Minimized
        && FormRoot.View(window)?.Context.MdiLayout?.HasSidePictureResize == true;

    private Size ClientSize() => new(
        HasSidePictureResize ? WindowPixels(false) : ControlPositions.WindowPixels(window, false),
        Math.Max(0, (HasSidePictureResize ? WindowPixels(true) : ControlPositions.WindowPixels(window, true))
            - (menu.IsVisible ? menu.Height : 0)));

    private PlanResult Plan(Size client, bool resizeHidden = false, Control? changed = null, bool? visibility = null,
        double? thickness = null)
    {
        var entries = controls.Select(entry => new AlignedControlLayout.Entry(entry.Control, entry.Edge,
            entry.Control == changed && visibility is { } visible ? visible : VBVisibility.GetOwn(entry.Control),
            entry.Control == changed && thickness is { } size ? size
                : entry.Control is VBToolbar toolbar ? toolbar.LayoutHeight / 15d
                : entry.Edge is VBAlign.vbAlignLeft or VBAlign.vbAlignRight ? entry.Control.Width : entry.Control.Height)).ToArray();
        var bounds = new Rect[entries.Length];
        var remaining = AlignedControlLayout.Place(client, entries, bounds, resizeHidden, stackHiddenOnEdges: sharedEdges);
        var resized = new List<VBPictureBox>();
        for (var i = 0; i < controls.Length; i++)
        {
            if (controls[i].Control is VBPictureBox picture
                && (bounds[i].Width != picture.Width || bounds[i].Height != picture.Height))
                resized.Add(picture);
        }
        return new PlanResult(remaining, bounds, [.. resized]);
    }

    private VBPictureBox[] Apply(PlanResult plan, bool preserveScrollBars = false)
    {
        for (var i = 0; i < controls.Length; i++)
        {
            var control = controls[i].Control;
            var bounds = plan.Bounds[i];
            if (control is VBPictureBox picture)
                picture.SetAlignedBounds(bounds);
            else
            {
                Canvas.SetLeft(control, bounds.X);
                Canvas.SetTop(control, bounds.Y);
                control.Width = bounds.Width;
                control.Height = bounds.Height;
            }
        }
        workspace.SetArea(plan.Workspace, preserveScrollBars);
        return plan.Changed;
    }
}
