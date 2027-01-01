namespace ConsoleApplication.Tests;

public class RoundTripTests
{
    private const string Password = "test-passphrase";

    [Theory]
    [InlineData("Hello, world!")]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("line one\nline two\n")]
    [InlineData("tabs\tand  spaces")]
    [InlineData("CRLF\r\nline\r\n")]
    [InlineData("!@#$%^&*()_+-=[]{}|;':\",./<>?`~")]
    public void EncryptThenDecryptReturnsTheOriginalText(string original)
    {
        var encrypted = TextCipher.Encrypt(original, Password);

        var decrypted = TextCipher.Decrypt(encrypted, Password);

        Assert.Equal(original, decrypted);
    }

    [Fact]
    public void SupportsTextLongerThanASingleBlock()
    {
        var original = string.Concat(Enumerable.Repeat("The quick brown fox jumps over the lazy dog. 0123456789\n", 80));

        var decrypted = TextCipher.Decrypt(TextCipher.Encrypt(original, Password), Password);

        Assert.Equal(original, decrypted);
    }

    [Fact]
    public void ProducesPlainBase64Text()
    {
        var encrypted = TextCipher.Encrypt("Hello, world!", Password);

        Assert.NotEmpty(encrypted);
        Assert.All(encrypted, c => Assert.True(char.IsAsciiLetterOrDigit(c) || c is '+' or '/' or '='));
    }
}
