using System.Security.Cryptography;

namespace ConsoleApplication.Tests;

public class HeaderTamperTests
{
    private const string Password = "test-passphrase";
    private const int SaltOffset = 1 + CipherFormat.IterationsSize;

    [Theory]
    [InlineData(SaltOffset)]
    [InlineData(SaltOffset + CipherFormat.SaltSize - 1)]
    [InlineData(SaltOffset + CipherFormat.SaltSize)]
    [InlineData(CipherFormat.Version2HeaderSize - 1)]
    public void FlippingASaltOrNonceByteIsRejected(int index)
    {
        var payload = Convert.FromBase64String(TextCipher.Encrypt("top secret", Password));
        payload[index] ^= 0x01;

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Fact]
    public void FlippingTheVersionByteIsRejectedAsUnsupported()
    {
        var payload = Convert.FromBase64String(TextCipher.Encrypt("top secret", Password));
        payload[0] = 0;

        Assert.Throws<FormatException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }
}
