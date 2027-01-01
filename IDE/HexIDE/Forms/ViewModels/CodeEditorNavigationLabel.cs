using CommunityToolkit.Mvvm.ComponentModel;
using PropertyChanged.SourceGenerator;

namespace HexIDE.Forms.ViewModels;

// The entry itself stays selected when its display text changes.
internal sealed partial class CodeEditorNavigationLabel(string label) : ObservableObject
{
    [Notify] private string text = label;

    public override string ToString() => Text;
}
