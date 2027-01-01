using Avalonia.Controls;
using HexIDE.Runtime.BuiltinControls;
using static HexIDE.Runtime.Components.VBProperties;

namespace HexIDE.Runtime.Components.InBox;

// Runtime template only. The designer still carries Animation's saved block.
internal sealed class AnimationComponentClass : ComponentBaseClass
{
    private AnimationComponentClass() : base([TabIndexProperty, TabStopProperty, ToolTipTextProperty]) { }

    internal static AnimationComponentClass Instance { get; } = new();
    public override string Name => "Animation";
    public override string VBTypeName => "MSComCtl2.Animation";

    protected override Control InstantiateInternal(ComponentInstance instance) => new VBAnimation();
}
