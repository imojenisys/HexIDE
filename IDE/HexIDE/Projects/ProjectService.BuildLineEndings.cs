using System.Text;
using HexIDE.IO;
using HexIDE.Runtime.ProjectElements;

namespace HexIDE.Projects;

public partial class ProjectService
{
    BuildLineEndingRepair? IVb6BuildSources.PrepareLineEndingRepair(ProjectDefinition project, string projectFile,
        IReadOnlyList<string> files)
    {
        var changes = new List<(string Path, string Lands, byte[] Before, byte[] After)>();
        foreach (var path in files)
        {
            try
            {
                if (Landing(path) is not { } lands)
                    continue;
                var before = RegularFile.ReadAllBytes(lands);
                // In UTF-16 a line end is two bytes, so putting one byte in would ruin the file. VB6 reads no such file, and no source has a 0 byte.
                if (before.AsSpan().Contains((byte)0))
                    continue;
                // CR and LF have the same byte values in these source encodings. Keep the BOM, code page and every other byte.
                var after = Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(before)
                    .Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\r\n"));
                if (!before.AsSpan().SequenceEqual(after))
                    changes.Add((path, lands, before, after));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The file cannot be saved, so it isn't one of the files offered for repair.
            }
        }

        // A Yes must be able to repair at least the file that explained the failure.
        if (changes.Count == 0 || !HostFilePath.Comparer.Equals(changes[0].Path, files[0]))
            return null;
        return new BuildLineEndingRepair([.. changes.Select(change => change.Path)], () =>
        {
            foreach (var change in changes)
                Check(change.Path, change.Lands, change.Before);
            foreach (var (path, lands, before, after) in changes)
                AtomicWriteSource(path, null, after, path, null, beforeReplace: () => Check(path, lands, before));
        });

        string? Landing(string path)
        {
            // A toolchain names the files, and an add-in can bring one. Only the project's own are written.
            if (project.AbsolutePath != projectFile || !projectManager.LoadedProjects.Contains(project)
                || !Path.IsPathFullyQualified(path) || !IsOfProject(path)
                || Path.GetDirectoryName(projectFile) is not { } folder
                || ProjectPathReach.Of(path) is ProjectPathReach.Refusal.Device or ProjectPathReach.Refusal.Stream
                || ConfinedPath.Resolve(path, LocalPath.ShareOf(folder)) is not { Stays: true } walked)
                return null;
            var (destination, lands) = (new Destination(project, path), walked.Path);
            // A source name can be a link to a companion or some other kind of file.
            if (!string.Equals(Path.GetExtension(path), Path.GetExtension(lands), StringComparison.OrdinalIgnoreCase))
                return null;
            var own = HostFilePath.Comparer.Equals(path, projectFile);
            if (own && (!project.Offers.WritesProjectFile || NotLocal(destination, [destination])
                    || Unapproved(destination, [destination], (_, _) => false, out _).Count > 0)
                || !own && OutsideOf(folder, folder, path, isReplaced: null)
                    .Any(target => target.Leaves || !outsideSaves.Allows(projectFile, target.Target)))
                return null;
            if ((File.GetAttributes(lands) & FileAttributes.ReadOnly) != 0)
                return null;
            WriteAccess.ThrowIfDenied(lands);
            WriteAccess.ThrowIfDenied(Path.GetDirectoryName(lands)!);
            return lands;
        }

        bool IsOfProject(string path) =>
            HostFilePath.Comparer.Equals(path, projectFile)
            || project.Forms.Select(form => form.AbsolutePath).Concat(project.Modules.Select(module => module.AbsolutePath))
                .Any(member => member is not null && HostFilePath.Comparer.Equals(LocalPath.FullPath(member), path));

        void Check(string path, string lands, byte[] before)
        {
            if (!HostFilePath.Comparer.Equals(Landing(path), lands)
                || !RegularFile.ReadAllBytes(lands).AsSpan().SequenceEqual(before))
                throw RefusalOf(path);
        }
    }
}
