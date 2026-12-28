using System.Globalization;
using VT = HexIDE.Runtime.Interpreter.Vb6Value.ValueType;

namespace HexIDE.Runtime.Interpreter;

// Measured native and p-code: docs/vb6-fidelity-oracle/loadresstring-loadresdata-and-loadrespicture.md (#2626).
// Argument conversions and type 6: https://github.com/hexide-io/HexIDE/issues/9136.
public partial class VB6BuiltIns
{
    internal Func<Win32Resources> ProjectResources { get; set; } = () => new();

    private static void RegisterResources(Dictionary<string, BuiltinFn> d)
    {
        d["LoadResString"] = (self, a, _) =>
        {
            ResourceArguments(a, 1);
            return self.ResourceString(ResourceNumber(a[0]));
        };
        d["LoadResData"] = (self, a, _) =>
        {
            ResourceArguments(a, 2);
            var id = ResourceIdentifier(a[0]);
            var type = ResourceIdentifier(a[1], id);
            // Only numeric 6 reads a string, and it rejects even a name like "#101".
            if (type is (ushort)6)
                return id is ushort number ? self.ResourceString(number) : throw InvalidCall();
            var bytes = self.ResourceBytes(type, id);
            return MakeArray(Vb6Value.ValueType.Byte, bytes.Select(b => new Vb6Value(b)).ToArray());
        };
        d["LoadResPicture"] = (self, a, _) =>
        {
            ResourceArguments(a, 2);
            var id = ResourceIdentifier(a[0]);
            var kind = ResourcePictureKind(a[1]);
            if (kind is < 0 or > 2) throw new VBRunTimeException(VBStandardError.InvalidPictureType);
            var bytes = self.ResourceBytes((ushort)(kind == 0 ? 2 : kind == 1 ? 14 : 12), id);
            var resources = self.ProjectResources();
            return new Vb6Value(kind == 0 ? PanelPicture.FromResourceBitmap(bytes)
                : PanelPicture.FromResourceGroup(bytes, kind == 2, image => resources.Find((ushort)(kind == 1 ? 3 : 1), image)));
        };
    }

    private static void ResourceArguments(IReadOnlyList<Vb6Value> args, int count)
    {
        if (args.Count != count) throw new NotImplementedException("Resource argument count is unmeasured (#2626)");
    }

    private Vb6Value ResourceString(ushort id) => new(ProjectResources().FindString(id) ?? throw ResourceMissing(id));

    private byte[] ResourceBytes(object type, object id)
    {
        object Name(object name)
        {
            if (name is not string text || !text.StartsWith('#')) return name;
            var digits = text.AsSpan(1).TrimStart(' ');
            var end = digits.IndexOfAnyExceptInRange('0', '9');
            if (end >= 0) digits = digits[..end];
            return ushort.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var ordinal)
                ? ordinal : throw ResourceMissing(id);
        }

        var rawType = Name(type);
        if (rawType is (ushort)6) throw ResourceMissing(id); // "#6" cannot read a raw string block.
        return ProjectResources().Find(rawType, Name(id)) ?? throw ResourceMissing(id);
    }

    private static int ResourcePictureKind(Vb6Value value)
    {
        if (value.IsNull) throw InvalidUseOfNull();
        if (value.Type == VT.EmptyVariant) return 0;
        if (value.Type != VT.Integer && value.Type != VT.Long && value.Type != VT.Single
            && value.Type != VT.Double && value.Type != VT.String)
            throw UnmeasuredResourceArgument();
        return AsInt(value);
    }

    private static ushort ResourceNumber(Vb6Value value)
    {
        if (!VbNumeric.IsDeclarableScalar(value.Type) && value.Type != VT.EmptyVariant && !value.IsNull
            && value.Type != VT.Error && !value.Type.IsArray && !IsNothing(value))
            throw UnmeasuredResourceArgument();
        var number = (long)NumericArgument(value, VT.Long).Value!;
        if (number is < short.MinValue or > ushort.MaxValue) throw InvalidCall();
        return unchecked((ushort)number);
    }

    // For the type argument, 326 still names the resource's identifier.
    private static object ResourceIdentifier(Vb6Value value, object? id = null)
    {
        if (value.WithoutOddBytes("VB6BuiltIns.Resources text use").Value is string text) return text;
        if (id is not null && (value.Type.IsArray || IsNothing(value))) throw UnmeasuredResourceArgument();
        if (value.IsNull || IsNothing(value)) throw new VBRunTimeException(VBStandardError.TypeMismatch);
        try { return ResourceNumber(value); }
        catch (VBRunTimeException ex) when (ex.Error.ErrNo == VBStandardError.Overflow.ErrNo)
        {
            throw ResourceMissing(id ?? AsStr(value));
        }
    }

    private static NotImplementedException UnmeasuredResourceArgument() =>
        new("This resource argument conversion is unmeasured (#2626)");

    private static VBRunTimeException ResourceMissing(object id) =>
        new(new VBStandardError(326, $"Resource with identifier '{id}' not found"));
}
