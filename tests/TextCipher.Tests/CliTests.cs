namespace ConsoleApplication.Tests;

public class CliTests
{
    private const string Password = "test-passphrase";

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

    [Fact]
    public void HelpWritesUsageAndSucceedsWithoutAPasswordVariable()
    {
        var result = Run(new[] { "--help" }, variableDefined: false);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Usage: TextCipher", result.Output, StringComparison.Ordinal);
        Assert.Equal("", result.Error);
    }

    [Fact]
    public void VersionWritesTheProgramVersionAndSucceedsWithoutAPasswordVariable()
    {
        var result = Run(new[] { "--version" }, variableDefined: false);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal($"TextCipher {CommandLine.Version}", result.Output.Trim());
        Assert.Equal("", result.Error);
    }

    [Fact]
    public void EncryptThenDecryptThroughStreamsRestoresTheText()
    {
        const string original = "Hello, world!\nSecond line.";

        var encrypted = Run(new[] { "encrypt" }, original);
        Assert.Equal(0, encrypted.ExitCode);
        Assert.Equal("", encrypted.Error);
        Assert.NotEqual(original + Environment.NewLine, encrypted.Output);

        var decrypted = Run(new[] { "decrypt" }, encrypted.Output);
        Assert.Equal(0, decrypted.ExitCode);
        Assert.Equal(original, decrypted.Output);
        Assert.Equal("", decrypted.Error);
    }

    [Fact]
    public void DecryptWritesPlaintextWithoutAddingATrailingNewline()
    {
        var encrypted = Run(new[] { "encrypt" }, "abc");

        var decrypted = Run(new[] { "decrypt" }, encrypted.Output);

        Assert.Equal("abc", decrypted.Output);
    }

    [Fact]
    public void MissingPasswordVariableIsAUsageError()
    {
        var result = Run(new[] { "encrypt" }, "text", variableDefined: false);

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("TEXT_CIPHER_PASSWORD", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void EmptyPasswordIsAUsageError()
    {
        var result = Run(new[] { "encrypt" }, "text", password: "");

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("TEXT_CIPHER_PASSWORD", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void UnknownCommandWritesTheUsageAndReturnsTwo()
    {
        var result = Run(new[] { "bogus" });

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("Unknown command 'bogus'", result.Error, StringComparison.Ordinal);
        Assert.Contains("Usage: TextCipher", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingCommandWritesTheUsageAndReturnsTwo()
    {
        var result = Run(Array.Empty<string>());

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("Usage: TextCipher", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void WrongPasswordReturnsOneWithoutWritingPlaintext()
    {
        var encrypted = Run(new[] { "encrypt" }, "top secret");

        var decrypted = Run(new[] { "decrypt" }, encrypted.Output, password: "wrong-passphrase");

        Assert.Equal(1, decrypted.ExitCode);
        Assert.Equal("", decrypted.Output);
        Assert.Contains("Decryption failed", decrypted.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("top secret", decrypted.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void InvalidCiphertextReturnsOneWithoutWritingPlaintext()
    {
        var result = Run(new[] { "decrypt" }, "not base64 !!");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("Decryption failed", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void EncryptionFailureReturnsOneWithAnEncryptionMessage()
    {
        var result = Run(new[] { "encrypt" }, "bad " + (char)0xD800);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("Encryption failed", result.Error, StringComparison.Ordinal);
    }
}
