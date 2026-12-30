using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// Which character message Avalonia mustn't ignore on Windows (#9058). That it arrives takes real keys in a real window: 1,365 letters in 24 programs, with none lost and up to seven
/// of sixty before (sw85), and 24 programs with the Korean input method (sw89).
/// </summary>
public class DroppedLettersTests
{
    [Theory]
    [InlineData('a', true, false, true)]
    [InlineData(' ', true, false, true)]
    // A button's Space, or a letter that a menu has taken.
    [InlineData(' ', true, true, false)]
    [InlineData('f', true, true, false)]
    // What an input method has made, and a character without a key.
    [InlineData('か', false, false, false)]
    // Avalonia makes no text of these, and Ctrl+V comes as one.
    [InlineData('\b', true, false, false)]
    [InlineData((char)22, true, false, false)]
    public void Only_the_letter_of_a_key_that_nobody_handled_has_to_arrive(char character, bool ownKey, bool handled, bool expected)
    {
        DroppedLetters.Belongs(character, ownKey, handled).Should().Be(expected);
    }
}
