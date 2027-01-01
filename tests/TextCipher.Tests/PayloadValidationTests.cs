using System.Security.Cryptography;

namespace ConsoleApplication.Tests;

public class PayloadValidationTests
{
    private const string Password = "test-passphrase";

    [Theory]
    [InlineData("")]
    [InlineData("   \n\t")]
    [InlineData("not base64 at all !!")]
    [InlineData("AAAA")]
    public void MalformedOrTooShortInputIsRejected(string input)
    {
        Assert.Throws<FormatException>(() => TextCipher.Decrypt(input, Password));
    }

    [Fact]
    public void PayloadOneByteShorterThanHeaderAndTagIsRejected()
    {
        var payload = new byte[CipherFormat.HeaderSize + CipherFormat.TagSize - 1];
        payload[0] = CipherFormat.Version1;

        Assert.Throws<FormatException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Fact]
    public void PayloadOfMinimumLengthIsPassedToAuthentication()
    {
        var payload = new byte[CipherFormat.HeaderSize + CipherFormat.TagSize];
        payload[0] = CipherFormat.Version1;

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Fact]
    public void TruncatedCiphertextFailsAuthentication()
    {
        var payload = Convert.FromBase64String(
            TextCipher.Encrypt("a message long enough to survive truncation", Password));
        var truncated = payload.AsSpan(0, payload.Length - 1).ToArray();

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(truncated), Password));
    }

    [Fact]
    public void TruncatedPayloadBelowMinimumLengthIsRejected()
    {
        var payload = Convert.FromBase64String(TextCipher.Encrypt("hi", Password));
        var truncated = payload.AsSpan(0, CipherFormat.HeaderSize + CipherFormat.TagSize - 1).ToArray();

        Assert.Throws<FormatException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(truncated), Password));
    }

    [Fact]
    public void AppendingAnExtraByteFailsAuthentication()
    {
        var payload = Convert.FromBase64String(TextCipher.Encrypt("top secret", Password));
        Array.Resize(ref payload, payload.Length + 1);

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Fact]
    public void WhitespaceInsideBase64IsIgnored()
    {
        const string original = "Hello, world!";
        var encrypted = TextCipher.EncryptWithOptions(
            original, Password, CipherFormat.Version2, 100_000);
        var builder = new System.Text.StringBuilder();
        for (var index = 0; index < encrypted.Length; index++)
        {
            if (index > 0 && index % 10 == 0)
                builder.Append(index % 20 == 0 ? "\n" : " \t");
            builder.Append(encrypted[index]);
        }

        Assert.Equal(original, TextCipher.Decrypt(builder.ToString(), Password));
    }

    [Fact]
    public void LeadingAndTrailingWhitespaceIsIgnored()
    {
        const string original = "Hello, world!";
        var encrypted = TextCipher.EncryptWithOptions(
            original, Password, CipherFormat.Version2, 100_000);

        Assert.Equal(original, TextCipher.Decrypt(" \n\t" + encrypted + "\r\n ", Password));
    }

    [Fact]
    public void Base64WithoutRequiredPaddingIsRejected()
    {
        var encrypted = TextCipher.EncryptWithOptions("", Password, CipherFormat.Version2, 100_000);
        Assert.EndsWith("==", encrypted, StringComparison.Ordinal);

        var unpadded = encrypted.TrimEnd('=');

        Assert.Throws<FormatException>(() => TextCipher.Decrypt(unpadded, Password));
    }

    [Fact]
    public void NonBase64CharactersAreRejected()
    {
        var encrypted = TextCipher.EncryptWithOptions("Hi", Password, CipherFormat.Version2, 100_000);
        var broken = "!" + encrypted[1..];

        Assert.Throws<FormatException>(() => TextCipher.Decrypt(broken, Password));
    }
}
