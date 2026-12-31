using System;
using System.Linq;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

/// <summary>
/// Statements that say the same with a name in square brackets as without them (#9176): each one is run both ways, with the names between « and ».
/// No answer here stands for VB6's. BracketedNameTests has the measured rows.
/// </summary>
public class BracketedStatementPairsTests : BaseVBTestFixture
{
    private static readonly string[] Bodies =
    [
        "For Each «v» In a: s = s & v: Next",
        "For Each v In «a»: s = s & v: Next",
        "For Each v In a: s = s & v: Next «v»",
        "For Each «gv» In a: s = s & gv: Next",
        "For Each v In «ga»: s = s & v: Next",
        "For Each v In «c»: s = s & v: Next",
        "For Each «v» In c: s = s & v: Next",
        "For Each v In «k»: s = s & v: Next",
        "For Each «o» In co: s = s & o.Count: Next",
        "For Each v In «Fv»: s = s & v: Next",
        "For Each v In «Fv»(): s = s & v: Next",
        "For Each v In gr.«W»: s = s & v: Next",
        "For Each v In «gr».W: s = s & v: Next",
        "For Each v In a: s = s & «v»: Next",
        "For Each v In a: s = s & v: If v = 2 Then Exit For\nNext\ns = s & «v»",
        "For Each «v» In a: For Each w In a: s = s & v & w: Next w, v",
        "For Each v In a: For Each w In a: s = s & v & w: Next «w», «v»",
        "For «i» = 1 To 3: s = s & i: Next",
        "For i = 1 To 3: s = s & i: Next «i»",
        "For i = «n» To 3: s = s & i: Next",
        "For i = 1 To 3 Step «n»: s = s & i: Next",
        "For «g» = 1 To 3: s = s & g: Next g",
        "For «gr».N = 1 To 3: s = s & gr.N: Next",
        "«v» = a: s = v(1)",
        "v = a: s = «v»(1)",
        "«a»(1) = 7: s = a(1)",
        "Set «o» = c: s = o.Count",
        "Set o = «c»: s = o.Count",
        "s = «o» Is Nothing",
        "«c».Add 3: s = c.Count",
        "s = «c»(1)",
        "s = «c».Item(1)",
        "s = «c».Count",
        "P «n»: s = n",
        "Call P(«n»): s = n",
        "PL «n»: s = n",
        "PL «i»: s = i",
        "PA «n»: s = n & g",
        "PA a(1), «n»: s = a(1)",
        "P «v»: s = v",
        "P «a»(1): s = a(1)",
        "PL «ga»(1): s = ga(1)",
        "PL «gr».N: s = gr.N",
        "«Prop» = 4: s = g",
        "s = «Prop»",
        "s = «F»(3)",
        "s = F(«n»)",
        "s = F(n:=«n»)",
        "s = F(«n»:=4)",
        "ReDim «d»(3): s = UBound(d)",
        "ReDim d(3): ReDim Preserve «d»(4): s = UBound(d)",
        "ReDim d(«i»): s = UBound(d)",
        "ReDim d(3): Erase «d»: s = 1",
        "s = UBound(«a»)",
        "s = LBound(«ga»)",
        "s = Len(«gs»)",
        "s = LenB(«n»)",
        "s = Len(«gr»)",
        "s = VarType(«a»)",
        "s = TypeName(«o»)",
        "s = TypeName(«v»)",
        "s = IsArray(«a»)",
        "s = IsEmpty(«v»)",
        "s = IsMissing(«v»)",
        "s = IsObject(«o»)",
        "With «gr»: .N = 3: End With: s = gr.N",
        "With «c»: s = .Count: End With",
        "With gr: .«N» = 3: End With: s = gr.N",
        "Select Case «n»: Case 2: s = \"two\": End Select",
        "Select Case n: Case «n»: s = \"two\": End Select",
        "If «n» = 2 Then s = 1",
        "If TypeOf «o» Is Collection Then s = 1 Else s = 2",
        "Do While «i» < 3: i = i + 1: Loop: s = i",
        "While «i» < 3: i = i + 1: Wend: s = i",
        "LSet «gs» = \"ab\": s = gs",
        "RSet «gs» = \"ab\": s = gs & \"|\"",
        "Mid(«gs», 1, 1) = \"z\": s = gs",
        "Mid$(«gs», 1, 1) = \"z\": s = gs",
        "s = VarPtr(«n») <> 0",
        "s = ObjPtr(«o») = 0",
        "s = «n» & «n»",
        "s = -«n»",
        "s = Not «n»",
        "s = («n»)",
        "s = Abs(«n»)",
        "«n» = «n» + 1: s = n",
        "s = «gr».W(1)",
        "«gr».W(2) = 5: s = gr.W(2)",
        "gr.«W»(2) = 5: s = gr.W(2)",
        "s = CallByName(«c», \"Count\", 2)",
        "On «n» GoTo l1, l2\ns = 0: GoTo l3\nl1: s = 1: GoTo l3\nl2: s = 2\nl3:",
        "Dim q As Long: «q» = 4: s = q",
        "Static «t» As Long: t = 4: s = t",
        "Dim x As New Collection: «x».Add 1: s = x.Count",
        "Const «kc» = 4: s = kc",
        "Const kc = 4: s = «kc»",
        "Dim st As String * «three»: s = Len(st)",
        "Dim z(1 To «three»): s = UBound(z)",
        "s = «vbCr» = Chr(13)",
        "s = «Chr»(65)",
        "s = «Err».Number",
        "Debug.Print «n»;: s = 1",
        "Open Environ(\"TEMP\") & \"\\readb.txt\" For Output As #1: Print #1, «n»: Close #1: Open Environ(\"TEMP\") & \"\\readb.txt\" For Input As #1: Input #1, «i»: Close #1: s = i",
        "Open Environ(\"TEMP\") & \"\\readb.txt\" For Input As #1: Line Input #1, «gs»: Close #1: s = gs",
        "Open Environ(\"TEMP\") & \"\\readb.bin\" For Binary As #1: Put #1, 1, «n»: Get #1, 1, «i»: Close #1: s = i",
        "i = 1: Open Environ(\"TEMP\") & \"\\readb.txt\" For Input As #«i»: s = LOF(«i») > 0: Close «i»",
        "s = Join(«Fv», \",\")",
        "s = IIf(«n» = 2, «n», 0)",
        "s = c!«a1»",
        "s = «c»!a1",
        "Dim «q» As Variant: For Each «q» In a: s = s & «q»: Next",
        "Dim «q» As Variant: For Each «q» In a: s = s & «q»: Next «q»",
        "Dim «q» As Variant: For Each «q» In c: s = s & «q»: Next",
        "Dim «q» As Object: For Each «q» In co: s = s & «q».Count: Next",
        "Dim «q» As Variant, «z» As Variant: For Each «q» In a: For Each «z» In a: s = s & «q» & «z»: Next «z», «q»",
        "Dim «q» As Long: For «q» = 1 To 3: s = s & «q»: Next «q»",
        "Dim «q» As Long, «z» As Long: For «q» = 1 To 2: For «z» = 1 To 2: s = s & «q» & «z»: Next «z», «q»",
    ];

