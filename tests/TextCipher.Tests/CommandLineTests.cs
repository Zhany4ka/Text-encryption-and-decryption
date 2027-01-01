namespace ConsoleApplication.Tests;

public class CommandLineTests
{
    [Fact]
    public void ParsesTheEncryptCommand()
    {
        Assert.Equal(Command.Encrypt, CommandLine.ParseCommand(new[] { "encrypt" }));
    }

    [Fact]
    public void ParsesTheDecryptCommand()
    {
        Assert.Equal(Command.Decrypt, CommandLine.ParseCommand(new[] { "decrypt" }));
    }

    [Fact]
    public void MissingCommandIsAUsageError()
    {
        Assert.Throws<UsageException>(() => CommandLine.ParseCommand(Array.Empty<string>()));
    }

    [Fact]
    public void ExtraArgumentsAreAUsageError()
    {
        Assert.Throws<UsageException>(
            () => CommandLine.ParseCommand(new[] { "encrypt", "extra" }));
    }

    [Theory]
    [InlineData("enc")]
    [InlineData("ENCRYPT")]
    [InlineData("encode")]
    public void UnknownCommandsAreAUsageError(string argument)
    {
        var error = Assert.Throws<UsageException>(
            () => CommandLine.ParseCommand(new[] { argument }));

        Assert.Contains(argument, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UsageMentionsCommandsAndThePassphraseVariable()
    {
        Assert.Contains("encrypt", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("decrypt", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("TEXT_CIPHER_PASSWORD", CommandLine.Usage, StringComparison.Ordinal);
    }
}
