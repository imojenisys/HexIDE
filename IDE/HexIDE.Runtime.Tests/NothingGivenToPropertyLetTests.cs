namespace HexIDE.Runtime.Tests;

// VB6 SP6 native and p-code, #9434. Each assignment checks the error, which accessor ran and what P reads afterwards.
public class NothingGivenToPropertyLetTests : BaseVBTestFixture
{
    public static IEnumerable<TheoryDataRow<string, string, bool, string, string, string>> PropertyRows()
    {
        foreach (var operand in new[] { "Nothing", "n", "w" })
        {
            foreach (var passing in new[] { "ByVal", "ByRef" })
            foreach (var type in new[] { "Variant", "Object" })
            foreach (var hasSet in new[] { false, true })
            {
                var result = type == "Object" ? "Nothing" : passing == "ByVal" ? "String: Get" : "Empty";
                yield return new(passing, type, hasSet, $"o.P = {operand}", "Let Nothing; 0", result);
                yield return new(passing, type, hasSet, $"Set o.P = {operand}", hasSet ? "Set Nothing; 0" : "450", result);
            }
            yield return new("ByVal", "Long", false, $"o.P = {operand}", "13", "Long: 1");
            yield return new("ByVal", "Long", false, $"Set o.P = {operand}", "450", "Long: 1");
            yield return new("", "Object", true, $"o.P = {operand}", "438", "Nothing");
            yield return new("", "Object", true, $"Set o.P = {operand}", "Set Nothing; 0", "Nothing");
        }
    }

    [Theory]
    [MemberData(nameof(PropertyRows))]
    public async Task Accessor_receives_Nothing(string passing, string type, bool hasSet, string statement, string log, string result)
    {
        var reader = type switch
        {
            "Long" => "P = 1",
            "Variant" when passing == "ByVal" => "P = \"Get\"",
            _ => "",
        };
        var definition = $"Public Property Get P() As {type}\n{reader}\nEnd Property\n";
        if (passing.Length > 0)
            definition += $"Public Property Let P({passing} v As {type})\nDebug.Print \"Let \" & TypeName(v)\nEnd Property\n";
        if (hasSet)
            definition += $"Public Property Set P({(passing.Length == 0 ? "ByVal" : passing)} v As {type})\nDebug.Print \"Set \" & TypeName(v)\nEnd Property\n";
        await Assign(definition, "", statement, log, result);
    }

    public static IEnumerable<TheoryDataRow<string, string, string, string, string>> FieldRows()
    {
        foreach (var (type, initialize, result) in new[]
        {
            ("Long", "c.P = 5", "Long: 5"),
            ("String", "c.P = \"s\"", "String: s"),
            ("Variant", "c.P = 5", "Integer: 5"),
            ("Object", "Set c.P = x", "Plain"),
            ("Plain", "Set c.P = x", "Plain"),
        })
        {
            var scalar = type is "Long" or "String";
            foreach (var operand in new[] { "Nothing", "n", "w" })
            {
                yield return new(type, initialize, $"o.P = {operand}", scalar ? "13" : "91", result);
                yield return new(type, initialize, $"Set o.P = {operand}", scalar ? "451" : "0", scalar ? result : "Nothing");
            }
            foreach (var operand in new[] { "x", "wx" })
            {
                yield return new(type, initialize, $"o.P = {operand}", scalar ? "13" : "438", result);
                yield return new(type, initialize, $"Set o.P = {operand}", scalar ? "451" : "0", scalar ? result : "Plain");
            }
        }
    }

    [Theory]
    [MemberData(nameof(FieldRows))]
    public Task Public_field_keeps_its_value_on_error(string type, string initialize, string statement, string error, string result) =>
        Assign($"Public P As {type}\n", initialize, statement, error, result);

    private async Task Assign(string definition, string initialize, string statement, string log, string result)
    {
        await RunModulesAndClasses($$"""
            Dim c As Receiver, o As Object, n As Object, w As Variant, x As Plain, wx As Variant
            Set c = New Receiver
            Set o = c
            Set w = Nothing
            Set x = New Plain
            Set wx = x
            {{initialize}}
            On Error Resume Next
            {{statement}}
            Debug.Print Err.Number
            On Error GoTo 0
            Select Case TypeName(c.P)
            Case "Long", "String", "Integer"
                Debug.Print TypeName(c.P) & ": " & CStr(c.P)
            Case "Plain"
                If c.P Is x Then Debug.Print "Plain"
            Case Else
                Debug.Print TypeName(c.P)
            End Select
            """, [], [("Receiver", definition), ("Plain", "Public N As Long\n")]);
        string.Join("; ", debug.Select(line => line.Value?.ToString()?.TrimEnd())).Should().Be($"{log}; {result}");
    }
}
