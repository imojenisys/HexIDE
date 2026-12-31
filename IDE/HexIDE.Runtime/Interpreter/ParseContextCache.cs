using System.Runtime.CompilerServices;
using Antlr4.Runtime;
using Antlr4.Runtime.Tree;

namespace HexIDE.Runtime.Interpreter;

// Only syntax belongs here. Weak keys let a replaced module's tree and its cached data go together.
internal static class ParseContextCache
{
    private static readonly ConditionalWeakTable<IParseTree, Text> text = new();
    private static readonly ConditionalWeakTable<ParserRuleContext, VB6Parser.ValueStmtContext[]> values = new();

    internal static string CachedText(this IParseTree context) => ReadText(context).Value;

    private static Text ReadText(IParseTree context) => text.GetValue(context, static c => new Text(c.GetText()));

    // #9176: a plain identifier has the same lookup name in brackets. Source text is still used
    // for dispatch strings, bang keys, diagnostics and the debugger's display.
    internal static string LookupName(this VB6Parser.AmbiguousIdentifierContext context) =>
        ReadText(context).Name;

    internal static string LookupName(this VB6Parser.CertainIdentifierContext context) =>
        ReadText(context).Name;

    /// <summary>What stands before a dot, as it's looked up. With a type character or an index it's no plain name, and finds nothing, as before.</summary>
    internal static string LeadName(this VB6Parser.ICS_S_VariableOrProcedureCallContext context) => ReadText(context).Name;

    internal static string UnbracketName(string name)
    {
        if (name.Length < 3 || name[0] != '[' || name[^1] != ']' || !char.IsLetter(name[1]))
            return name;
        foreach (var character in name.AsSpan(2, name.Length - 3))
            if (!char.IsLetterOrDigit(character) && character != '_')
                return name;
        return name[1..^1];
    }

    internal static VB6Parser.ValueStmtContext[] CachedValues(this ParserRuleContext context) =>
        values.GetValue(context, static c => c.GetRuleContexts<VB6Parser.ValueStmtContext>());

    private sealed record Text(string Value)
    {
        public string Name { get; } = UnbracketName(Value);
    }
}
