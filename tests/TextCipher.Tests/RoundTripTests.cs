namespace ConsoleApplication.Tests;

public class RoundTripTests
{
    [Fact]
    public void EncryptThenDecryptReturnsTheOriginalText()
    {
        const string original = "Hello, world!";

        var encrypted = TextCipher.Encrypt(original, "test-passphrase");
        var decrypted = TextCipher.Decrypt(encrypted, "test-passphrase");

        Assert.Equal(original, decrypted);
    }
}
