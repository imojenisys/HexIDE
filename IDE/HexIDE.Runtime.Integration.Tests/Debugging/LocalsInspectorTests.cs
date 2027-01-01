using System.Linq;
using System.Threading;
using HexIDE.Runtime;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Debugging;

public class LocalsInspectorTests
{
    private sealed class Sink : IDeserializeErrorSink { public void LogError(string message) => throw new Exception(message); }

    // #8295's measured rows, through Form_Load and the running form's Me.
    [AvaloniaTheory]
    [InlineData("p", "TPoint(1 to 3)")]
    [InlineData("q", "TPoint()")]
    [InlineData("s", "String * 5(1 to 2)")]
    [InlineData("f", "String * 5")]
    [InlineData("e", "Colour", "Red")]
    [InlineData("ea", "Colour(1 to 2)")]
    [InlineData("v", "Variant/Variant(0 to 1)")]
    [InlineData("m", "TPoint")]
    [InlineData("b", "TBox")]
    [InlineData("w", "Integer(1 to 2, 0 to 3)")]
    public async Task A_forms_variables_show_their_declared_types(string name, string type, string? value = null)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project, """
            VERSION 5.00
            Begin VB.Form Form1
               Caption = "Form1"
            End
            Attribute VB_Name = "Form1"
            Private Type TPoint
                X As Long
                label As String * 5
            End Type
            Private Type TBox
                points(1 To 2) As TPoint
                area As Long
            End Type
            Private Enum Colour
                Red = 1
            End Enum
            Private p(1 To 3) As TPoint, q() As TPoint, m As TPoint, b As TBox
            Private s(1 To 2) As String * 5, f As String * 5, e As Colour, ea(1 To 2) As Colour
            Private v As Variant, w(1 To 2, 0 To 3) As Integer
            Private Sub Form_Load()
                e = Red
                v = Array(1, 2)
                Stop
            End Sub
            """.ReplaceLineEndings("\r\n"), new Sink())!;
        project.AddForm(form);
        var debug = new DebugController { TimeSliceMs = null };
        debug.Reset();
        var stopped = new TaskCompletionSource<StoppedInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
        debug.Stopped += info => stopped.TrySetResult(info);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = VBLoader.RunForm(form, cancellation.Token, out var window, debug);
        try
        {
            var stop = await stopped.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellation.Token);
            stop.Reason.Should().Be(StopReason.StopStatement);
            var me = debug.GetLocals()!.Locals.Single(n => n.Name == "Me");
            var row = me.Expand().SingleOrDefault(n => n.Name == name);
            row.Should().NotBeNull();
            row!.TypeName.Should().Be(type);
            if (value is not null)
                row.Value.Should().Be(value);
        }
        finally
        {
            debug.Stop();
            cancellation.Cancel();
            window.Close();
            await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }
    }
}
