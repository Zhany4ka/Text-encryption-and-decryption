using System.Text.Json;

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
            "payload-bytes: 54",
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
            "payload-bytes: 50",
        }, Lines(result.Output));
    }

    [Fact]
    public void InspectReportsZeroCiphertextBytesForEmptyPlaintext()
    {
        var message = Convert.ToBase64String(TextCipher.BuildPayload(
            ReadOnlySpan<byte>.Empty, Password, CipherFormat.Version2, 100_000,
            new byte[CipherFormat.SaltSize], new byte[CipherFormat.NonceSize]));

        var result = Run(new[] { "inspect" }, message);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(new[]
        {
            "version: 2",
            "iterations: 100000",
            $"salt: {new string('0', 32)}",
            $"nonce: {new string('0', 24)}",
            "ciphertext-bytes: 0",
            "payload-bytes: 49",
        }, Lines(result.Output));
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
    public void InspectJsonProducesMachineReadableHeader()
    {
        var salt = Convert.FromHexString("000102030405060708090A0B0C0D0E0F");
        var nonce = Convert.FromHexString("101112131415161718191A1B");
        var payload = TextCipher.BuildPayload("Привет"u8, Password,
            CipherFormat.Version2, 100_000, salt, nonce);
        var message = Convert.ToBase64String(payload);

        var result = Run(new[] { "inspect", "--json" }, message,
            _ => throw new InvalidOperationException("no password expected"));

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("", result.Error);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.Equal(2, root.GetProperty("version").GetInt32());
        Assert.Equal(100_000, root.GetProperty("iterations").GetInt32());
        Assert.Equal("000102030405060708090a0b0c0d0e0f", root.GetProperty("salt").GetString());
        Assert.Equal("101112131415161718191a1b", root.GetProperty("nonce").GetString());
        Assert.Equal(12, root.GetProperty("ciphertextBytes").GetInt32());
        Assert.Equal(61, root.GetProperty("payloadBytes").GetInt32());
    }

    [Fact]
    public void InspectJsonForVersion1ReportsTheFixedCost()
    {
        var message = TextCipher.EncryptWithParameters("Hello", Password,
            new byte[CipherFormat.SaltSize], new byte[CipherFormat.NonceSize]);

        var result = Run(new[] { "inspect", "--json" }, message);

        using var document = JsonDocument.Parse(result.Output);
        Assert.Equal(1, document.RootElement.GetProperty("version").GetInt32());
        Assert.Equal(600_000, document.RootElement.GetProperty("iterations").GetInt32());
        Assert.Equal(5, document.RootElement.GetProperty("ciphertextBytes").GetInt32());
        Assert.Equal(50, document.RootElement.GetProperty("payloadBytes").GetInt32());
    }

    [Fact]
    public void InspectJsonCanBeWrittenToAFile()
    {
        var target = Path.Combine(_directory, "report.json");
        var message = TextCipher.EncryptWithOptions(
            "Hello", Password, CipherFormat.Version2, 100_000);

        var result = Run(new[] { "inspect", "--json", "--output", target }, message);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("", result.Output);
        using var document = JsonDocument.Parse(File.ReadAllText(target));
        Assert.Equal(2, document.RootElement.GetProperty("version").GetInt32());
    }

    [Fact]
    public void InspectRejectsDuplicateJsonOption()
    {
        var result = Run(new[] { "inspect", "--json", "--json" }, "AAAA");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("--json", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void EncryptRejectsTheJsonOption()
    {
        var result = Run(new[] { "encrypt", "--json" }, "HELLO");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("--json", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void DecryptRejectsTheJsonOption()
    {
        var result = Run(new[] { "decrypt", "--json" }, "AAAA");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("--json", result.Error, StringComparison.Ordinal);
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
