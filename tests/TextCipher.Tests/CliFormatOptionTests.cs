using System.Buffers.Binary;

namespace ConsoleApplication.Tests;

public class CliFormatOptionTests
{
    private const string Password = "test-passphrase";

    private static (int ExitCode, string Output, string Error) Run(string[] args, string stdin = "")
    {
        using var input = new StringReader(stdin);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = Cli.Run(args, input, output, error,
            name => name == Cli.PasswordVariable ? Password : null);
        return (code, output.ToString(), error.ToString());
    }

    private static byte[] Decode(string base64) => Convert.FromBase64String(base64.Trim());

    [Theory]
    [InlineData("1")]
    [InlineData("v1")]
    [InlineData("V1")]
    public void FormatOneIsAcceptedForEncryption(string format)
    {
        var encrypted = Run(new[] { "encrypt", "--format", format }, "Hello");

        Assert.Equal(0, encrypted.ExitCode);
        Assert.Equal("", encrypted.Error);
        var payload = Decode(encrypted.Output);
        Assert.Equal(CipherFormat.Version1, payload[0]);
        Assert.Equal(CipherFormat.HeaderSize + CipherFormat.TagSize + 5, payload.Length);

        var decrypted = Run(new[] { "decrypt" }, encrypted.Output);
        Assert.Equal(0, decrypted.ExitCode);
        Assert.Equal("Hello", decrypted.Output);
    }

    [Theory]
    [InlineData("2")]
    [InlineData("v2")]
    public void FormatTwoIsAcceptedForEncryption(string format)
    {
        var encrypted = Run(new[] { "encrypt", "--format", format }, "Hello");

        Assert.Equal(0, encrypted.ExitCode);
        var payload = Decode(encrypted.Output);
        Assert.Equal(CipherFormat.Version2, payload[0]);
        Assert.Equal(0, Run(new[] { "decrypt" }, encrypted.Output).ExitCode);
    }

    [Fact]
    public void DefaultFormatIsVersionTwoWithDefaultIterations()
    {
        var payload = Decode(Run(new[] { "encrypt" }, "Hello").Output);

        Assert.Equal(CipherFormat.Version2, payload[0]);
        Assert.Equal(CipherFormat.DefaultIterations,
            BinaryPrimitives.ReadInt32BigEndian(payload.AsSpan(1, CipherFormat.IterationsSize)));
    }

    [Fact]
    public void CustomIterationCountIsStoredInTheHeaderAndDecrypts()
    {
        var encrypted = Run(new[] { "encrypt", "--iterations", "100000" }, "Hello, Привет!");
        Assert.Equal(0, encrypted.ExitCode);

        var payload = Decode(encrypted.Output);
        Assert.Equal(CipherFormat.Version2, payload[0]);
        Assert.Equal(100_000,
            BinaryPrimitives.ReadInt32BigEndian(payload.AsSpan(1, CipherFormat.IterationsSize)));

        var decrypted = Run(new[] { "decrypt" }, encrypted.Output);
        Assert.Equal(0, decrypted.ExitCode);
        Assert.Equal("Hello, Привет!", decrypted.Output);
    }

    [Fact]
    public void FormatAndIterationsCanBeCombined()
    {
        var encrypted = Run(new[] { "encrypt", "--format", "2", "--iterations", "150000" }, "data");

        Assert.Equal(0, encrypted.ExitCode);
        Assert.Equal(150_000,
            BinaryPrimitives.ReadInt32BigEndian(Decode(encrypted.Output).AsSpan(1, CipherFormat.IterationsSize)));
    }

    [Fact]
    public void DecryptAutoDetectsBothVersions()
    {
        var legacy = Run(new[] { "encrypt", "--format", "1" }, "legacy text");
        var current = Run(new[] { "encrypt" }, "current text");

        Assert.Equal("legacy text", Run(new[] { "decrypt" }, legacy.Output).Output);
        Assert.Equal("current text", Run(new[] { "decrypt" }, current.Output).Output);
    }

    [Fact]
    public void IterationsWithFormatOneAreRejected()
    {
        var result = Run(new[] { "encrypt", "--format", "1", "--iterations", "100000" }, "data");

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("--iterations", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void DecryptRejectsFormatAndIterations()
    {
        var format = Run(new[] { "decrypt", "--format", "2" }, "data");
        var iterations = Run(new[] { "decrypt", "--iterations", "100000" }, "data");

        Assert.Equal(2, format.ExitCode);
        Assert.Contains("--format", format.Error, StringComparison.Ordinal);
        Assert.Equal(2, iterations.ExitCode);
        Assert.Contains("--iterations", iterations.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("3")]
    [InlineData("v3")]
    [InlineData("")]
    [InlineData("two")]
    public void InvalidFormatValuesAreUsageErrors(string format)
    {
        var result = Run(new[] { "encrypt", "--format", format }, "data");

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("format", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("99999")]
    [InlineData("10000001")]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("")]
    public void InvalidIterationValuesAreUsageErrors(string iterations)
    {
        var result = Run(new[] { "encrypt", "--iterations", iterations }, "data");

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("--iterations", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingFormatValueIsAUsageError()
    {
        var result = Run(new[] { "encrypt", "--format" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("requires a value", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void DuplicateFormatOptionIsRejected()
    {
        var result = Run(new[] { "encrypt", "--format", "2", "-f", "1" }, "data");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("--format", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void DuplicateIterationsOptionIsRejected()
    {
        var result = Run(new[] { "encrypt", "--iterations", "100000", "--iterations", "100000" }, "data");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("--iterations", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatOneEncryptionWorksWithFiles()
    {
        var directory = Path.Combine(Path.GetTempPath(), "textcipher-format-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var source = Path.Combine(directory, "plain.txt");
            var target = Path.Combine(directory, "legacy.enc");
            File.WriteAllText(source, "file text");

            var result = Run(new[] { "encrypt", "--format", "1", "--input", source, "--output", target });

            Assert.Equal(0, result.ExitCode);
            Assert.Equal(CipherFormat.Version1, Decode(File.ReadAllText(target))[0]);
            Assert.Equal("file text",
                Run(new[] { "decrypt", "--input", target }).Output);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
