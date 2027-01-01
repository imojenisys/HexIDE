namespace HexIDE.Runtime.Interpreter;

internal readonly record struct EnumDeclaration(PrePass Owner, string LookupName)
{
    internal string Name => Owner.EnumTypeSpelling(LookupName);

    internal string? MemberForDisplay(long value)
    {
        var members = Owner.Enums[LookupName];
        // #8295 chose the first declared alias for a shared value, and the number for an unnamed value. Both are reasoned.
        foreach (var spelling in Owner.EnumMemberSpellings(LookupName))
            if (members.TryGetValue(PrePass.EnumMemberName(spelling), out var number) && number == value)
                return spelling;
        return null;
    }
}
