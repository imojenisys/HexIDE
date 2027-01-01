using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.AvaloniaInterop;

// Container is the object owning the placement canvas; Parent is always the form (#2064, native and p-code).
internal static class ContainerMembers
{
    private sealed record Owner(Vb6Value Value);
    private static readonly ConditionalWeakTable<Canvas, Owner> Containers = new();

    private static readonly ConditionalWeakTable<VbObject, Canvas> FormHosts = new();
    [ThreadStatic] private static Control? keepingFocus;

    // Reparenting takes native focus away while the control is detached. A control moving in from the form still
    // has VB's focus throughout (#7857).
    internal static bool KeepsFocus(FocusChangedEventArgs change) =>
        keepingFocus is { } control && (change.OldFocusedElement == control || change.NewFocusedElement == control);

    public static void Register(Canvas host, Vb6Value owner)
    {
        Containers.AddOrUpdate(host, new Owner(owner));
        if (owner.Value is VbObject form)
            FormHosts.AddOrUpdate(form, host);
    }

    // #7569 measured moving a CommandButton into a Frame through CallByName.
    // #7857 measures the shared Set operation in a-controls-container-set-at-run-time.md.
    internal static bool TrySet(Control control, Vb6Value value)
    {
        var from = control.Parent;
        Move(control, value);
        // The Resize of the form's other aligned boxes comes within the statement, and the focus events after it (measured, #7857).
        if (control is VBPictureBox box && box.Parent != from)
            FormPictureBoxLayout.Of(box)?.ContainerChanged(box);
        return true;
    }

    private static void Move(Control control, Vb6Value value)
    {
        VBProps.RefuseIfRemoved(control);
        UserControlContainers.CheckRightBoxContainerChange(control, value);
        if (!HasContainer(control))
            throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
        if (control.Parent is not Canvas old || !FormControls.TryOf(control, out var controls) || controls.Form is not { } form)
            throw Refused("from this host");

        var target = value.Value is VBUserControl.RootObject root ? root.Owner : value.Value;
        var ownRoot = ReferenceEquals(form, target) || form.UserControlHost is { } own && ReferenceEquals(own, target);
        var destination = ownRoot ? null : target as Control;
        if (!ownRoot && (destination is null || IsInside(destination, control)
            || !FormControls.TryOf(destination, out var destinationControls) || controls != destinationControls))
            throw new VBRunTimeException(VBStandardError.InvalidObjectUse);

        var toolbar = destination as VBToolbar;
        var host = ownRoot ? FormHosts.GetValue(form, _ => throw Refused("onto this form")) : destination switch
        {
            VBFrame { ChildHost: { } inner } => inner,
            VBPictureBox { ChildHost: { } inner } => inner,
            VBSSTab tab => tab.ChildHost,
            VBUserControl uc when UserControlMembers.IsContainer(uc) => uc.ContainerHost,
            VBToolbar bar => bar.ChildHost,
            _ => throw new VBRunTimeException(VBStandardError.InvalidObjectUse),
        };

        if (form.FormWindow is MdiChildFrame || FormRoot.View(form.FormWindow)?.Context.IsMdiForm == true)
            throw Refused("on an MDI form");
        if (control is VBToolbar { Align: not 0, HasMeasuredSideLayout: true } sideBar && destination is VBUserControl)
            sideBar.RefuseUnmeasuredLayoutChange();
        if (control is VBToolbar { Align: not 0 } or VBStatusBar { Align: not 0 })
            throw Refused("of an aligned Toolbar or StatusBar");
        // A UserControl of the project takes one, as it did before #7857, with its place kept as any other control's is (#1631).
        if (control is VBStatusBar && host != old && destination is not VBUserControl)
            throw Refused("of an unaligned StatusBar");
        if (control is VBUserControl && destination is VBUserControl)
            throw Refused("of a UserControl into another UserControl");
        if (toolbar is { Buttons.Items.Count: > 0 })
            throw Refused("into a Toolbar with buttons");

        var declaring = ControlEvents.DeclaringRoot(control) ?? controls.DeclaringRoot;
        var events = ControlEvents.ContextOf(declaring)?.Events;

        var windowless = ControlStacking.IsWindowless(control);
        if (windowless && control is not (VBLabel or VBLine or VBShape) && host is not null
            && host.Children.Any(other => other != control && ControlStacking.IsWindowless(other)))
            throw Refused("with unmeasured windowless stacking");

        var oldOwner = OwnerOf(old);
        var focus = TopLevel.GetTopLevel(control)?.FocusManager?.GetFocusedElement() as Control;
        var movingFocus = focus is not null && (focus == control || control.IsLogicalAncestorOf(focus)) ? focus : null;
        // One that's in the moving control keeps the focus, and no event tells of it (measured, #7857).
        var isInside = movingFocus is not null && movingFocus != control && VBFormRuntime.FindControl(control, movingFocus) is not null;
        if (movingFocus is not null && (!isInside && oldOwner is Control and not (VBPictureBox or VBFrame or VBUserControl)
            || destination is { IsEffectivelyVisible: false } or { IsEffectivelyEnabled: false }))
            throw Refused("with focus in this placement");
        var givesFocus = movingFocus is not null && !isInside && oldOwner is Control;

        if (host == old)
        {
            // Its own container again takes the focus from it as leaving it does (measured, #7857).
            using var together = events?.Posting();
            if (givesFocus)
                GiveFocus((Control)oldOwner!);
            PutInOrder(control, old, windowless);
            return;
        }

        if (host is null)
        {
            host = toolbar!.CreateRuntimeHost();
            Register(host, new Vb6Value(toolbar));
        }
        if (declaring is not null)
            ControlEvents.RegisterDeclaringRoot(control, declaring);
        using var posting = events?.Posting();
        if (givesFocus)
            GiveFocus((Control)oldOwner!);
        var wasKeepingFocus = keepingFocus;
        if (!givesFocus)
            keepingFocus = movingFocus ?? keepingFocus;
        try
        {
            old.Children.Remove(control);
            UserControlContainers.Register(control, destination);
            if (control is VBLine line)
                line.UseTwips();
            controls.ContainerChanged(control, destination);
            PutInOrder(control, host, windowless);
            host.Children.Add(control);
            if (!givesFocus)
                movingFocus?.Focus();
        }
        finally
        {
            keepingFocus = wasKeepingFocus;
        }
        old.InvalidateVisual();
    }

