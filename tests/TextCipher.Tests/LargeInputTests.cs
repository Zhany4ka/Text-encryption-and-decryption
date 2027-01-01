namespace ConsoleApplication.Tests;

public class LargeInputTests
{
    private const string Password = "test-passphrase";

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(17)]
    [InlineData(31)]
    [InlineData(32)]
    [InlineData(33)]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    public void RoundTripsAtBlockBoundaryLengths(int length)
    {
        var original = new string('a', length);

        var decrypted = TextCipher.Decrypt(TextCipher.Encrypt(original, Password), Password);

        Assert.Equal(original, decrypted);
    }

    [Fact]
    public void RoundTripsAMegabyteOfAsciiText()
    {
        var original = new string('x', 1_000_000);

        var decrypted = TextCipher.Decrypt(TextCipher.Encrypt(original, Password), Password);

        Assert.Equal(original, decrypted);
    }

    [Fact]
    public void RoundTripsLargeMultibyteText()
    {
        var original = string.Concat(Enumerable.Repeat("Привет, мир! ", 10_000));

        var decrypted = TextCipher.Decrypt(TextCipher.Encrypt(original, Password), Password);

        Assert.Equal(original, decrypted);
    }
}
