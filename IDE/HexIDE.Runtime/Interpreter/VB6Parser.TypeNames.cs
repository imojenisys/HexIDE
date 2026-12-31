using System.Linq;
using HexIDE.Runtime.Interpreter;

// Without a namespace, as the generated parser is.
public partial class VB6Parser
{
    public partial class ComplexTypeContext
    {
        /// <summary><c>As [K]</c> is <c>As K</c> (measured, #9176). It's said here, because a type's name is read in a dozen places.</summary>
        public override string GetText() => ChildCount == 1 && GetChild(0) is AmbiguousIdentifierContext only ? only.LookupName()
            : string.Join('.', ambiguousIdentifier().Select(name => name.LookupName()));
    }
}
