namespace ConsoleApplication.Tests;

public class UnicodeTests
{
    private const string Password = "test-passphrase";

    [Theory]
    [InlineData("Привет, мир! Ёё Ъъ Ыы Ээ Юю Яя")]
    [InlineData("こんにちは世界")]
    [InlineData("Hello 🌍🚀 — café naïve")]
    [InlineData("e\u0301 combining accent")]
    [InlineData("zero\u0000byte inside")]
    [InlineData("مرحبا بالعالم")]
    [InlineData("zero-width\u200B and no-break\u00A0spaces")]
    public void EncryptThenDecryptPreservesUnicodeText(string original)
    {
        var encrypted = TextCipher.Encrypt(original, Password);

        var decrypted = TextCipher.Decrypt(encrypted, Password);

        Assert.Equal(original, decrypted);
    }

    [Fact]
    public void EncryptingCyrillicDoesNotLeakThePlaintext()
    {
        const string original = "Секретное сообщение";

        var encrypted = TextCipher.Encrypt(original, Password);

        Assert.DoesNotContain(original, encrypted, StringComparison.Ordinal);
    }
}
