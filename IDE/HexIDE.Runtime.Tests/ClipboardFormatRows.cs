using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Input;

namespace HexIDE.Runtime.Tests;

internal static class ClipboardFormatRows
{
    private static readonly int[] Queries = [.. Enumerable.Range(0, 18), -1, 32767, -16639, -16640];
    internal static readonly string ReadFormats = string.Join(Environment.NewLine, Queries.Select(format =>
        $"Debug.Print Clipboard.GetFormat({format.ToString(CultureInfo.InvariantCulture)})"));

    internal static IEnumerable<bool> Expected(int[] present) => Queries.Select(present.Contains);

    // text-clipboard.md, "Another application's data: GetFormat, GetText and GetData" (#5075, SP6).
    // Supply the formats the child wrote, using Avalonia's names, and expect Windows' synthesized formats too.
    public static TheoryData<string, string[], int[]> ExternalFormats => new()
    {
        { "bitmap", ["CF_BITMAP"], [2, 8, 17] },
        { "dib", ["CF_DIB"], [2, 8, 17] },
        { "emf", ["Unknown_Format_14"], [3, 14] },
        { "wmf", ["Unknown_Format_3"], [3, 14] },
        { "palette", ["Unknown_Format_9"], [9] },
        { "files", ["File"], [15] },
        { "html", ["HTML Format", "Text"], [1, 7, 13, 16] },
        { "rtf", ["Rich Text Format", "Text"], [1, 7, 13, 16, -16639] },
        { "rtfonly", ["Rich Text Format"], [-16639] },
        { "link", ["Link", "Unknown_Format_1"], [1, 7, 13, 16, -16640] },
        { "objectlink", ["ObjectLink", "Unknown_Format_1"], [1, 7, 13, 16] },
        { "ownerlink", ["OwnerLink", "Unknown_Format_1"], [1, 7, 13, 16] },
        { "unicode", ["Text"], [1, 7, 13, 16] },
        { "oem", ["Unknown_Format_7"], [1, 7, 13, 16] },
        { "sylk", ["Unknown_Format_4", "Unknown_Format_5", "Unknown_Format_1"], [1, 4, 5, 7, 13, 16] },
        { "private", ["HexIDE test format"], [] },
        { "empty", [], [] },
    };

    public static TheoryData<string, string[], int[]> PlatformFormats => new()
    {
        { "Windows DIBV5", ["CF_DIBV5"], [2, 8, 17] },
        { "Windows locale companion", ["Unknown_Format_16"], [1, 7, 13, 16] },
        { "Linux PNG", ["image/png"], [2, 8, 17] },
        { "Linux text", ["text/plain;charset=utf-8"], [1, 7, 13, 16] },
        { "Linux files", ["text/uri-list"], [15] },
        { "Linux RTF", ["text/rtf"], [-16639] },
        { "Linux HTML", ["text/html"], [] },
        { "Mac PNG", ["public.png"], [2, 8, 17] },
        { "Mac text", ["public.utf8-plain-text"], [1, 7, 13, 16] },
        { "Mac files", ["public.file-url"], [15] },
        { "Mac RTF", ["public.rtf"], [-16639] },
        { "Mac HTML", ["public.html"], [] },
    };

    // The well-formed and absent Link results are in #5075's oracle. The malformed rows are specified in its last comment.
    public static TheoryData<string, string, string, string> Links => new()
    {
        { "Excel", "Link", "Excel\0[Book1]Sheet1\0R1C1:R2C2\0\0", "Excel|[Book1]Sheet1!R1C1:R2C2" },
        { "ANSI", "Link", "Excel\0Café\0R1C1\0", "Excel|Café!R1C1" },
        { "missing item", "Link", "Excel\0[Book1]Sheet1\0", "" },
        { "missing item terminator", "Link", "Excel\0[Book1]Sheet1\0R1C1:R2C2", "" },
        { "empty", "Link", "", "" },
        { "ObjectLink", "ObjectLink", "Excel\0[Book1]Sheet1\0R1C1:R2C2\0\0", "" },
        { "OwnerLink", "OwnerLink", "Excel\0[Book1]Sheet1\0R1C1:R2C2\0\0", "" },
    };

    internal static DataFormat HostFormat(string name) => name switch
    {
        "Text" => DataFormat.Text,
        "File" => DataFormat.File,
        _ => DataFormat.CreateBytesPlatformFormat(name),
    };

    internal static DataTransfer Transfer(DataFormat<byte[]> format, byte[] bytes)
    {
        var item = new DataTransferItem();
        item.Set(format, bytes);
        var data = new DataTransfer();
        data.Add(item);
        return data;
    }
}
