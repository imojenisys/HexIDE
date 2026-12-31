using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code, 2026-12-31: https://github.com/hexide-io/HexIDE/issues/3924.
public class UdtLibraryObjectFieldTests
{
    [AvaloniaTheory]
    [InlineData("ListItem", "lv.ListItems.Add", "Text", "IListItem")]
    [InlineData("MSComctlLib.ListItem", "lv.ListItems.Add", "Text", "IListItem")]
    [InlineData("Panel", "sb.Panels.Add", "Text", "IPanel")]
    [InlineData("ListView", "lv", "View", "ListView")]
    [InlineData("Winsock", "sock", "RemoteHost", "Winsock")]
    public async Task Library_fields_take_Set_and_share_the_reference(string type, string source, string member, string typeName)
    {
        await Check($"""
            Private Type T
                f As {type}
            End Type
            Dim u As T, v As T, original As {type}, missing As Variant
            Debug.Print u.f Is Nothing
            On Error Resume Next
            Debug.Print u.f.{member}
            Debug.Print Err.Number
            Err.Clear
            With u.f
                Debug.Print .{member}
                Debug.Print Err.Number
            End With
            Err.Clear
            u.f = "x"
            Debug.Print Err.Number
            On Error GoTo 0
            Set original = {source}
            With u
                Set .f = original
            End With
            With u.f
                Debug.Print .{member} = original.{member}
            End With
            Debug.Print TypeName(u.f), u.f Is original
            On Error Resume Next
            Set u.f = wrong
            Debug.Print Err.Number, u.f Is original
            Err.Clear
            Set u.f = missing
            Debug.Print Err.Number, u.f Is original
            On Error GoTo 0
            v = u
            Debug.Print v.f Is u.f
            Set u.f = Nothing
            Debug.Print u.f Is Nothing, v.f Is original
            """, "True", "91", "91", "91", "True", typeName, "True", "13", "True", "424", "True", "True", "True", "True");
    }

    [AvaloniaTheory]
    [InlineData("MSComctlLib.ListItem", "lv.ListItems.Add")]
    [InlineData("Panel", "sb.Panels.Add")]
    [InlineData("ListView", "lv")]
    [InlineData("Winsock", "sock")]
    public async Task Library_array_fields_retain_their_element_type_across_copy_Redim_and_Erase(string type, string source)
    {
        await Check($"""
            Private Type T
                a(1 To 2) As {type}
                d() As {type}
            End Type
            Dim u As T, v As T, held As Object
            Set held = {source}
            Debug.Print u.a(1) Is Nothing
            Set u.a(1) = held
            ReDim u.d(1)
            Debug.Print u.d(1) Is Nothing
            Set u.d(1) = held
            ReDim Preserve u.d(3)
            Debug.Print u.d(1) Is held, u.d(3) Is Nothing
            On Error Resume Next
            Set u.a(1) = wrong
            Debug.Print Err.Number, u.a(1) Is held
            Err.Clear
            Set u.d(1) = wrong
            Debug.Print Err.Number, u.d(1) Is held
            On Error GoTo 0
            v = u
            Erase u.a
            Erase u.d
            Debug.Print u.a(1) Is Nothing, u.a(2) Is Nothing, v.a(1) Is held, v.a(2) Is Nothing, v.d(1) Is held
            ReDim u.d(1)
            Debug.Print u.d(1) Is Nothing
            """, "True", "True", "True", "True", "13", "True", "13", "True", "True", "True", "True", "True", "True", "True");
    }

    [AvaloniaTheory]
    [InlineData("MSComctlLib.ListItem", "lv.ListItems.Add")]
    [InlineData("Panel", "sb.Panels.Add")]
    [InlineData("ListView", "lv")]
    [InlineData("Winsock", "sock")]
    public async Task A_library_field_passes_through_a_record_array_and_Functions(string type, string source)
    {
        await Check($"""
            Private Type T
                f As {type}
            End Type
            Dim a(1 To 2) As T, copy As T, held As Object
            Set held = {source}
            Set a(1).f = held
            Debug.Print a(2).f Is Nothing
            Debug.Print FromField(a(1)) Is held
            copy = CopyRecord(a(1))
            Set a(1).f = Nothing
            Debug.Print copy.f Is held, a(1).f Is Nothing

            Private Function FromField(source As T) As {type}
                Set FromField = source.f
            End Function

            Private Function CopyRecord(source As T) As T
                CopyRecord = source
            End Function
            """, "True", "True", "True", "True");
    }

    [AvaloniaTheory]
    [InlineData("ListItems")]
    [InlineData("MSComctlLib.ListItems")]
    public async Task A_fresh_ListItems_field_rejects_Let_with_a_compile_error(string type)
    {
        var run = () => Run($"Private Type T\nf As {type}\nEnd Type\nDim u As T, x As Object\nu.f = x\n");
        await run.Should().ThrowAsync<VBCompileErrorException>();
    }

    private static async Task Check(string code, params string[] expected)
    {
        var values = await Run(code);
        values.Select(v => Convert.ToString(v.Value, CultureInfo.InvariantCulture)).Should().Equal(expected);
    }

    private static Task<List<Vb6Value>> Run(string code)
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn("""
            VERSION 5.00
            Begin VB.Form Form1
                Begin MSComctlLib.ListView lv
                End
                Begin MSComctlLib.StatusBar sb
                End
                Begin MSWinsockLib.Winsock sock
                End
                Begin VB.TextBox wrong
                End
            End
            Attribute VB_Name = "Form1"
            """);
        return ContainerRuntimeHarness.Run(ctx, env, code,
            appInfo: new AppInfo(ControlLibraries: [ControlLibraries.MSComctlLib, ControlLibraries.MSWinsockLib]));
    }
}
