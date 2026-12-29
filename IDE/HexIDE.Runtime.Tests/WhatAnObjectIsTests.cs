using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

/// <summary>
/// VarType and the Is functions of an object, by its class's default member (#9003), measured on VB6 SP6, native and p-code alike (2026-12-26): "VarType and the Is
/// functions, by the default member" in an-object-used-as-a-value.md.
/// </summary>
public class WhatAnObjectIsTests : BaseVBTestFixture
{
    /// <summary>In turn VarType, IsEmpty, IsNull, IsNumeric, IsDate, IsArray, IsError, IsObject and TypeName, with "ran" before each that ran the member.</summary>
    [Theory]
    [InlineData("KIndex", "9 False False False False False False True KIndex")]
    [InlineData("KOpt", "ran 2 ran False ran False ran True ran False ran False ran False True KOpt")]
    [InlineData("KFunc", "9 False False False False False False True KFunc")]
    [InlineData("KSub", "ran 0 ran True ran False ran True ran False ran False ran False True KSub")]
    [InlineData("KLet", "9 False False False False False False True KLet")]
    [InlineData("KErr", "ran 9 ran False ran False ran False ran False ran False ran False True KErr")]
    [InlineData("KObj", "ran 9 ran False ran False ran False ran False ran False ran False True KObj")]
    [InlineData("KNone", "9 False False False False False False True KNone")]
    [InlineData("KDeep", "ran 9 ran False ran False ran False ran False ran False ran False True KDeep")]
    [InlineData("KColl", "ran 9 ran False ran False ran False ran False ran False ran False True KColl")]
    [InlineData("KNoth", "ran 9 ran False ran False ran False ran False ran False ran False True KNoth")]
    [InlineData("KVar", "0 True False True False False False True KVar")]
    [InlineData("KArr", "ran 8204 ran False ran False ran False ran False ran True ran False True KArr")]
    public async Task VarType_and_the_Is_functions_answer_by_the_default_member(string type, string expected)
    {
        string[] functions = ["VarType", "IsEmpty", "IsNull", "IsNumeric", "IsDate", "IsArray", "IsError", "IsObject", "TypeName"];
        foreach (var holder in new[] { type, "Object", "Variant" })
        {
            debug.Clear();
            await RunClasses($"Dim h As {holder}, r As Variant\nSet h = New {type}\n" + string.Concat(functions.Select(function =>
                $"r = {function}(h): Debug.Print CStr(r)\n")), Classes);
            string.Join(" ", debug.Select(line => line.Value)).Should().Be(expected, "that's what VB6 gives of a {0} in a {1}", type, holder);
        }
    }

    /// <summary>The error a member raises stays in Err, and no handler sees it; without one, the program goes on.</summary>
    [Theory]
    [InlineData("KErr", "9 1234 Application-defined or object-defined error")]
    [InlineData("KSubErr", "9 1234 Application-defined or object-defined error")]
    [InlineData("KFuncErr", "9 1234 me mine")]
    [InlineData("KDiv", "9 11 Division by zero")]
    [InlineData("KHalf", "9 1234 Application-defined or object-defined error")]
    [InlineData("KOwn", "2 0")]
    public async Task An_error_in_the_member_stays_in_Err(string type, string expected)
    {
        foreach (var handler in new[] { "", "On Error Resume Next\n", "On Error GoTo H\n" })
        {
            debug.Clear();
            await RunClasses($"""
                Private Sub Ask()
                Dim o As Object, r As Variant, s As String
                {handler}Set o = New {type}
                r = VarType(o)
                If Err.Source = "me" Then s = "me "
                Debug.Print Trim$(r & " " & Err.Number & " " & s & Err.Description)
                Exit Sub
                H: Debug.Print "the handler ran"
                End Sub
                Ask

                """, [.. Classes, .. Failing]);
            debug.Select(line => line.Value).Where(line => !Equals(line, "ran")).Should().Equal([expected], "that's VB6's answer after {0}", handler);
        }
    }

    private static readonly (string, string)[] Failing =
    [
        ("KSubErr", "Public Sub It()\nAttribute It.VB_UserMemId = 0\nErr.Raise 1234\nEnd Sub\n"),
        ("KFuncErr", "Public Function It() As Long\nAttribute It.VB_UserMemId = 0\nErr.Raise 1234, \"me\", \"mine\"\nEnd Function\n"),
        ("KDiv", "Public Property Get It() As Long\nAttribute It.VB_UserMemId = 0\nDim z As Long\nIt = 1 \\ z\nEnd Property\n"),
        ("KHalf", "Public Property Get It() As Variant\nAttribute It.VB_UserMemId = 0\nIt = 5: Err.Raise 1234\nEnd Property\n"),
        ("KOwn", "Public Property Get It() As Variant\nAttribute It.VB_UserMemId = 0\nOn Error GoTo H\nErr.Raise 1234\nH: It = 5\nEnd Property\n"),
    ];

    private static readonly (string, string)[] Classes =
    [
        ("KIndex", """
            Public Property Get It(ByVal i As Long) As Variant
            Attribute It.VB_UserMemId = 0
                Debug.Print "ran": It = 5
            End Property
            """),
        ("KOpt", """
            Public Property Get It(Optional ByVal i As Long) As Variant
            Attribute It.VB_UserMemId = 0
                Debug.Print "ran": It = 5
            End Property
            """),
        ("KFunc", """
            Public Function It(ByVal i As Long) As Variant
            Attribute It.VB_UserMemId = 0
                Debug.Print "ran": It = 5
            End Function
            """),
        ("KSub", """
            Public Sub It()
            Attribute It.VB_UserMemId = 0
                Debug.Print "ran"
            End Sub
            """),
        ("KLet", """
            Public Property Let It(ByVal x As Variant)
            Attribute It.VB_UserMemId = 0
                Debug.Print "ran"
            End Property
            """),
        ("KErr", """
            Public Property Get It() As Variant
            Attribute It.VB_UserMemId = 0
                Debug.Print "ran": Err.Raise 1234
            End Property
            """),
        ("KObj", """
            Public Property Get It() As Variant
            Attribute It.VB_UserMemId = 0
                Debug.Print "ran": Set It = New KIndex
            End Property
            """),
        ("KNone", """
            Public X As Long
            """),
        ("KDeep", """
            Public Property Get It() As Variant
            Attribute It.VB_UserMemId = 0
                Debug.Print "ran": Set It = New KOpt
            End Property
            """),
        ("KColl", """
            Public Property Get It() As Variant
            Attribute It.VB_UserMemId = 0
                Debug.Print "ran": Set It = New Collection
            End Property
            """),
        ("KNoth", """
            Public Property Get It() As Object
            Attribute It.VB_UserMemId = 0
                Debug.Print "ran"
            End Property
            """),
        ("KVar", """
            Public It As Variant
            Attribute It.VB_VarUserMemId = 0
            """),
        ("KArr", """
            Public Property Get It() As Variant
            Attribute It.VB_UserMemId = 0
                Debug.Print "ran": It = Array(1, 2)
            End Property
            """),
    ];
}
