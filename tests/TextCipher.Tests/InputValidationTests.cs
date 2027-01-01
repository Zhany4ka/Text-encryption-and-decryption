namespace ConsoleApplication.Tests;

public class InputValidationTests
{
    private const string Password = "test-passphrase";

    [Fact]
    public void AnUnpairedHighSurrogateIsRejectedOnEncryption()
    {
        var input = "before " + (char)0xD800 + " after";

        Assert.ThrowsAny<ArgumentException>(() => TextCipher.Encrypt(input, Password));
    }

    [Fact]
    public void AnUnpairedLowSurrogateIsRejectedOnEncryption()
    {
        var input = "before " + (char)0xDC00 + " after";

        Assert.ThrowsAny<ArgumentException>(() => TextCipher.Encrypt(input, Password));
    }

    [Fact]
    public void AValidSurrogatePairIsAccepted()
    {
        var input = "rocket " + char.ConvertFromUtf32(0x1F680);

        var decrypted = TextCipher.Decrypt(TextCipher.Encrypt(input, Password), Password);

        Assert.Equal(input, decrypted);
    }
}
