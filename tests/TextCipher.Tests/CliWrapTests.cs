namespace ConsoleApplication.Tests;

public sealed class CliWrapTests : IDisposable
{
    private const string Password = "test-passphrase";
    private readonly string _directory;

    public CliWrapTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "textcipher-wrap-" + Guid.NewGuid().ToString("N"));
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

    private static string[] WrappedLines(string output)
    {
        return output.TrimEnd('\r', '\n').Split('\n');
    }

    [Fact]
    public void WrappedOutputBreaksLongBase64IntoLinesOfAtMost76Characters()
    {
        var plaintext = new string('a', 300);

        var wrapped = Run(new[] { "encrypt", "--wrap", "--iterations", "100000" }, plaintext);

        Assert.Equal(0, wrapped.ExitCode);
        var lines = WrappedLines(wrapped.Output);
        Assert.True(lines.Length > 1);
        Assert.All(lines[..^1], line => Assert.Equal(76, line.Length));
        Assert.InRange(lines[^1].Length, 1, 76);
        var joined = string.Concat(lines);
        Assert.Equal(0, joined.Length % 4);
        Assert.Equal(plaintext, Run(new[] { "decrypt" }, joined).Output);
    }

    [Fact]
    public void WrappedOutputDecryptsToTheOriginalText()
    {
        var plaintext = string.Concat(Enumerable.Repeat("Wrapped text with Привет! ", 20));

        var wrapped = Run(new[] { "encrypt", "--wrap", "--iterations", "100000" }, plaintext);
        var decrypted = Run(new[] { "decrypt" }, wrapped.Output);

        Assert.Equal(0, wrapped.ExitCode);
        Assert.Equal(0, decrypted.ExitCode);
        Assert.Equal(plaintext, decrypted.Output);
        Assert.Equal("", decrypted.Error);
    }

    [Fact]
    public void ShortMessagesStayOnASingleLine()
    {
        var wrapped = Run(new[] { "encrypt", "--wrap", "--iterations", "100000" }, "Hello");

        Assert.Equal(0, wrapped.ExitCode);
        Assert.Single(WrappedLines(wrapped.Output));
        Assert.Equal("Hello", Run(new[] { "decrypt" }, wrapped.Output).Output);
    }

    [Fact]
    public void WrappedOutputCanBeWrittenToAndReadFromFiles()
    {
        var plain = Path.Combine(_directory, "plain.txt");
        var cipher = Path.Combine(_directory, "cipher.txt");
        var plaintext = string.Concat(Enumerable.Repeat("x", 400));
        File.WriteAllText(plain, plaintext);

        var encrypt = Run(new[] { "encrypt", "--wrap", "--iterations", "100000", "-i", plain, "-o", cipher });
        var fileLines = File.ReadAllText(cipher).TrimEnd('\r', '\n').Split('\n');
        var decrypt = Run(new[] { "decrypt", "-i", cipher });

        Assert.Equal(0, encrypt.ExitCode);
        Assert.True(fileLines.Length > 1);
        Assert.All(fileLines[..^1], line => Assert.Equal(76, line.Length));
        Assert.Equal(plaintext, decrypt.Output);
    }

    [Fact]
    public void WrapIsAlsoAvailableForFormatOne()
    {
        var plaintext = new string('b', 300);

        var wrapped = Run(new[] { "encrypt", "--format", "1", "--wrap" }, plaintext);

        Assert.Equal(0, wrapped.ExitCode);
        Assert.True(WrappedLines(wrapped.Output).Length > 1);
        Assert.Equal(plaintext, Run(new[] { "decrypt" }, wrapped.Output).Output);
    }

    [Fact]
    public void WrapIsRejectedForDecryption()
    {
        var result = Run(new[] { "decrypt", "--wrap" }, "data");

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("--wrap", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void HelpMentionsTheWrapOption()
    {
        Assert.Contains("--wrap", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("76", CommandLine.Usage, StringComparison.Ordinal);
    }
}