    private static void GiveFocus(Control container)
    {
        if (container is VBFrame frame)
            frame.TakeContainerFocus();
        else
            container.Focus();
    }

    private static void PutInOrder(Control control, Canvas host, bool windowless)
    {
        if (windowless)
            ControlStacking.PlaceUnder(control, windowless, host);
        else
            // In front of what is there (measured, a-controls-container-set-at-run-time.md, and by ContainedControls, #9085).
            ControlStacking.PlaceOver(control, windowless, host);
    }

    internal static bool HasContainer(Control control) =>
        control is not (VBTimer or VBCommonDialog or VBImageList) && !MenuMembers.IsMenu(control) && !UserControlMembers.IsInvisibleAtRuntime(control);

    internal static bool IsName(string member) => member.Equals("Container", StringComparison.OrdinalIgnoreCase);

    internal static void RefuseAbsent(Vb6Value reference, string member)
    {
        if (!IsName(member) || reference.Value is not (VBWinsock or VBCommonDialog or VBImageList or VBTimer))
            return;
        // #9427: late binding asks whether the member exists before inspecting or coercing the assigned value.
        if (ExpressionExecutor.IsLateBoundMemberRead(reference))
        {
            VBProps.RefuseIfRemoved((Control)reference.Value);
            throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
        }
        // Container is absent: VB6 SP6, native and p-code, #4516 (oracle PR #4508), in a Variant too (2026-12-26, #9011).
        if (reference.Value is VBCommonDialog)
            throw new VBMethodOrDataMemberNotFoundException(member, reference.Type);
    }

    private static bool IsInside(Control destination, Control moving)
    {
        // During Form_Load a container's child Canvas may not have joined the logical tree.
        for (Control? current = destination; current is not null; current = current.Parent is Canvas host ? OwnerOf(host) as Control : null)
            if (ReferenceEquals(current, moving))
                return true;
        return false;
    }

    private static object? OwnerOf(Canvas host) => Containers.TryGetValue(host, out var owner) ? owner.Value.Value : null;

    private static NotImplementedException Refused(string placement) =>
        new($"Assigning a control's Container {placement} is not implemented (#7857)");

    public static bool TryGet(Control control, string member, out Vb6Value value)
    {
        value = default;
        if (member.Equals("Parent", StringComparison.OrdinalIgnoreCase)
            && FormControls.TryOf(control, out var controls) && controls.Form is { } form)
        {
            value = Vb6Value.NewObject(form);
            return true;
        }
        // The Timer/Data errors are unexplained; menu containment was not measured for #2064.
        if (member.Equals("Container", StringComparison.OrdinalIgnoreCase)
            && control is not VBTimer && !MenuMembers.IsMenu(control)
            && control.Parent is Canvas host && Containers.TryGetValue(host, out var owner))
        {
            value = owner.Value.ViewedAs("Object");
            return true;
        }
        return false;
    }
}
