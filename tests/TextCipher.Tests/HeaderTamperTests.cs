using System.Security.Cryptography;

namespace ConsoleApplication.Tests;

public class HeaderTamperTests
{
    private const string Password = "test-passphrase";

    [Theory]
    [InlineData(1)]
    [InlineData(1 + CipherFormat.SaltSize - 1)]
    [InlineData(1 + CipherFormat.SaltSize)]
    [InlineData(CipherFormat.HeaderSize - 1)]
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
