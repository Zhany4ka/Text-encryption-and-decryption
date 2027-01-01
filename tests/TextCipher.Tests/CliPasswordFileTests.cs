namespace ConsoleApplication.Tests;

public sealed class CliPasswordFileTests : IDisposable
{
    private const string Password = "file-secret";
    private readonly string _directory;

    public CliPasswordFileTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "textcipher-pass-" + Guid.NewGuid().ToString("N"));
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

    private (int ExitCode, string Output, string Error) Run(
        string[] args, string stdin = "", string? password = Password, bool variableDefined = true)
    {
        using var input = new StringReader(stdin);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = Cli.Run(args, input, output, error,
            name => name == Cli.PasswordVariable && variableDefined ? password : null);
        return (code, output.ToString(), error.ToString());
    }

    private string WritePasswordFile(string content)
    {
        var path = Path.Combine(_directory, "pass-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void EncryptAndDecryptRoundTripWithAPasswordFile()
    {
        var passFile = WritePasswordFile("file-secret\n");
        var plain = Path.Combine(_directory, "plain.txt");
        var cipher = Path.Combine(_directory, "cipher.txt");
        File.WriteAllText(plain, "Top secret text");

        var encrypt = Run(new[] { "encrypt", "--password-file", passFile, "-i", plain, "-o", cipher });
        var decrypt = Run(new[] { "decrypt", "--password-file", passFile, "-i", cipher });

        Assert.Equal(0, encrypt.ExitCode);
        Assert.Equal(0, decrypt.ExitCode);
        Assert.Equal("Top secret text", decrypt.Output);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void ASingleTrailingLineEndingIsStripped(string lineEnding)
    {
        var passFile = WritePasswordFile(Password + lineEnding);

        var encrypted = Run(new[] { "encrypt", "--password-file", passFile }, "secret");
        var decrypted = Run(new[] { "decrypt" }, encrypted.Output, password: Password);

        Assert.Equal(0, encrypted.ExitCode);
        Assert.Equal("secret", decrypted.Output);
        Assert.Equal("", decrypted.Error);
    }

    [Fact]
    public void APasswordFileWithoutTrailingNewlineIsUsedExactly()
    {
        var passFile = WritePasswordFile(Password);

        var encrypted = Run(new[] { "encrypt", "--password-file", passFile }, "secret");
        var decrypted = Run(new[] { "decrypt" }, encrypted.Output, password: Password);

        Assert.Equal("secret", decrypted.Output);
    }

    [Fact]
    public void OnlyOneTrailingNewlineIsStripped()
    {
        var passFile = WritePasswordFile(Password + "\n\n");

        var encrypted = Run(new[] { "encrypt", "--password-file", passFile }, "secret");
        var decrypted = Run(new[] { "decrypt" }, encrypted.Output, password: Password + "\n");

        Assert.Equal(0, encrypted.ExitCode);
        Assert.Equal("secret", decrypted.Output);
    }

    [Fact]
    public void PasswordFileTakesPrecedenceOverTheEnvironmentVariable()
    {
        var passFile = WritePasswordFile(Password + "\n");

        var encrypted = Run(new[] { "encrypt", "--password-file", passFile }, "secret",
            password: "wrong-from-environment");
        var decrypted = Run(new[] { "decrypt" }, encrypted.Output, password: Password);

        Assert.Equal(0, encrypted.ExitCode);
        Assert.Equal("secret", decrypted.Output);
    }

    [Fact]
    public void SpacesInAPasswordFileAreKept()
    {
        const string spaced = "  spaced pass  ";
        var passFile = WritePasswordFile(spaced + "\n");

        var encrypted = Run(new[] { "encrypt", "--password-file", passFile }, "secret");
        var decrypted = Run(new[] { "decrypt" }, encrypted.Output, password: spaced);

        Assert.Equal("secret", decrypted.Output);
    }

    [Fact]
    public void MissingPasswordFileIsAnIoError()
    {
        var result = Run(new[] { "encrypt", "--password-file", Path.Combine(_directory, "missing.txt") }, "data");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("I/O error", result.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void EmptyPasswordFileIsAUsageError(string content)
    {
        var passFile = WritePasswordFile(content);

        var result = Run(new[] { "encrypt", "--password-file", passFile }, "data");

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("empty", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void InvalidUtf8InPasswordFileIsRejected()
    {
        var passFile = Path.Combine(_directory, "broken.txt");
        File.WriteAllBytes(passFile, new byte[] { 0xFF, 0xFE, 0x41 });

        var result = Run(new[] { "encrypt", "--password-file", passFile }, "data");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("UTF-8", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingPasswordSourcesMentionBothOptions()
    {
        var result = Run(new[] { "encrypt" }, "data", variableDefined: false);

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("TEXT_CIPHER_PASSWORD", result.Error, StringComparison.Ordinal);
        Assert.Contains("--password-file", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void DuplicatePasswordFileOptionIsRejected()
    {
        var passFile = WritePasswordFile(Password);
        var result = Run(new[] { "encrypt", "--password-file", passFile, "--password-file", passFile }, "data");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("--password-file", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void PasswordFileOptionWithoutValueIsRejected()
    {
        var result = Run(new[] { "encrypt", "--password-file" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("requires a value", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void HelpMentionsThePasswordFileOption()
    {
        Assert.Contains("--password-file", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("-p, --password-file", CommandLine.Usage, StringComparison.Ordinal);
    }

    [Fact]
    public void ShortPasswordFileOptionWorks()
    {
        var passFile = WritePasswordFile(Password + "\n");

        var encrypted = Run(new[] { "encrypt", "-p", passFile }, "secret");
        var decrypted = Run(new[] { "decrypt", "-p", passFile }, encrypted.Output);

        Assert.Equal(0, encrypted.ExitCode);
        Assert.Equal("secret", decrypted.Output);
        Assert.Equal("", decrypted.Error);
    }

    [Fact]
    public void ShortPasswordFileOptionCanBeDuplicatedWithLongOption()
    {
        var passFile = WritePasswordFile(Password);

        var result = Run(new[] { "encrypt", "-p", passFile, "--password-file", passFile }, "data");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("--password-file", result.Error, StringComparison.Ordinal);
    }
}
