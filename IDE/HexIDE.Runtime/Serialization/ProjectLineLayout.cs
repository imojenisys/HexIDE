using System.Runtime.CompilerServices;
using HexIDE.IO;
using HexIDE.Runtime.ProjectElements;

namespace HexIDE.Runtime.Serialization;

// The provider's read slots stay fixed for the lifetime of the loaded project.
internal sealed class ProjectLineLayout
{
    private static readonly ConditionalWeakTable<ProjectDefinition, ProjectLineLayout> Layouts = new();
    private readonly ConditionalWeakTable<object, RestoredItem> restoredItems = new();

    internal static ProjectLineLayout? Of(ProjectDefinition project) => Layouts.TryGetValue(project, out var layout) ? layout : null;

    internal void RememberFor(ProjectDefinition project)
    {
        Layouts.Add(project, this);
        project.FormAdded += (owner, form) => RememberRestoredItem(owner, form, form.AbsolutePath, SerializedProject.FormKey);
        project.ModuleAdded += (owner, module) => RememberRestoredItem(owner, module, module.AbsolutePath, ProjectSerializer.KeyOf(module.Kind));
    }

    // An added file that was already named in the project can take over its kept line (#2187).
    // Capture that slot when the member joins, before the IDE removes the kept entry.
    private void RememberRestoredItem(ProjectDefinition project, object member, string? path, string key)
    {
        if (path is null || project.ItemLinesDirectory is not { } directory || project.PreservedItemLineSlots.Count == 0)
            return;

        var share = LocalPath.ShareOf(directory);
        string? Comparable(string at)
        {
            try { return LocalPath.ExpandedIfLocal(LocalPath.FullPath(at), share); }
            catch (Exception e) when (e is ArgumentException or IOException) { return null; }
        }

        if (Comparable(path) is not { } absolute)
            return;
        foreach (var (index, slot) in project.PreservedItemLineSlots.OrderBy(entry => entry.Value))
        {
            if ((uint)index >= (uint)project.PreservedItemLines.Count)
                continue;
            var line = project.PreservedItemLines[index];
            if (SerializedProject.ItemLineFile(line) is not { } file || !key.Equals(file.Key, StringComparison.OrdinalIgnoreCase))
                continue;
            var written = SerializedProject.ToHostPath(line.Substring(file.Start, file.Length));
            if (HostFilePath.Comparer.Equals(Comparable(Path.Join(directory, written)), absolute))
            {
                restoredItems.AddOrUpdate(member, new RestoredItem(key, slot));
                return;
            }
        }
    }

    internal int? RestoredSlotOf(ProjectDefinition project, object member, string key) =>
        restoredItems.TryGetValue(member, out var item) && key.Equals(item.Key, StringComparison.OrdinalIgnoreCase)
            && !project.PreservedItemLineSlots.ContainsValue(item.Slot) ? item.Slot : null;

    internal Dictionary<string, (int Slot, string Text)> Scalars { get; } = new(StringComparer.OrdinalIgnoreCase);
    internal List<(string Key, int Slot, string Text)> ShadowedScalars { get; } = new();
    internal Dictionary<VbReference, List<int>> References { get; } = new();
    internal string? UnterminatedLine { get; set; }
    internal bool HasExtensionTail { get; set; }

    internal void RememberScalar(string key, int slot, string line)
    {
        if (Scalars.TryGetValue(key, out var previous))
            ShadowedScalars.Add((key, previous.Slot, previous.Text));
        Scalars[key] = (slot, line);
    }

    internal void RememberReference(VbReference reference, int slot)
    {
        if (!References.TryGetValue(reference, out var slots))
            References.Add(reference, slots = new());
        slots.Add(slot);
    }

    private sealed record RestoredItem(string Key, int Slot);
}
