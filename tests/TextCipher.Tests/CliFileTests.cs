using System.Text;
using System.Text.Json;

namespace ConsoleApplication.Tests;

public sealed class CliFileTests : IDisposable
{
    private const string Password = "test-passphrase";
    private readonly string _directory;

    public CliFileTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "textcipher-tests-" + Guid.NewGuid().ToString("N"));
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

    private (int ExitCode, string Output, string Error) Run(string[] args, string stdin = "")
    {
        using var input = new StringReader(stdin);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = Cli.Run(args, input, output, error,
            name => name == Cli.PasswordVariable ? Password : null);
        return (code, output.ToString(), error.ToString());
    }

    private string PathFor(string name) => Path.Combine(_directory, name);

    [Fact]
    public void EncryptsAnInputFileToAnOutputFileAndDecryptsItBack()
    {
        const string original = "First line\nSecond line\n\n";
        var source = PathFor("plain.txt");
        var encrypted = PathFor("cipher.txt");
        var restored = PathFor("restored.txt");
        File.WriteAllText(source, original);

        var encryption = Run(new[] { "encrypt", "--input", source, "--output", encrypted });
        var decryption = Run(new[] { "decrypt", "--input", encrypted, "--output", restored });

        Assert.Equal(0, encryption.ExitCode);
        Assert.Equal("", encryption.Output);
        Assert.Equal("", encryption.Error);
        Assert.Equal(0, decryption.ExitCode);
        Assert.Equal("", decryption.Output);
        Assert.Equal(original, File.ReadAllText(restored));
    }

    [Fact]
    public void EncryptedOutputFileIsBase64WithATrailingNewline()
    {
        var target = PathFor("cipher.txt");

        var result = Run(new[] { "encrypt", "-i", PathFor("unused"), "-o", target }, "Hello");

        Assert.Equal(1, result.ExitCode);
        Assert.False(File.Exists(target));

        var source = PathFor("plain.txt");
        File.WriteAllText(source, "Hello");
        result = Run(new[] { "encrypt", "-i", source, "-o", target });
        Assert.Equal(0, result.ExitCode);
        var content = File.ReadAllText(target);
        Assert.EndsWith(Environment.NewLine, content, StringComparison.Ordinal);
        Assert.Equal("Hello", TextCipher.Decrypt(content, Password));
    }

    [Fact]
    public void ShortOptionsReadAndWriteFiles()
    {
        var source = PathFor("plain.txt");
        var target = PathFor("cipher.txt");
        File.WriteAllText(source, "HELLO");

        var result = Run(new[] { "encrypt", "-i", source, "-o", target });

        Assert.Equal(0, result.ExitCode);
        Assert.True(File.Exists(target));
    }

    [Fact]
    public void InputDashReadsStandardInput()
    {
        var result = Run(new[] { "encrypt", "--input", "-" }, "HELLO");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("HELLO", TextCipher.Decrypt(result.Output, Password));
    }

    [Fact]
    public void OutputDashWritesToStandardOutput()
    {
        var result = Run(new[] { "encrypt", "--output", "-" }, "HELLO");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("HELLO", TextCipher.Decrypt(result.Output, Password));
    }

    [Fact]
    public void UnicodeTextSurvivesFileRoundTrip()
    {
        const string original = "Привет, мир! 🌍\n";
        var source = PathFor("unicode.txt");
        var encrypted = PathFor("unicode.enc");
        var restored = PathFor("unicode.out");
        File.WriteAllText(source, original);

        Assert.Equal(0, Run(new[] { "encrypt", "-i", source, "-o", encrypted }).ExitCode);
        Assert.Equal(0, Run(new[] { "decrypt", "-i", encrypted, "-o", restored }).ExitCode);

        Assert.Equal(original, File.ReadAllText(restored));
    }

    [Fact]
    public void EmptyInputFileRoundTrips()
    {
        var source = PathFor("empty.txt");
        var encrypted = PathFor("empty.enc");
        var restored = PathFor("empty.out");
        File.WriteAllBytes(source, Array.Empty<byte>());

        Assert.Equal(0, Run(new[] { "encrypt", "-i", source, "-o", encrypted }).ExitCode);
        Assert.Equal(0, Run(new[] { "decrypt", "-i", encrypted, "-o", restored }).ExitCode);

        Assert.Equal(string.Empty, File.ReadAllText(restored));
    }

    [Fact]
    public void MissingInputFileReportsAnIoErrorAndCreatesNoOutput()
    {
        var target = PathFor("out.txt");

        var result = Run(new[] { "encrypt", "--input", PathFor("missing.txt"), "--output", target });

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("I/O error", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(target));
    }

    [Fact]
    public void ExistingOutputIsPreservedWhenTheInputFileIsMissing()
    {
        var target = PathFor("existing.txt");
        File.WriteAllText(target, "keep me");

        var result = Run(new[] { "encrypt", "--input", PathFor("missing.txt"), "--output", target });

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("keep me", File.ReadAllText(target));
    }

    [Fact]
    public void InvalidUtf8InputFileIsRejectedAsAnEncryptionFailure()
    {
        var source = PathFor("broken.txt");
        var target = PathFor("out.txt");
        File.WriteAllBytes(source, new byte[] { 0x48, 0x49, 0xFF, 0xFE });

        var result = Run(new[] { "encrypt", "--input", source, "--output", target });

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Encryption failed", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(target));
    }

    [Fact]
    public void ExistingOutputIsPreservedWhenDecryptionFails()
    {
        var source = PathFor("bad.enc");
        var target = PathFor("existing.txt");
        File.WriteAllText(source, "not valid ciphertext !!");
        File.WriteAllText(target, "keep me");

        var result = Run(new[] { "decrypt", "--input", source, "--output", target });

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Decryption failed", result.Error, StringComparison.Ordinal);
        Assert.Equal("keep me", File.ReadAllText(target));
    }

    [Fact]
    public void OutputTargetThatIsADirectoryReportsAnIoErrorAndLeavesNoTempFiles()
    {
        var source = PathFor("plain.txt");
        File.WriteAllText(source, "HELLO");
        var target = PathFor("taken");
        Directory.CreateDirectory(target);

        var result = Run(new[] { "encrypt", "--input", source, "--output", target });

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("I/O error", result.Error, StringComparison.Ordinal);
        Assert.Equal(new[] { "plain.txt", "taken" },
            Directory.GetFileSystemEntries(_directory).Select(Path.GetFileName).OrderBy(name => name).ToArray());
    }

    [Fact]
    public void SameFileCanBeUsedForInputAndOutput()
    {
        var path = PathFor("data.txt");
        File.WriteAllText(path, "HELLO WORLD");

        Assert.Equal(0, Run(new[] { "encrypt", "-i", path, "-o", path }).ExitCode);
        Assert.NotEqual("HELLO WORLD", File.ReadAllText(path));

        Assert.Equal(0, Run(new[] { "decrypt", "-i", path, "-o", path }).ExitCode);
        Assert.Equal("HELLO WORLD", File.ReadAllText(path));
    }

    [Fact]
    public void FullFeatureRoundTripCombinesFilesPassphraseWrappingInspectAndVerify()
    {
        const string original = "Привет, мир! 🌍\nLine two\n";
        var source = PathFor("plain.txt");
        var passFile = PathFor("pass.txt");
        var encrypted = PathFor("message.enc");
        var restored = PathFor("restored.txt");
        File.WriteAllText(source, original);
        File.WriteAllText(passFile, Password + "\n");

        var encrypt = Run(new[]
        {
            "encrypt", "--input", source, "--output", encrypted, "--format", "2",
            "--iterations", "100000", "--wrap", "--wrap-width", "40", "--password-file", passFile,
        });

        Assert.Equal(0, encrypt.ExitCode);
        Assert.Equal("", encrypt.Output);
        Assert.Equal("", encrypt.Error);
        var lines = File.ReadAllText(encrypted).TrimEnd('\r', '\n').Split('\n');
        Assert.True(lines.Length > 1);
        Assert.All(lines[..^1], line => Assert.Equal(40, line.Length));

        var inspect = Run(new[] { "inspect", "--input", encrypted, "--json" });

        Assert.Equal(0, inspect.ExitCode);
        Assert.Equal("", inspect.Error);
        using (var document = JsonDocument.Parse(inspect.Output))
        {
            var root = document.RootElement;
            Assert.Equal(2, root.GetProperty("version").GetInt32());
            Assert.Equal(100_000, root.GetProperty("iterations").GetInt32());
            Assert.Equal(33 + 16 + Encoding.UTF8.GetByteCount(original),
                root.GetProperty("payloadBytes").GetInt32());
            Assert.Equal(Encoding.UTF8.GetByteCount(original),
                root.GetProperty("ciphertextBytes").GetInt32());
        }

        var verify = Run(new[] { "verify", "--input", encrypted, "--json", "--password-file", passFile });

        Assert.Equal(0, verify.ExitCode);
        Assert.Equal("", verify.Error);
        using (var document = JsonDocument.Parse(verify.Output))
        {
            Assert.True(document.RootElement.GetProperty("valid").GetBoolean());
            Assert.Equal(2, document.RootElement.GetProperty("version").GetInt32());
        }

        var decrypt = Run(new[]
        {
            "decrypt", "--input", encrypted, "--output", restored, "--password-file", passFile,
        });

        Assert.Equal(0, decrypt.ExitCode);
        Assert.Equal("", decrypt.Output);
        Assert.Equal("", decrypt.Error);
        Assert.Equal(original, File.ReadAllText(restored));
    }
}
