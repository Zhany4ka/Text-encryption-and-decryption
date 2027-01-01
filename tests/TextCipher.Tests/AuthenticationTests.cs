using System.Security.Cryptography;

namespace ConsoleApplication.Tests;

public class AuthenticationTests
{
    private const string Password = "test-passphrase";

    [Fact]
    public void WrongPasswordIsRejected()
    {
        var encrypted = TextCipher.Encrypt("top secret", Password);

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(encrypted, "not-the-passphrase"));
    }

    [Fact]
    public void FlippingACiphertextBitIsRejected()
    {
        var payload = Convert.FromBase64String(TextCipher.Encrypt("top secret", Password));
        payload[^1] ^= 0x01;

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Fact]
    public void FlippingAnAuthenticationTagBitIsRejected()
    {
        var payload = Convert.FromBase64String(TextCipher.Encrypt("top secret", Password));
        payload[CipherFormat.Version2HeaderSize] ^= 0x80;

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Fact]
    public void FlippingATagBitOnAnEmptyPlaintextIsRejected()
    {
        var payload = Convert.FromBase64String(TextCipher.Encrypt(string.Empty, Password));
        payload[CipherFormat.Version2HeaderSize + CipherFormat.TagSize - 1] ^= 0x01;

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }
}
