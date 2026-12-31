using Avalonia.Input;
using Avalonia.Platform.Storage;

namespace HexIDE.Runtime.Interpreter;

/// <summary>The DataObject lent to one OLE event (#9385). Its payload is independent of the native drag callback, once <see cref="ReadAll"/> has been called.</summary>
internal sealed class OleDragData : ICSharpAsyncProxy
{
    private readonly bool hasText, hasRtf, hasFiles;
    private readonly List<string> files = [];
    private IDataTransfer? source;
    private string? text, rtf;
    private bool textRead, rtfRead, filesRead;
    private bool valid = true;
    private OleDragFiles? paths;

    internal OleDragData(IDataTransfer source)
    {
        this.source = source;
        var formats = source.Formats;
        hasText = formats.Contains(DataFormat.Text);
        hasRtf = formats.Contains(AvaloniaTextClipboard.RtfFormat);
        hasFiles = formats.Contains(DataFormat.File);
    }

    internal bool HoldsFiles => hasFiles;

    /// <summary>
    /// Takes over what hasn't been read yet, and lets go of the source: it can release its data as soon as the native callback returns. Before a drop's event, and for
    /// a handler on the way that hasn't ended by then. Otherwise only what the program asks for is read, since a move comes many times a second.
    /// </summary>
    internal void ReadAll()
    {
        _ = Text;
        _ = Rtf;
        _ = Files;
        source = null;
    }

    private string? Text
    {
        get
        {
            if (!textRead && hasText && source?.TryGetText() is { } value) text = VbClipboard.AnsiText(value);
            textRead = true;
            return text;
        }
    }

    private string? Rtf
    {
        get
        {
            if (!rtfRead && hasRtf && source?.TryGetValue(AvaloniaTextClipboard.RtfFormat) is { } value) rtf = AvaloniaTextClipboard.DecodeRtf(value);
            rtfRead = true;
            return rtf;
        }
    }

    private List<string> Files
    {
        get
        {
            if (!filesRead && hasFiles && source?.TryGetFiles() is { } items)
                foreach (var item in items)
                    if (item.TryGetLocalPath() is { } path)
                        files.Add(path);
            filesRead = true;
            return files;
        }
    }

    internal void Expire()
    {
        valid = false;
        source = null;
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
                paths ??= new OleDragFiles(RequireEvent, Files);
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
                var value = format switch { 1 => Text, -16639 => Rtf, _ => null };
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