    private const string Head =
        "Private g As Long, gv As Variant, go As Object, ga(1 To 3) As Long, gs As String\nPrivate Type R\nN As Long\nW(1 To 2) As Long\nS As String\nEnd Type\nPrivate gr As R\nPublic Property Get Prop() As Long\nProp = 5\nEnd Property\nPublic Property Let Prop(ByVal v As Long)\ng = v\nEnd Property\n"
        + "Private Function F(ByVal n As Long) As Long\nF = n * 2\nEnd Function\nPrivate Sub P(ByRef n As Variant)\nn = 9\nEnd Sub\nPrivate Sub PL(ByRef n As Long)\nn = 8\nEnd Sub\nPrivate Sub PA(ParamArray v() As Variant)\ng = UBound(v)\nIf g >= 0 Then v(0) = 6\nEnd Sub\nPrivate Function Fv() As Variant\nFv = Array(1, 2)\nEnd Function\n";

    [Fact]
    public async Task A_name_in_brackets_does_what_it_does_without_them()
    {
        var different = new List<string>();
        foreach (var body in Bodies)
        {
            var plain = await Say(body.Replace("«", "").Replace("»", ""));
            var bracketed = body.Replace('«', '[').Replace('»', ']');
            if (await Say(bracketed) is var answer && answer != plain)
                different.Add($"{bracketed}: {answer}, and without brackets {plain}");
        }

        different.Should().BeEmpty();
    }

    private async Task<string> Say(string body)
    {
        debug.Clear();
        context = new ModuleExecutionContext();
        rootEnv = new ExecutionEnvironment();
        try
        {
            await Run(Head + $"Private Const three = 3\nPublic Sub Main()\nDim a As Variant, v As Variant, w As Variant, k As Variant, n As Integer, i As Long, s As String, o As Object, c As New Collection, co As New Collection, d() As Long\na = Array(1, 2, 3): n = 2: c.Add 5, \"a1\": co.Add New Collection: Set k = c: gs = \"abcd\": ga(1) = 4: gr.W(1) = 6: gr.N = 7\nOn Error Resume Next\n{body}\nDebug.Print Err.Number & \"|\" & s\nEnd Sub\nMain\n");
            return string.Join(" ", debug.Select(value => value.Value?.ToString()));
        }
        catch (Exception e)
        {
            return e.GetType().Name + " " + e.Message.ReplaceLineEndings(" ");
        }
    }
}
