using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// #7955, docs/vb6-fidelity-oracle/collection.md, "A parameter or a function's result is held to its class too".
public class ObjectResultAndCollectionParameterTests : BaseVBTestFixture
{
    [Theory]
    [InlineData("C1", "Collection")]
    [InlineData("C1", "C2")]
    [InlineData("Collection", "C1")]
    public async Task A_function_refuses_the_wrong_object_inside_its_body(string resultType, string wrongType)
    {
        await RunClasses($"""
            Function F() As {resultType}
                Dim candidate As Object
                Set candidate = New {wrongType}
                On Error Resume Next
                Set F = candidate
                Debug.Print Err.Number
            End Function
            Dim result As Object
            Set result = F()
            Debug.Print result Is Nothing
            """, ("C1", "Public Id As Long"), ("C2", "Public Id As Long"));

        AssertDebugLog([new Vb6Value(13L), new Vb6Value(true)]);
    }

    [Fact]
    public async Task A_property_get_refuses_the_wrong_object_inside_its_body()
    {
        await RunClasses("""
            Dim reader As Reader, result As Object
            Set reader = New Reader
            Set result = reader.P
            Debug.Print result Is Nothing
            """, ("Reader", """
            Public Property Get P() As C1
                Dim candidate As Object
                Set candidate = New Collection
                On Error Resume Next
                Set P = candidate
                Debug.Print Err.Number
            End Property
            """), ("C1", "Public Id As Long"));

        AssertDebugLog([new Vb6Value(13L), new Vb6Value(true)]);
    }

    [Theory]
    [InlineData("ByVal", "Collection")]
    [InlineData("ByRef", "Collection")]
    [InlineData("ByVal", "C1")]
    [InlineData("ByRef", "C1")]
    public async Task A_typed_parameter_keeps_its_original_object_after_a_refused_store(string passingMode, string type)
    {
        await RunClasses($"""
            Sub Probe({passingMode} p As {type})
                Dim original As Object, candidate As Object
                Set original = p
                Set candidate = New C2
                On Error Resume Next
                Set p = candidate
                Debug.Print Err.Number, p Is original
            End Sub
            Dim arg As {type}, original As Object
            Set arg = New {type}
            Set original = arg
            Probe arg
            Debug.Print arg Is original
            """, ("C1", "Public Id As Long"), ("C2", "Public Id As Long"));

        AssertDebugLog([new Vb6Value(13L), new Vb6Value(true), new Vb6Value(true)]);
    }

    [Theory]
    [InlineData("C1", "Collection")]
    [InlineData("Collection", "C1")]
    public async Task A_typed_variable_refuses_the_wrong_object(string type, string wrongType)
    {
        await RunClasses($"""
            Dim target As {type}, candidate As Object
            Set candidate = New {wrongType}
            On Error Resume Next
            Set target = candidate
            Debug.Print Err.Number, target Is Nothing
            """, ("C1", "Public Id As Long"));

        AssertDebugLog([new Vb6Value(13L), new Vb6Value(true)]);
    }

    [Theory]
    [InlineData("ByVal")]
    [InlineData("ByRef")]
    public async Task A_collection_parameter_uses_the_early_bound_item_write_error(string passingMode)
    {
        await Run($"""
            Sub Probe({passingMode} p As Collection)
                On Error Resume Next
                p(1) = 5
                Debug.Print Err.Number
            End Sub
            Dim c As Collection
            Set c = New Collection
            c.Add 1
            Probe c
            Debug.Print c(1)
            """);

        AssertDebugLog([new Vb6Value(424L), new Vb6Value(1)]);
    }

    [Fact]
    public async Task A_collection_result_can_be_used_inside_and_after_the_call()
    {
        await Run("""
            Function F() As Collection
                Set F = New Collection
                F.Add 1
                Debug.Print F.Count
            End Function
            Dim result As Collection
            Set result = F()
            Debug.Print result.Count, result(1)
            """);

        AssertDebugLog([new Vb6Value(1L), new Vb6Value(1L), new Vb6Value(1)]);
    }

    // #4601, docs/vb6-fidelity-oracle/with-new-default-instances-and-set-through-members.md.
    [Fact]
    public async Task A_function_accepts_an_implementer_of_its_result_interface()
    {
        await RunClasses("""
            Function F() As IFoo
                Set F = New Foo
            End Function
            Dim result As IFoo
            Set result = F()
            Debug.Print result.Id
            """, ("IFoo", """
            Public Function Id() As Long
            End Function
            """), ("Foo", """
            Implements IFoo
            Private Function IFoo_Id() As Long
                IFoo_Id = 42
            End Function
            """));

        AssertDebugLog([new Vb6Value(42L)]);
    }

    [Fact]
    public async Task A_recursive_function_can_return_the_inner_calls_object()
    {
        await RunClasses("""
            Function F(ByVal depth As Long, ByVal source As C1) As C1
                If depth = 0 Then
                    Set F = source
                Else
                    Set F = F(depth - 1, source)
                End If
            End Function
            Dim original As C1, result As C1
            Set original = New C1
            Set result = F(2, original)
            Debug.Print result Is original
            """, ("C1", "Public Id As Long"));

        AssertDebugLog([new Vb6Value(true)]);
    }

    [Theory]
    [InlineData("C1")]
    [InlineData("Collection")]
    public async Task An_object_result_can_be_set_to_Nothing(string type)
    {
        await RunClasses($"""
            Function F() As {type}
                Set F = New {type}
                Set F = Nothing
            End Function
            Dim result As Object
            Set result = F()
            Debug.Print result Is Nothing
            """, ("C1", "Public Id As Long"));

        AssertDebugLog([new Vb6Value(true)]);
    }

    [Fact]
    public async Task A_refused_object_terminates_once_when_its_last_reference_is_released()
    {
        await RunClasses("""
            Function F() As Collection
                Dim candidate As Object
                Set candidate = New C1
                On Error Resume Next
                Set F = candidate
                Debug.Print Err.Number
                Debug.Print "releasing candidate"
                Set candidate = Nothing
                Debug.Print "candidate released"
            End Function
            Dim result As Object
            Set result = F()
            Debug.Print result Is Nothing
            Set result = Nothing
            """, ("C1", """
            Private Sub Class_Terminate()
                Debug.Print "terminated"
            End Sub
            """));

        AssertDebugLog([new Vb6Value(13L), new Vb6Value("releasing candidate"), new Vb6Value("terminated"),
            new Vb6Value("candidate released"), new Vb6Value(true)]);
    }
}
