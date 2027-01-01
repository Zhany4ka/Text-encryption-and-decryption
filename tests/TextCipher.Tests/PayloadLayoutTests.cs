using System.Text;

namespace ConsoleApplication.Tests;

public class PayloadLayoutTests
{
    private const string Password = "test-passphrase";
    private const int SaltOffset = 1 + CipherFormat.IterationsSize;

    [Fact]
    public void PayloadStartsWithTheVersionTwoByteAndHasTheDocumentedLength()
    {
        const string text = "Hello";

        var payload = Convert.FromBase64String(TextCipher.Encrypt(text, Password));

        Assert.Equal(CipherFormat.Version2, payload[0]);
        Assert.Equal(CipherFormat.Version2HeaderSize + CipherFormat.TagSize
            + Encoding.UTF8.GetByteCount(text), payload.Length);
    }

    [Fact]
    public void EachEncryptionUsesAFreshSaltAndNonce()
    {
        var first = Convert.FromBase64String(TextCipher.Encrypt("same text", Password));
        var second = Convert.FromBase64String(TextCipher.Encrypt("same text", Password));

        var firstSalt = first.AsSpan(SaltOffset, CipherFormat.SaltSize);
        var secondSalt = second.AsSpan(SaltOffset, CipherFormat.SaltSize);
        var firstNonce = first.AsSpan(SaltOffset + CipherFormat.SaltSize, CipherFormat.NonceSize);
        var secondNonce = second.AsSpan(SaltOffset + CipherFormat.SaltSize, CipherFormat.NonceSize);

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
