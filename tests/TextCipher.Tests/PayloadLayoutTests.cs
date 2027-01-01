namespace ConsoleApplication.Tests;

public class PayloadLayoutTests
{
    private const string Password = "test-passphrase";

    [Fact]
    public void PayloadStartsWithTheVersionByteAndHasTheDocumentedLength()
    {
        const string text = "Hello";

        var payload = Convert.FromBase64String(TextCipher.Encrypt(text, Password));

        Assert.Equal(CipherFormat.Version1, payload[0]);
        Assert.Equal(1 + CipherFormat.SaltSize + CipherFormat.NonceSize + CipherFormat.TagSize
            + System.Text.Encoding.UTF8.GetByteCount(text), payload.Length);
    }

    [Fact]
    public void EachEncryptionUsesAFreshSaltAndNonce()
    {
        var first = Convert.FromBase64String(TextCipher.Encrypt("same text", Password));
        var second = Convert.FromBase64String(TextCipher.Encrypt("same text", Password));

        var firstSalt = first.AsSpan(1, CipherFormat.SaltSize);
        var secondSalt = second.AsSpan(1, CipherFormat.SaltSize);
        var firstNonce = first.AsSpan(1 + CipherFormat.SaltSize, CipherFormat.NonceSize);
        var secondNonce = second.AsSpan(1 + CipherFormat.SaltSize, CipherFormat.NonceSize);

        Assert.False(firstSalt.SequenceEqual(secondSalt));
        Assert.False(firstNonce.SequenceEqual(secondNonce));
    }

    [Fact]
    public void EncryptingTheSameTextTwiceProducesDifferentMessages()
    {
        var first = TextCipher.Encrypt("same text", Password);
        var second = TextCipher.Encrypt("same text", Password);

        Assert.NotEqual(first, second);
    }
}
