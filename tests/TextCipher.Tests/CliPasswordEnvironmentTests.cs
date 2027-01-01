namespace ConsoleApplication.Tests;

public sealed class CliPasswordEnvironmentTests : IDisposable
{
    private const string DirectPassword = "direct-secret";
    private const string FilePassword = "file-secret";
    private readonly string _directory;

    public CliPasswordEnvironmentTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "textcipher-env-" + Guid.NewGuid().ToString("N"));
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
        string[] args, Dictionary<string, string?> environment, string stdin = "")
    {
        using var input = new StringReader(stdin);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = Cli.Run(args, input, output, error,
            name => environment.TryGetValue(name, out var value) ? value : null);
        return (code, output.ToString(), error.ToString());
    }

    private string WritePasswordFile(string name, string password)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllText(path, password + "\n");
        return path;
    }

    [Fact]
    public void PasswordFileEnvironmentVariableIsUsedWhenThePasswordVariableIsUnset()
    {
        var passFile = WritePasswordFile("pass.txt", FilePassword);
        var encrypted = Run(
            new[] { "encrypt", "--iterations", "100000" },
            new Dictionary<string, string?> { [Cli.PasswordVariable] = FilePassword },
            "secret");

        var decrypted = Run(
            new[] { "decrypt" },
            new Dictionary<string, string?> { [Cli.PasswordFileVariable] = passFile },
            encrypted.Output);

        Assert.Equal(0, encrypted.ExitCode);
        Assert.Equal(0, decrypted.ExitCode);
        Assert.Equal("secret", decrypted.Output);
        Assert.Equal("", decrypted.Error);
    }

    [Fact]
    public void DirectPasswordTakesPrecedenceOverThePasswordFileVariable()
    {
        var missing = Path.Combine(_directory, "does-not-exist.txt");
        var environment = new Dictionary<string, string?>
        {
            [Cli.PasswordVariable] = DirectPassword,
            [Cli.PasswordFileVariable] = missing,
        };

        var encrypted = Run(new[] { "encrypt", "--iterations", "100000" }, environment, "secret");
        var decrypted = Run(new[] { "decrypt" }, environment, encrypted.Output);

        Assert.Equal(0, encrypted.ExitCode);
        Assert.Equal(0, decrypted.ExitCode);
        Assert.Equal("secret", decrypted.Output);
    }

    [Fact]
    public void CommandLinePasswordFileTakesPrecedenceOverEnvironmentVariables()
    {
        var passFile = WritePasswordFile("pass.txt", FilePassword);
        var environment = new Dictionary<string, string?>
        {
            [Cli.PasswordVariable] = "wrong-from-environment",
            [Cli.PasswordFileVariable] = Path.Combine(_directory, "missing.txt"),
        };
        var encrypted = Run(
            new[] { "encrypt", "--iterations", "100000" },
            new Dictionary<string, string?> { [Cli.PasswordVariable] = FilePassword },
            "secret");

        var decrypted = Run(
            new[] { "decrypt", "--password-file", passFile }, environment, encrypted.Output);

        Assert.Equal(0, decrypted.ExitCode);
        Assert.Equal("secret", decrypted.Output);
    }

    [Fact]
    public void MissingPasswordFileFromTheEnvironmentIsAnIoError()
    {
        var missing = Path.Combine(_directory, "missing.txt");

        var result = Run(new[] { "encrypt" },
            new Dictionary<string, string?> { [Cli.PasswordFileVariable] = missing }, "data");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("I/O error: cannot read passphrase file", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void EmptyPasswordFileFromTheEnvironmentIsAUsageError()
    {
        var passFile = Path.Combine(_directory, "empty.txt");
        File.WriteAllText(passFile, "");

        var result = Run(new[] { "encrypt" },
            new Dictionary<string, string?> { [Cli.PasswordFileVariable] = passFile }, "data");

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("empty", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MissingAllPasswordSourcesMentionsEveryOption()
    {
        var result = Run(new[] { "encrypt" }, new Dictionary<string, string?>(), "data");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains(Cli.PasswordVariable, result.Error, StringComparison.Ordinal);
        Assert.Contains(Cli.PasswordFileVariable, result.Error, StringComparison.Ordinal);
        Assert.Contains("--password-file", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void VerifyUsesThePasswordFileEnvironmentVariable()
    {
        var passFile = WritePasswordFile("pass.txt", FilePassword);
        var message = TextCipher.EncryptWithOptions(
            "data", FilePassword, CipherFormat.Version2, 100_000);

        var result = Run(new[] { "verify" },
            new Dictionary<string, string?> { [Cli.PasswordFileVariable] = passFile }, message);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("OK\n", result.Output);
    }

    [Fact]
    public void InspectIgnoresPasswordEnvironmentVariables()
    {
        var message = TextCipher.EncryptWithOptions(
            "data", FilePassword, CipherFormat.Version2, 100_000);

        var result = Run(new[] { "inspect" },
            new Dictionary<string, string?>
            {
                [Cli.PasswordVariable] = null,
                [Cli.PasswordFileVariable] = Path.Combine(_directory, "missing.txt"),
            },
            message);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("version: 2", result.Output, StringComparison.Ordinal);
    }
}
