using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HexIDE.Runtime.Interpreter;

// Environ and Error (#1560), measured with vb6.exe under en-GB, native and p-code alike (the oracle's "StrComp, StrConv,
// Environ, Switch and Error()").
public partial class VB6BuiltIns
{
    /// <summary>The Err object that Error, given no number, reads. Set by the interpreter that owns these builtins.</summary>
    internal Func<VbErr>? ErrObject { get; set; }

    internal Func<Vb6Value, Vb6Value?>? CreateObjectByClass { get; init; }

    private static void RegisterInteraction(Dictionary<string, BuiltinFn> d)
    {
        d["Shell"] = (_, a, _) => Shell(a);
        d["Environ"] = (_, a, _) => new Vb6Value(Environ(a[0]));
        d["Error"] = (self, a, _) => new Vb6Value(ErrorText(self, a));
        d["GetObject"] = (self, a, _) => self.GetObject(a);
    }

    // #9416, VB6 SP6 native and p-code. Omitted and empty paths differ: look up a running object or make a new one.
    private Vb6Value GetObject(IReadOnlyList<Vb6Value> args)
    {
        var hasClass = Supplied(args, 1);
        if (!Supplied(args, 0))
        {
            if (!hasClass)
                throw new VBCompileErrorException("Argument not optional");
            throw new VBRunTimeException(VBStandardError.ComponentCantCreateObjectOrReturnReferenceToThisObject);
        }

        var pathname = args[0];
        if (!hasClass)
        {
            if (pathname.IsNull)
                throw InvalidUseOfNull();
            if (pathname.Type == Vb6Value.ValueType.EmptyVariant)
                throw InvalidCall();
            if (pathname.Value is byte or int or long or float or double or decimal)
                throw new VBRunTimeException(new VBStandardError(-2147221020, VBStandardError.AutomationError.Description));
        }
        if (pathname.Type != Vb6Value.ValueType.String || (hasClass && args[1].Type != Vb6Value.ValueType.String))
            throw new NotImplementedException("GetObject argument conversion is unmeasured (#9416)");

        var path = AsStr(pathname);
        var progId = hasClass ? AsStr(args[1]) : "";
        var library = progId.IndexOf('.') is >= 0 and var dot ? progId[..dot] : null;
        if (path.Length == 0)
        {
            if (!hasClass)
                throw InvalidCall();
            if (CreateObjectByClass?.Invoke(args[1]) is { } created)
                return created;
            if (library is not null)
                throw BasicInterpreter.LibraryClassUnavailable(progId, library);
            throw new VBRunTimeException(VBStandardError.ComponentCantCreateObjectOrReturnReferenceToThisObject);
        }

        if (!HasMonikerColon(path) && GetObjectFileIsMissing(path))
            throw new VBRunTimeException(VBStandardError.FileNameOrClassNameNotFoundDuringAutomationOperation);
        throw BasicInterpreter.LibraryClassUnavailable(path, library);
    }

    private static bool HasMonikerColon(string path) =>
        path.IndexOf(':') is >= 0 and var colon
        && (colon != 1 || !char.IsAsciiLetter(path[0]) || path.IndexOf(':', 2) >= 0);

    private bool GetObjectFileIsMissing(string path)
    {
        try { _ = File.GetAttributes(Files.FullPath(UntilNul(path))); }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException) { return true; }
        // An inconclusive lookup takes the activation refusal, just like a file that exists.
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
        return false;
    }

    /// <summary>
    /// Environ(name) is the variable's value, "" where there is none; Environ(n) is the n-th variable as "NAME=value", ""
    /// past the last. Measured: a String is a name, even "1", and a name ignores spaces around it and its case, so "path"
    /// and " PATH" are both PATH, while "" is 5. A number is read as CInt reads it, 1.5 being 2: 0, a negative, True, Empty
    /// and 256 up are 5, and past an Integer 6. 255 is the bound, not the count: Environ(255) past the last is "". Null is
    /// 94. The variables are counted in order of name, as vb6.exe gave them (no two neighbours out of order), and the
    /// Windows-only ones whose names start with "=" are not counted (measured: Environ(1) holds its "=" after a name).
    /// </summary>
    private static string Environ(Vb6Value expression)
    {
        if (expression.IsNull)
            throw new VBRunTimeException(VBStandardError.InvalidUseOfNull);
        if (expression.Type == Vb6Value.ValueType.String)
        {
            var name = AsStr(expression).Trim(' ');
            if (name.Length == 0)
                throw InvalidCall();
            return Variables().FirstOrDefault(v => string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase)).Value ?? "";
        }
        var index = (int)Convert.ToInt64(NumericArgument(expression, Vb6Value.ValueType.Integer).Value);
        if (index is < 1 or > 255)
            throw InvalidCall();
        var all = Variables();
        return index <= all.Count ? all[index - 1].Name + "=" + all[index - 1].Value : "";
    }

    private static List<(string Name, string Value)> Variables() =>
        [.. Environment.GetEnvironmentVariables().Cast<DictionaryEntry>()
            .Select(e => (Name: (string)e.Key, Value: e.Value as string ?? ""))
            .Where(v => v.Name.Length > 0 && v.Name[0] != '=')
            .OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// Error(n) is n's text (VbErrorMessages). Measured: n is read as CLng reads it, so 65535.5 is 65536, and past 65535 it
    /// is 6, as past a Long; any negative number, True included, is "Application-defined or object-defined error". Null is
    /// 94, an array 13, and Empty is 0, whose text is "". Error with no number, or with the number that Err holds, is the text
    /// of that error: its Description, or where nothing has set one its number's, so after <c>Err.Number = 6</c> it is "Overflow".
    /// </summary>
    private static string ErrorText(VB6BuiltIns self, IReadOnlyList<Vb6Value> a)
    {
        var err = self.ErrObject?.Invoke();
        if (!Supplied(a, 0))
            return err?.Text ?? "";
        var number = CompareArgument(a[0]);
        if (number > 65535)
            throw new VBRunTimeException(VBStandardError.Overflow);
        return number == err?.Number ? err.Text : VbErrorMessages.For(number);
    }
}
