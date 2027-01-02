using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Components;

// Project designer lists measured on VB6 SP6 (#7573), in the-object-browsers-library-list.md.
// The type-library dump used by VB6FormMembers supplies parameter names and optional flags for Form and UserControl.
internal static class DesignerRootBrowserMembers
{
    internal static InBoxMember AddFormSignature(InBoxMember member) =>
        member.Kind == MemberKind.Method && VB6FormMembers.TryGet(member.Name, out var declaration)
            ? member with { ProjectSignature = Signature(declaration, projectForm: true) } : member;

    internal static IReadOnlyList<InBoxMember> UserControl { get; } =
    [
        .. VB6FormMembers.AllUserControl.Where(member => member.Name != "_Default").Select(UserControlMember)
    ];

    internal static IReadOnlyList<InBoxMember> PropertyPage { get; } =
    [
        .. Properties([
            "ActiveControl", "Controls", "Count", "HasDC", "hDC", "Height", "hWnd", "Image", "Name",
            "SelectedControls", "Width", "Appearance", "AutoRedraw", "BackColor", "Caption", "Changed",
            "ClipControls", "CurrentX", "CurrentY", "DrawMode", "DrawStyle", "DrawWidth", "FillColor",
            "FillStyle", "Font", "FontBold", "FontItalic", "FontName", "FontSize", "FontStrikethru",
            "FontTransparent", "FontUnderline", "ForeColor", "HelpContextID", "KeyPreview", "MouseIcon",
            "MousePointer", "OLEDropMode", "Palette", "PaletteMode", "Picture", "RightToLeft", "ScaleHeight",
            "ScaleLeft", "ScaleMode", "ScaleTop", "ScaleWidth", "Tag"
        ]),
        // The browser probe recorded the method names and kinds. It did not record PropertyPage parameters.
        .. new[] { "Circle", "Cls", "Line", "OLEDrag", "PaintPicture", "PopupMenu", "PSet", "Refresh", "Scale",
            "SetFocus", "ValidateControls", "Point", "ScaleX", "ScaleY", "TextHeight", "TextWidth" }
            .Select(name => BrowserMember(name, MemberKind.Method, $"{MethodKeyword(name)} {name}"))
    ];

    // The MDIForm's project browser list was not measured. Of its declared methods (#6590), list the ones
    // HexIDE runs, including OLEDrag and WhatsThisMode in the cases FormMembers.TryCallOwnCommand handles.
    internal static IReadOnlyList<InBoxMember> MdiForm { get; } =
    [
        .. VB6FormMembers.AllMdiForm.Where(member => member.Name is "Arrange" or "Hide" or "Move" or "OLEDrag"
            or "SetFocus" or "Show" or "ValidateControls" or "WhatsThisMode")
            .Select(member => BrowserMember(member.Name, MemberKind.Method, Signature(member), implemented: true))
    ];

    private static InBoxMember UserControlMember(VB6FormMembers.Member member) => member.IsMethod
        ? BrowserMember(member.Name, MemberKind.Method, Signature(member))
        : BrowserMember(member.Name == "HyperLink" ? "Hyperlink" : member.Name, MemberKind.Property,
            member.Name == "PropertyPages" ? "Property PropertyPages(Integer) As String" : null);

    private static IEnumerable<InBoxMember> Properties(IEnumerable<string> names) =>
        names.Select(name => BrowserMember(name, MemberKind.Property));

    private static InBoxMember BrowserMember(string name, MemberKind kind, string? signature = null, bool implemented = false) =>
        new(name, kind, MemberOrigin.VB6, IsFrmProperty: false, Implemented: implemented)
        {
            BrowserOnly = true,
            ProjectSignature = signature
        };

    private static string Signature(VB6FormMembers.Member member, bool projectForm = false)
    {
        var arguments = member.Parameters.Select(parameter =>
        {
            var text = projectForm ? (member.Name, parameter.Name) switch
            {
                ("PaintPicture", "Picture") => "Picture As StdPicture",
                ("PaintPicture", "X1") => "X1 As Single",
                ("PopupMenu", "Menu") => "Menu As Object",
                _ => parameter.Name,
            } : parameter.Name;
            return parameter.IsOptional ? $"[{text}]" : text;
        });
        return $"{MethodKeyword(member.Name)} {member.Name}({string.Join(", ", arguments)})";
    }

    private static string MethodKeyword(string name) => name is "CanPropertyChange" or "Point" or "ScaleX" or "ScaleY"
        or "TextHeight" or "TextWidth" ? "Function" : "Sub";
}
