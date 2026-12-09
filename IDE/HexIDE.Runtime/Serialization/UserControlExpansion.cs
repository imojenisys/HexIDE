using System;
using System.Collections.Generic;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.ProjectElements;

namespace HexIDE.Runtime.Serialization;

internal sealed class UserControlExpansion
{
    internal readonly record struct Limits(int PlacedHeight, int Instances);

    // Count each placed instance, including the one at the root of this expansion.
    internal readonly record struct Size(int Height, int Instances, int EditedDepth = 0, int EditedCopies = 0);

    private static readonly Size OverLimit = new(FormNesting.MaxUserControlHeight + 1, FormNesting.MaxExpandedUserControls + 1);
    private readonly Dictionary<FormDefinition, Size> measured = new(ReferenceEqualityComparer.Instance);

    internal static Limits DefaultLimits(string rootType) => new(
        rootType == "VB.UserControl" ? FormNesting.MaxUserControlHeight - 1 : FormNesting.MaxUserControlHeight,
        FormNesting.MaxExpandedUserControls);

    internal static Limits LimitsForReread(ProjectDefinition project, FormDefinition edited)
    {
        // Model the edited definition as a slot. Each ancestor has a fixed cost plus one copy of the new
        // expansion per slot. A definition's replacement is applied in place, including in already-loaded forms.
        var expansion = new UserControlExpansion();
        expansion.measured.Add(edited, new Size(0, 0, EditedDepth: 1, EditedCopies: 1));
        var limits = DefaultLimits("VB.UserControl");
        foreach (var module in project.Modules)
            if (module.Kind == ModuleKind.UserControl && module.FormPart is { } definition && !ReferenceEquals(definition, edited))
                Constrain(definition, FormNesting.MaxUserControlHeight);
        foreach (var form in project.Forms)
            Constrain(form, FormNesting.MaxUserControlHeight + 1);
        return limits;

        void Constrain(FormDefinition definition, int maxHeight)
        {
            var size = expansion.Measure(definition);
            if (size.EditedCopies == 0)
                return;
            // Measurement includes the ancestor's root. The returned budget excludes the edited root itself.
            var available = FormNesting.MaxExpandedUserControls + 1 - size.Instances;
            limits = new Limits(Math.Min(limits.PlacedHeight, maxHeight - size.EditedDepth),
                Math.Min(limits.Instances, available / size.EditedCopies - 1));
        }
    }

    internal Size Measure(UserControlComponentClass control) => Measure(control.Definition);

    private Size Measure(FormDefinition root)
    {
        if (measured.TryGetValue(root, out var size))
            return size;

        // Walk definitions once, from the leaves up. A reread can see an edited model.
        var active = new HashSet<FormDefinition>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<(FormDefinition Definition, bool Summarize)>();
        pending.Push((root, false));
        while (pending.TryPop(out var item))
        {
            var (definition, summarize) = item;
            if (measured.ContainsKey(definition))
                continue;
            if (summarize)
            {
                measured.Add(definition, SumChildren(definition));
                active.Remove(definition);
            }
            else if (active.Add(definition))
            {
                pending.Push((definition, true));
                foreach (var component in definition.Components)
                    if (component.BaseClass is UserControlComponentClass child && !measured.ContainsKey(child.Definition))
                        pending.Push((child.Definition, false));
            }
        }
        return measured[root];
    }

    private Size SumChildren(FormDefinition definition)
    {
        var height = 1;
        var instances = 1;
        var editedDepth = 0;
        var editedCopies = 0;
        foreach (var component in definition.Components)
        {
            if (component.BaseClass is not UserControlComponentClass child)
                continue;
            if (!measured.TryGetValue(child.Definition, out var size))
                return OverLimit; // The child is already on the current path.
            height = Math.Min(OverLimit.Height, Math.Max(height, size.Height + 1));
            instances = Math.Min(OverLimit.Instances, instances + size.Instances);
            if (size.EditedCopies > 0)
            {
                editedDepth = Math.Min(OverLimit.Height, Math.Max(editedDepth, size.EditedDepth + 1));
                editedCopies = Math.Min(OverLimit.Instances, editedCopies + size.EditedCopies);
            }
        }
        return new Size(height, instances, editedDepth, editedCopies);
    }
}
