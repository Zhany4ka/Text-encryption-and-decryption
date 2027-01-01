namespace ConsoleApplication.Tests;

public class UnsupportedVersionTests
{
    private const string Password = "test-passphrase";

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(255)]
    public void UnknownVersionIsRejectedAsUnsupported(byte version)
    {
        var payload = Convert.FromBase64String(TextCipher.Encrypt("top secret", Password));
        payload[0] = version;

        var error = Assert.Throws<FormatException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));

        Assert.Contains("Unsupported", error.Message, StringComparison.Ordinal);
    }
}
