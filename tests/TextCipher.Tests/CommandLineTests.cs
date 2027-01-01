namespace ConsoleApplication.Tests;

public class CommandLineTests
{
    [Fact]
    public void ParsesTheEncryptCommand()
    {
        Assert.Equal(Command.Encrypt, CommandLine.Parse(new[] { "encrypt" }).Command);
    }

    [Fact]
    public void ParsesTheDecryptCommand()
    {
        Assert.Equal(Command.Decrypt, CommandLine.Parse(new[] { "decrypt" }).Command);
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("help")]
    public void ParsesHelpAliases(string argument)
    {
        Assert.Equal(Command.Help, CommandLine.Parse(new[] { argument }).Command);
    }

    [Fact]
    public void ParsesTheVersionOption()
    {
        Assert.Equal(Command.Version, CommandLine.Parse(new[] { "--version" }).Command);
    }

    [Fact]
    public void MissingCommandIsAUsageError()
    {
        Assert.Throws<UsageException>(() => CommandLine.Parse(Array.Empty<string>()));
    }

    [Fact]
    public void ExtraPositionalArgumentsAreAUsageError()
    {
        Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "encrypt", "extra" }));
    }

    [Theory]
    [InlineData("enc")]
    [InlineData("ENCRYPT")]
    [InlineData("encode")]
    [InlineData("--verbose")]
    public void UnknownCommandsAreAUsageError(string argument)
    {
        var error = Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { argument }));

        Assert.Contains(argument, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UsageMentionsCommandsOptionsAndThePassphraseVariable()
    {
        Assert.Contains("encrypt", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("decrypt", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("--help", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("--version", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("--input", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("--output", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("TEXT_CIPHER_PASSWORD", CommandLine.Usage, StringComparison.Ordinal);
    }

    [Fact]
    public void VersionIsASemanticVersionWithoutBuildMetadata()
    {
        Assert.Matches(@"^\d+\.\d+\.\d+$", CommandLine.Version);
    }

    [Fact]
    public void DefaultsUseStandardInputAndOutput()
    {
        var options = CommandLine.Parse(new[] { "encrypt" });

        Assert.Null(options.InputPath);
        Assert.Null(options.OutputPath);
    }

    [Fact]
    public void ParsesLongInputAndOutputOptions()
    {
        var options = CommandLine.Parse(
            new[] { "encrypt", "--input", "plain.txt", "--output", "cipher.txt" });

        Assert.Equal(Command.Encrypt, options.Command);
        Assert.Equal("plain.txt", options.InputPath);
        Assert.Equal("cipher.txt", options.OutputPath);
    }

    [Fact]
    public void ParsesShortInputAndOutputOptions()
    {
        var options = CommandLine.Parse(
            new[] { "decrypt", "-i", "cipher.txt", "-o", "plain.txt" });

        Assert.Equal(Command.Decrypt, options.Command);
        Assert.Equal("cipher.txt", options.InputPath);
        Assert.Equal("plain.txt", options.OutputPath);
    }

    [Fact]
    public void DashPathsAreKeptForStandardStreams()
    {
        var options = CommandLine.Parse(
            new[] { "encrypt", "--input", "-", "--output", "-" });

        Assert.Equal("-", options.InputPath);
        Assert.Equal("-", options.OutputPath);
    }

    [Theory]
    [InlineData("--input")]
    [InlineData("--output")]
    [InlineData("-i")]
    [InlineData("-o")]
    public void OptionsWithoutValuesAreRejected(string option)
    {
        var error = Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "encrypt", option }));

        Assert.Contains("requires a value", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DuplicateInputOptionIsRejected()
    {
        var error = Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "encrypt", "--input", "a", "-i", "b" }));

        Assert.Contains("--input", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DuplicateOutputOptionIsRejected()
    {
        var error = Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "encrypt", "--output", "a", "-o", "b" }));

        Assert.Contains("--output", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnknownOptionNamesTheOption()
    {
        var error = Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "decrypt", "--bogus" }));

        Assert.Contains("--bogus", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void HelpDoesNotAcceptOptions()
    {
        Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "--help", "--input", "x" }));
    }

    [Fact]
    public void VersionDoesNotAcceptOptions()
    {
        Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "--version", "--input", "x" }));
    }
}
