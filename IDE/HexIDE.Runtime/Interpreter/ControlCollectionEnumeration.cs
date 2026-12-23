namespace HexIDE.Runtime.Interpreter;

internal interface IIndexedControlCollection
{
    IEnumerable<Vb6Value> EnumerateByIndex();
}

internal sealed class ControlCollectionModifiedException()
    : VBRunTimeException(new VBStandardError(35606, "Control's collection has been modified"));

internal static class ControlCollectionEnumeration
{
    // #8071: the lists are in VB Index order. Their version detects even an Add followed by Remove.
    // Clear ends the enumeration, including when the item being visited was the last one.
    internal static IEnumerable<Vb6Value> ByIndex<T>(List<T> items, Func<int> clearVersion) where T : ICSharpProxy
    {
        var initialClear = clearVersion();
        using var iterator = items.GetEnumerator();
        while (clearVersion() == initialClear)
        {
            bool moved;
            try
            {
                moved = iterator.MoveNext();
            }
            catch (InvalidOperationException)
            {
                throw new ControlCollectionModifiedException();
            }

            if (!moved)
                yield break;
            yield return new Vb6Value(iterator.Current);
        }
    }
}
