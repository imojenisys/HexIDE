using Avalonia.Input;
using Avalonia.Platform.Storage;

namespace HexIDE.Runtime.Interpreter;

/// <summary>The DataObject lent to one OLE event (#9385). Its payload is independent of the native drag callback.</summary>
internal sealed class OleDragData(bool hasText, bool hasRtf, bool hasFiles, string? text, string? rtf, List<string> files) : ICSharpAsyncProxy
{
    private bool valid = true;
    private OleDragFiles? paths;

    internal static OleDragData Capture(IDataTransfer transfer)
    {
        // Backends may request the bytes from the source on first read. It can release them as soon as the routed event returns.
        var formats = transfer.Formats;
        var hasText = formats.Contains(DataFormat.Text);
        var hasRtf = formats.Contains(AvaloniaTextClipboard.RtfFormat);
        var hasFiles = formats.Contains(DataFormat.File);
        var text = hasText ? transfer.TryGetText() : null;
        var rtf = hasRtf ? transfer.TryGetValue(AvaloniaTextClipboard.RtfFormat) : null;
        var files = new List<string>();
        if (hasFiles && transfer.TryGetFiles() is { } items)
            foreach (var item in items)
                if (item.TryGetLocalPath() is { } path)
                    files.Add(path);
        return new OleDragData(hasText, hasRtf, hasFiles, text is null ? null : VbClipboard.AnsiText(text),
            rtf is null ? null : AvaloniaTextClipboard.DecodeRtf(rtf), files);
    }

    internal void Expire()
    {
        valid = false;
        text = rtf = null;
        files.Clear();
    }

    private void RequireEvent()
    {
        if (!valid) throw new VBRunTimeException(VBStandardError.InvalidObjectUse);
    }

    void ICSharpProxy.Call(string method, List<Vb6Value> args) => throw new InvalidOperationException();

    public Task<Vb6Value?> CallAsync(string method, List<Vb6Value> args)
    {
        RequireEvent();
        switch (method.ToUpperInvariant())
        {
            case "FILES":
                paths ??= new OleDragFiles(RequireEvent, files);
                return Task.FromResult<Vb6Value?>(args.Count == 0 ? new Vb6Value(paths) : paths.Item(args));
            case "GETFORMAT":
                return Task.FromResult<Vb6Value?>(new Vb6Value(Format(args) switch
                {
                    1 => hasText,
                    -16639 => hasRtf,
                    15 => hasFiles,
                    _ => false,
                }));
            case "GETDATA":
                var format = Format(args);
                var value = format switch { 1 => text, -16639 => rtf, _ => null };
                if (value is null)
                    throw new VBRunTimeException(format == 15 && hasFiles
                        ? VBStandardError.InvalidProcedureCall : VBStandardError.MethodOrDataMemberNotFound);
                return Task.FromResult<Vb6Value?>(new Vb6Value(value));
            case "SETDATA":
            case "CLEAR":
                throw new VBRunTimeException(VBStandardError.InvalidObjectUse);
            default:
                throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
        }
    }

    private static int Format(List<Vb6Value> args)
    {
        if (args.Count != 1)
            throw new VBRunTimeException(VBStandardError.WrongNumberOfArgumentsOrInvalidPropertyAssignment);
        return (int)VB6BuiltIns.NumericArgument(ObjectAsValue.Scalar(args[0], null), Vb6Value.ValueType.Integer).Value!;
    }
}

internal sealed class OleDragFiles(Action requireEvent, List<string> files) : ICSharpAsyncProxy, IIndexedControlCollection
{
    // DISP_E_BADINDEX, with the description measured on this collection (#9385).
    private static readonly VBStandardError BadIndex = new(-2147352565, "Subscript out of range");
    private int version;

    internal Vb6Value Item(IReadOnlyList<Vb6Value> args)
    {
        requireEvent();
        return new Vb6Value(files[Index(args)]);
    }

    private int Index(IReadOnlyList<Vb6Value> args)
    {
        if (args.Count != 1)
            throw new VBRunTimeException(VBStandardError.WrongNumberOfArgumentsOrInvalidPropertyAssignment);
        var index = (long)VB6BuiltIns.NumericArgument(ObjectAsValue.Scalar(args[0], null), Vb6Value.ValueType.Long).Value!;
        if (index < 1 || index > files.Count) throw new VBRunTimeException(BadIndex);
        return (int)index - 1;
    }

    IEnumerable<Vb6Value> IIndexedControlCollection.EnumerateByIndex()
    {
        requireEvent();
        var started = version;
        for (var i = 0; ; i++)
        {
            requireEvent();
            if (version != started) throw new NotImplementedException("Changing DataObjectFiles during For Each is not implemented (#9385)");
            if (i == files.Count) yield break;
            yield return new Vb6Value(files[i]);
        }
    }

    void ICSharpProxy.Call(string method, List<Vb6Value> args) => throw new InvalidOperationException();

    public Task<Vb6Value?> CallAsync(string method, List<Vb6Value> args)
    {
        requireEvent();
        switch (method.ToUpperInvariant())
        {
            case "COUNT" when args.Count == 0: return Task.FromResult<Vb6Value?>(new Vb6Value((long)files.Count));
            case "ITEM": return Task.FromResult<Vb6Value?>(Item(args));
            case "ADD" when args is [{ Value: string path }]: files.Add(path); break;
            case "ADD" when args.Count > 0:
                throw new NotImplementedException("DataObjectFiles.Add with an index or a non-String path is not implemented (#9385)");
            case "REMOVE": files.RemoveAt(Index(args)); break;
            case "CLEAR" when args.Count == 0: files.Clear(); break;
            default: throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
        }
        version++;
        return Task.FromResult<Vb6Value?>(null);
    }
}
