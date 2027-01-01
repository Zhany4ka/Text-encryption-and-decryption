using System.Security.Cryptography;
using System.Text.Json;

namespace ConsoleApplication.Tests;

public sealed class VerifyCommandTests : IDisposable
{
    private const string Password = "test-passphrase";
    private const string Plaintext = "top secret plaintext";
    private readonly string _directory;

    public VerifyCommandTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "textcipher-verify-" + Guid.NewGuid().ToString("N"));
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
        string? password = Password,
        bool variableDefined = true)
    {
        using var input = new StringReader(stdin);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = Cli.Run(args, input, output, error,
            name => name == Cli.PasswordVariable && variableDefined ? password : null);
        return (code, output.ToString(), error.ToString());
    }

    private (int ExitCode, string Output, string Error) Encrypt(string plaintext = Plaintext, params string[] extra)
    {
        return Run(new[] { "encrypt", "--iterations", "100000" }.Concat(extra).ToArray(), plaintext);
    }

    [Fact]
    public void VerifyValidVersion2MessagePrintsOk()
    {
        var encrypted = Encrypt();

        var result = Run(new[] { "verify" }, encrypted.Output);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("OK\n", result.Output);
        Assert.Equal("", result.Error);
        Assert.DoesNotContain(Plaintext, result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void VerifyValidVersion1MessagePrintsOk()
    {
        var encrypted = Run(new[] { "encrypt", "--format", "1" }, Plaintext);

        var result = Run(new[] { "verify" }, encrypted.Output);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("OK\n", result.Output);
    }

    [Fact]
    public void VerifyWrongPasswordFailsWithoutPrintingPlaintext()
    {
        var encrypted = Encrypt();

        var result = Run(new[] { "verify" }, encrypted.Output, password: "wrong-passphrase");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("Verification failed", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain(Plaintext, result.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not base64 !!")]
    [InlineData("")]
    [InlineData("AAAA")]
    public void VerifyMalformedInputFails(string input)
    {
        var result = Run(new[] { "verify" }, input);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("Verification failed", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void VerifyDoesNotAcceptAnAuthenticatedPayloadWithInvalidUtf8()
    {
        var payload = TextCipher.BuildPayload(
            new byte[] { 0xFF, 0xFE }, Password, CipherFormat.Version2, 100_000,
            new byte[CipherFormat.SaltSize], new byte[CipherFormat.NonceSize]);

        var result = Run(new[] { "verify" }, Convert.ToBase64String(payload));

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Verification failed", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void VerifyRequiresAPassphrase()
    {
        var encrypted = Encrypt();

        var result = Run(new[] { "verify" }, encrypted.Output, variableDefined: false);

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("TEXT_CIPHER_PASSWORD", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void VerifyAcceptsAPasswordFile()
    {
        var passFile = Path.Combine(_directory, "pass.txt");
        File.WriteAllText(passFile, Password + "\n");
        var encrypted = Encrypt();

        var result = Run(new[] { "verify", "--password-file", passFile }, encrypted.Output,
            variableDefined: false);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("OK\n", result.Output);
    }

    [Fact]
    public void VerifyJsonReportsValidityAndVersion()
    {
        var encrypted = Encrypt();

        var result = Run(new[] { "verify", "--json" }, encrypted.Output);

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.Equal("verify", root.GetProperty("command").GetString());
        Assert.True(root.GetProperty("valid").GetBoolean());
        Assert.Equal(2, root.GetProperty("version").GetInt32());
        Assert.DoesNotContain(Plaintext, result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void VerifyJsonReportsTheVersionOfLegacyMessages()
    {
        var encrypted = Run(new[] { "encrypt", "--format", "1" }, Plaintext);

        var result = Run(new[] { "verify", "--json" }, encrypted.Output);

        using var document = JsonDocument.Parse(result.Output);
        Assert.Equal(1, document.RootElement.GetProperty("version").GetInt32());
    }

    [Fact]
    public void VerifyJsonFailureWritesNoReport()
    {
        var encrypted = Encrypt();

        var result = Run(new[] { "verify", "--json" }, encrypted.Output, password: "wrong-passphrase");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Output);
    }

    [Fact]
    public void VerifyReadsAnInputFileAndWritesTheReportToAnOutputFile()
    {
        var source = Path.Combine(_directory, "message.txt");
        var target = Path.Combine(_directory, "report.txt");
        File.WriteAllText(source, Encrypt().Output);

        var result = Run(new[] { "verify", "--input", source, "--output", target });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("", result.Output);
        var report = File.ReadAllText(target);
        Assert.Equal("OK\n", report);
        Assert.DoesNotContain(Plaintext, report, StringComparison.Ordinal);
    }

    public static IEnumerable<object[]> UnsupportedOptions => new[]
    {
        new object[] { new[] { "--format", "2" } },
        new object[] { new[] { "--iterations", "100000" } },
        new object[] { new[] { "--wrap" } },
    };

    [Theory]
    [MemberData(nameof(UnsupportedOptions))]
    public void VerifyRejectsEncryptionOnlyOptions(string[] options)
    {
        var result = Run(new[] { "verify" }.Concat(options).ToArray(), "AAAA");

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("verify", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void VerifyCoreReturnsTheVersionAndRejectsWrongPasswords()
    {
        var message = Encrypt().Output;

        Assert.Equal(CipherFormat.Version2, TextCipher.Verify(message, Password));
        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Verify(message, "wrong-passphrase"));
    }
}
