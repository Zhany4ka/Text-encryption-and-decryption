namespace ConsoleApplication.Tests;

public sealed class InspectCommandTests : IDisposable
{
    private const string Password = "test-passphrase";
    private readonly string _directory;

    public InspectCommandTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "textcipher-inspect-" + Guid.NewGuid().ToString("N"));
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

    private static (int ExitCode, string Output, string Error) Run(
        string[] args,
        string stdin = "",
        Func<string, string?>? environment = null)
    {
        using var input = new StringReader(stdin);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = Cli.Run(args, input, output, error,
            environment ?? (_ => Password));
        return (code, output.ToString(), error.ToString());
    }

    private static string[] Lines(string output) => output.TrimEnd('\n').Split('\n');

    [Fact]
    public void InspectPrintsTheVersion2HeaderWithoutThePassphrase()
    {
        var message = TextCipher.EncryptWithOptions(
            "Hello", Password, CipherFormat.Version2, 100_000);
        var payload = Convert.FromBase64String(message);
        var salt = Convert.ToHexString(
            payload.AsSpan(1 + CipherFormat.IterationsSize, CipherFormat.SaltSize)).ToLowerInvariant();
        var nonce = Convert.ToHexString(
            payload.AsSpan(1 + CipherFormat.IterationsSize + CipherFormat.SaltSize,
                CipherFormat.NonceSize)).ToLowerInvariant();

        var result = Run(new[] { "inspect" }, message, _ => throw new InvalidOperationException("no password expected"));

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("", result.Error);
        Assert.Equal(new[]
        {
            "version: 2",
            "iterations: 100000",
            $"salt: {salt}",
            $"nonce: {nonce}",
            "ciphertext-bytes: 5",
        }, Lines(result.Output));
        Assert.Equal(32, salt.Length);
        Assert.Equal(24, nonce.Length);
    }

    [Fact]
    public void InspectPrintsTheVersion1Header()
    {
        var payload = TextCipher.BuildPayload(
            "Hello"u8, Password,
            new byte[CipherFormat.SaltSize], new byte[CipherFormat.NonceSize]);
        var message = Convert.ToBase64String(payload);

        var result = Run(new[] { "inspect" }, message);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(new[]
        {
            "version: 1",
            "iterations: 600000",
            $"salt: {new string('0', 32)}",
            $"nonce: {new string('0', 24)}",
            "ciphertext-bytes: 5",
        }, Lines(result.Output));
    }

    [Fact]
    public void InspectReportsZeroCiphertextBytesForEmptyPlaintext()
    {
        var message = TextCipher.EncryptWithOptions(
            string.Empty, Password, CipherFormat.Version2, 100_000);

        var result = Run(new[] { "inspect" }, message);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("ciphertext-bytes: 0", Lines(result.Output)[^1]);
    }

    [Theory]
    [InlineData("not base64 !!")]
    [InlineData("")]
    [InlineData("AAAA")]
    public void InspectRejectsMalformedInput(string input)
    {
        var result = Run(new[] { "inspect" }, input);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("Inspect failed", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void InspectRejectsAnUnknownVersion()
    {
        var payload = new byte[CipherFormat.Version2HeaderSize + CipherFormat.TagSize];
        payload[0] = 9;

        var result = Run(new[] { "inspect" }, Convert.ToBase64String(payload));

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Inspect failed", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void InspectRejectsOutOfRangeIterationCounts()
    {
        var payload = new byte[CipherFormat.Version2HeaderSize + CipherFormat.TagSize];
        payload[0] = CipherFormat.Version2;

        var result = Run(new[] { "inspect" }, Convert.ToBase64String(payload));

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Inspect failed", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void InspectReadsAndWritesFiles()
    {
        var source = Path.Combine(_directory, "message.txt");
        var target = Path.Combine(_directory, "report.txt");
        File.WriteAllText(source, TextCipher.EncryptWithOptions(
            "file text", Password, CipherFormat.Version2, 100_000));

        var result = Run(new[] { "inspect", "--input", source, "--output", target });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("", result.Output);
        var report = File.ReadAllText(target);
        Assert.Contains("version: 2", report, StringComparison.Ordinal);
        Assert.Contains("iterations: 100000", report, StringComparison.Ordinal);
        Assert.Contains("ciphertext-bytes: 9", report, StringComparison.Ordinal);
    }

    [Fact]
    public void InspectReportsAMissingInputFileAsAnIoError()
    {
        var result = Run(new[] { "inspect", "--input", Path.Combine(_directory, "missing.txt") });

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("I/O error", result.Error, StringComparison.Ordinal);
    }

    public static IEnumerable<object[]> EncryptionOnlyOptions => new[]
    {
        new object[] { new[] { "--format", "2" } },
        new object[] { new[] { "--iterations", "100000" } },
        new object[] { new[] { "--password-file", "pass.txt" } },
        new object[] { new[] { "--wrap" } },
    };

    [Theory]
    [MemberData(nameof(EncryptionOnlyOptions))]
    public void InspectRejectsEncryptionOnlyOptions(string[] options)
    {
        var result = Run(new[] { "inspect" }.Concat(options).ToArray(), "AAAA");

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("inspect", result.Error, StringComparison.Ordinal);
    }
}
