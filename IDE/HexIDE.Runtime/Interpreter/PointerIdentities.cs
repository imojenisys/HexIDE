using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace HexIDE.Runtime.Interpreter;

// Synthetic identities only: #2622, measured native/p-code in PRs #2624 and #2628.
internal static class PointerIdentities
{
    private sealed record Identity(long Number);
    private sealed class Temporaries
    {
        internal readonly long Integer = Allocate();
        internal readonly long Long = Allocate();
    }

    private static readonly ConditionalWeakTable<object, Identity> identities = new();
    private static readonly ConditionalWeakTable<ExecutionEnvironment, Temporaries> temporaries = new();
    private static long next;

    internal static long Allocate(long size = 1)
    {
        var end = Interlocked.Add(ref next, size);
        if (end > int.MaxValue)
            throw new NotImplementedException("Pointer identity space exhausted (#2622)");
        return end - size + 1;
    }

    internal static long Of(object? key) => key is null ? 0 : identities.GetValue(key, _ => new Identity(Allocate())).Number;

    // #7577, SP6 native and p-code: the two measured temporary shapes reuse storage within the activation.
    internal static long Temporary(ExecutionEnvironment scope, bool isLong)
    {
        var storage = temporaries.GetValue(scope, _ => new Temporaries());
        return isLong ? storage.Long : storage.Integer;
    }

    internal static void CheckArgumentCount(int count)
    {
        if (count == 0)
            throw new VBRunTimeException(VBStandardError.ArgumentNotOptionalOrInvalidPropertyAssignment);
        if (count == 2)
            throw new VBRunTimeException(VBStandardError.WrongNumberOfArgumentsOrInvalidPropertyAssignment);
        if (count != 1)
            throw new NotImplementedException("Unmeasured pointer argument count (#7577)");
    }

    internal static long Record(VbUdt record, int size) =>
        identities.GetValue(record, _ => new Identity(Allocate(size))).Number;

    internal static void KeepRecordIdentity(VbUdt previous, VbUdt replacement)
    {
        // Assigning a Type copies its field bag but keeps the variable's storage.
        if (identities.TryGetValue(previous, out var identity))
            identities.AddOrUpdate(replacement, identity);
    }

    internal static long Target(IByRefTarget target)
    {
        if (target is SlotRef slot)
            return slot.State.VariableIdentity(slot.Location);
        if (target is UdtFieldRef field)
        {
            if (field.FixedStringWidth is not null)
                throw new NotImplementedException("VarPtr of a fixed-string Type field has no fixed offset (#7577)");
            if (field.IsDirectVariableField && VbUdtLayout.ScalarLayout(field.Bag, field.Name) is { } layout)
                return Record(field.Bag, layout.Size) + layout.Offset;
        }
        if (target is not ArrayElementRef element)
            throw new NotImplementedException("VarPtr of this target is unmeasured (#7577)");

        var array = element.Array;
        var type = array.ElementType ?? Vb6Value.ValueType.EmptyVariant;
        if (array.Rank > 1 && type != Vb6Value.ValueType.Long && type != Vb6Value.ValueType.Integer)
            throw new NotImplementedException("VarPtr of this multidimensional array is unmeasured (#7577)");
        var size = array.FixedStringWidth is { } width
            ? array.IsLocalFixedStringArray && width == 3 ? 4 : 0
            : type == Vb6Value.ValueType.UserDefinedType && element.Read().Value is VbUdt record
                ? VbUdtLayout.ScalarLayout(record)?.Size ?? 0
                : VBArray.Vb6ElementBytes(type, elementDefault: null);
        if (size == 0 || array.DeclaredClass is { } declared
            && !declared.Equals("Collection", StringComparison.OrdinalIgnoreCase)
            && !declared.Equals("Object", StringComparison.OrdinalIgnoreCase))
            throw new NotImplementedException("VarPtr array element width is unmeasured (#7577)");

        // #7577: the first subscript varies fastest. A ParamArray has its own Variant cells even when its values alias arguments.
        long offset = 0, length = 1;
        for (var dimension = 1; dimension <= array.Rank; dimension++)
        {
            var lower = array.LowerBound(dimension);
            offset += ((long)element.Index[dimension - 1] - lower) * length;
            length *= (long)array.UpperBound(dimension) - lower + 1;
        }
        var first = identities.GetValue(array.PointerStorage, _ => new Identity(Allocate(length * size))).Number;
        return first + offset * size;
    }
}
