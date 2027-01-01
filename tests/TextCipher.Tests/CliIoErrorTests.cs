namespace ConsoleApplication.Tests;

public sealed class CliIoErrorTests : IDisposable
{
    private const string Password = "test-passphrase";
    private readonly string _directory;

    public CliIoErrorTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "textcipher-io-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static (int ExitCode, string Output, string Error) Run(string[] args, string stdin = "")
    {
        using var input = new StringReader(stdin);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = Cli.Run(args, input, output, error,
            name => name == Cli.PasswordVariable ? Password : null);
        return (code, output.ToString(), error.ToString());
    }

    private string Missing(string name) => Path.Combine(_directory, name);

    [Theory]
    [InlineData("encrypt")]
    [InlineData("decrypt")]
    [InlineData("inspect")]
    [InlineData("verify")]
    public void MissingInputFileErrorsNameTheReadAction(string command)
    {
        var result = Run(new[] { command, "--input", Missing("missing.txt") });

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("I/O error: cannot read input", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingPasswordFileErrorNamesThePassphraseFile()
    {
        var result = Run(new[] { "encrypt", "--password-file", Missing("missing-pass.txt") }, "data");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("I/O error: cannot read passphrase file", result.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("encrypt")]
    [InlineData("inspect")]
    [InlineData("verify")]
    public void UnwritableOutputErrorsNameTheWriteAction(string command)
    {
        var target = Path.Combine(_directory, "taken");
        Directory.CreateDirectory(target);

        var args = command switch
        {
            "encrypt" => new[] { "encrypt", "--output", target },
            "inspect" => new[] { "inspect", "--json", "--output", target },
            _ => new[] { "verify", "--output", target },
        };
        var stdin = command switch
        {
            "encrypt" => "data",
            "inspect" => Convert.ToBase64String(TextCipher.BuildPayload(
                "data"u8, Password, CipherFormat.Version2, 100_000,
                new byte[CipherFormat.SaltSize], new byte[CipherFormat.NonceSize])),
            _ => TextCipher.EncryptWithOptions(
                "data", Password, CipherFormat.Version2, 100_000),
        };

        var result = Run(args, stdin);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("I/O error: cannot write output", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void DecryptionFailureIsNotReportedAsAnIoError()
    {
        var result = Run(new[] { "decrypt" }, "not base64 !!");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("Decryption failed", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("I/O error", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void SuccessfulRunsWriteNoErrorOutput()
    {
        var source = Path.Combine(_directory, "plain.txt");
        var target = Path.Combine(_directory, "out.txt");
        File.WriteAllText(source, "Hello");

        var result = Run(new[] { "encrypt", "--iterations", "100000", "-i", source, "-o", target });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Equal("", result.Error);
        Assert.Equal("Hello", Run(new[] { "decrypt", "-i", target }).Output);
    }
}
