namespace ConsoleApplication.Tests;

public class PayloadBuilderTests
{
    private const string Password = "test-passphrase";

    [Fact]
    public void SaltOfTheWrongLengthIsRejected()
    {
        Assert.Throws<ArgumentException>(() => TextCipher.BuildPayload(
            "data"u8, Password, new byte[CipherFormat.SaltSize - 1], new byte[CipherFormat.NonceSize]));
    }

    [Fact]
    public void NonceOfTheWrongLengthIsRejected()
    {
        Assert.Throws<ArgumentException>(() => TextCipher.BuildPayload(
            "data"u8, Password, new byte[CipherFormat.SaltSize], new byte[CipherFormat.NonceSize + 1]));
    }

    [Fact]
    public void BuilderStoresTheProvidedSaltAndNonceInTheHeader()
    {
        var salt = Convert.FromHexString("A0A1A2A3A4A5A6A7A8A9AAABACADAEAF");
        var nonce = Convert.FromHexString("B0B1B2B3B4B5B6B7B8B9BABB");

        var payload = TextCipher.BuildPayload("data"u8, Password, salt, nonce);

        Assert.Equal(CipherFormat.Version1, payload[0]);
        Assert.Equal(salt, payload.AsSpan(1, CipherFormat.SaltSize).ToArray());
        Assert.Equal(nonce, payload.AsSpan(1 + CipherFormat.SaltSize, CipherFormat.NonceSize).ToArray());
        Assert.Equal("data", TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }
}
