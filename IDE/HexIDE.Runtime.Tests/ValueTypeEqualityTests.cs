using System.Reflection;
using VT = HexIDE.Runtime.Interpreter.Vb6Value.ValueType;

namespace HexIDE.Runtime.Tests;

// #7838 changes how the interpreter compares its type descriptors. The equality results stay the same.
public class ValueTypeEqualityTests
{
    private static readonly Dictionary<string, VT> StaticTypes = typeof(VT)
        .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
        .Where(field => field.FieldType == typeof(VT))
        .ToDictionary(field => field.Name, field => (VT)field.GetValue(null)!);

    public static TheoryData<string, string> TypePairs
    {
        get
        {
            var pairs = new TheoryData<string, string>();
            foreach (var left in StaticTypes.Keys)
            foreach (var right in StaticTypes.Keys)
                pairs.Add(left, right);
            return pairs;
        }
    }

    [Theory]
    [MemberData(nameof(TypePairs))]
    public void Static_types_are_equal_only_to_themselves(string left, string right) =>
        AssertEquality(StaticTypes[left], StaticTypes[right], left == right);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Arrays_compare_by_element_type_and_nesting(bool nested)
    {
        var integers = new VT(VT.Integer, true);
        var otherIntegers = new VT(VT.Integer, true);
        var longs = new VT(VT.Long, true);
        if (nested)
        {
            AssertEquality(new VT(integers, true), new VT(otherIntegers, true), true);
            AssertEquality(new VT(integers, true), new VT(longs, true), false);
            AssertEquality(new VT(integers, true), integers, false);
        }
        else
        {
            AssertEquality(integers, otherIntegers, true);
            AssertEquality(integers, longs, false);
            AssertEquality(integers, VT.Integer, false);
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Null_compares_equal_only_to_null(bool leftIsNull, bool rightIsNull) =>
        AssertEquality(leftIsNull ? null : VT.Integer, rightIsNull ? null : VT.Integer, leftIsNull && rightIsNull);

    private static void AssertEquality(VT? left, VT? right, bool equal)
    {
        (left == right).Should().Be(equal);
        (left != right).Should().Be(!equal);
        object.Equals(left, right).Should().Be(equal);
        if (left is not null)
            left.Equals(right).Should().Be(equal);
        if (equal && left is not null)
            left.GetHashCode().Should().Be(right!.GetHashCode());
    }
}
