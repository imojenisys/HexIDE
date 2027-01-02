using HexIDE.AIChat.Views;

namespace HexIDE.Tests.AIChat;

public class ChatTranscriptTests
{
    [Fact]
    public void UserMessagesKeepTheirTextWithoutParsingFences()
    {
        const string text = "**example**\r\n\r\n```vb\r\nOption Explicit\r\n```";
        var message = new ChatMessageViewModel("user", text);

        message.Parts.Should().BeEmpty();
        message.RawContent.Should().Be(text);
    }
}
