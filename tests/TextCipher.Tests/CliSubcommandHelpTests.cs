namespace ConsoleApplication.Tests;

public class CliSubcommandHelpTests
{
    private static (int ExitCode, string Output, string Error) Run(string[] args)
    {
        using var input = new StringReader(string.Empty);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = Cli.Run(args, input, output, error,
            _ => throw new InvalidOperationException("help must not read passphrase sources"));
        return (code, output.ToString(), error.ToString());
    }

    [Theory]
    [InlineData("encrypt")]
    [InlineData("decrypt")]
    [InlineData("inspect")]
    [InlineData("verify")]
    public void LongHelpOptionWorksForEveryCommand(string command)
    {
        var result = Run(new[] { command, "--help" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("", result.Error);
        Assert.Contains("Usage: TextCipher", result.Output, StringComparison.Ordinal);
        Assert.Contains("--input", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Unknown option", result.Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("encrypt")]
    [InlineData("decrypt")]
    [InlineData("inspect")]
    [InlineData("verify")]
    public void ShortHelpOptionWorksForEveryCommand(string command)
    {
        var result = Run(new[] { command, "-h" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("", result.Error);
        Assert.Contains("Usage: TextCipher", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void HelpWinsOverOtherOptionsThatComeBeforeIt()
    {
        var result = Run(new[] { "encrypt", "--input", "missing.txt", "--wrap", "--help" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("", result.Error);
        Assert.Contains("Usage: TextCipher", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void HelpDoesNotAskForAPassphrase()
    {
        var result = Run(new[] { "verify", "--json", "--help" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("", result.Error);
        Assert.Contains("Usage: TextCipher", result.Output, StringComparison.Ordinal);
    }
}
