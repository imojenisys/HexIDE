namespace HexIDE.IDE;

/// <summary>Checks whether a form's file format can use an icon chosen in the Properties window.</summary>
public interface IDesignerIconImport
{
    /// <summary>Reports why the format refuses a chosen icon, or <see cref="DesignerIconProblem.None"/>.</summary>
    DesignerIconProblem CheckIconImport(ReadOnlySpan<byte> payload);
}

public enum DesignerIconProblem
{
    None,
    PngImage,
    MissingMask,
    Unreadable,
}
