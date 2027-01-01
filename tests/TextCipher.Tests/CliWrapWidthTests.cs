namespace ConsoleApplication.Tests;

public sealed class CliWrapWidthTests : IDisposable
{
    private const string Password = "test-passphrase";
    private readonly string _directory;

    public CliWrapWidthTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "textcipher-width-" + Guid.NewGuid().ToString("N"));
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

    private static string[] Lines(string output) => output.TrimEnd('\r', '\n').Split('\n');

    [Theory]
    [InlineData("16")]
    [InlineData("20")]
    [InlineData("64")]
    [InlineData("128")]
    public void CustomWidthControlsTheBase64LineLength(string width)
    {
        var expectedWidth = int.Parse(width);
        var plaintext = new string('w', 300);

        var result = Run(
            new[] { "encrypt", "--wrap", "--wrap-width", width, "--iterations", "100000" },
            plaintext);

        Assert.Equal(0, result.ExitCode);
        var lines = Lines(result.Output);
        Assert.True(lines.Length > 1);
        Assert.All(lines[..^1], line => Assert.Equal(expectedWidth, line.Length));
        Assert.InRange(lines[^1].Length, 1, expectedWidth);
        Assert.Equal(plaintext, Run(new[] { "decrypt" }, string.Concat(lines)).Output);
    }

    [Fact]
    public void CustomWidthAlsoWorksWithFiles()
    {
        var source = Path.Combine(_directory, "plain.txt");
        var target = Path.Combine(_directory, "cipher.txt");
        var plaintext = new string('f', 300);
        File.WriteAllText(source, plaintext);

        var result = Run(new[]
        {
            "encrypt", "--wrap", "--wrap-width", "24", "--iterations", "100000",
            "--input", source, "--output", target,
        });

        Assert.Equal(0, result.ExitCode);
        var lines = Lines(File.ReadAllText(target));
        Assert.True(lines.Length > 1);
        Assert.All(lines[..^1], line => Assert.Equal(24, line.Length));
        Assert.Equal(plaintext, Run(new[] { "decrypt", "--input", target }).Output);
    }

    [Fact]
    public void WidthWithoutWrapIsRejected()
    {
        var result = Run(new[] { "encrypt", "--wrap-width", "40", "--iterations", "100000" }, "data");

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("--wrap-width", result.Error, StringComparison.Ordinal);
        Assert.Contains("--wrap", result.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("15")]
    [InlineData("129")]
    [InlineData("0")]
    [InlineData("-4")]
    [InlineData("abc")]
    [InlineData("20.5")]
    [InlineData("")]
    public void InvalidWidthsAreUsageErrors(string width)
    {
        var result = Run(new[] { "encrypt", "--wrap", "--wrap-width", width, "--iterations", "100000" }, "data");

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("--wrap-width", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingWidthValueIsAUsageError()
    {
        var result = Run(new[] { "encrypt", "--wrap", "--wrap-width" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("requires a value", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void DuplicateWidthOptionIsRejected()
    {
        var result = Run(
            new[] { "encrypt", "--wrap", "--wrap-width", "40", "--wrap-width", "40", "--iterations", "100000" },
            "data");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("--wrap-width", result.Error, StringComparison.Ordinal);
    }

    public static IEnumerable<object[]> CommandsWithoutWidth => new[]
    {
        new object[] { new[] { "decrypt" } },
        new object[] { new[] { "inspect" } },
        new object[] { new[] { "verify" } },
    };

    [Theory]
    [MemberData(nameof(CommandsWithoutWidth))]
    public void WidthIsRejectedByCommandsOtherThanEncrypt(string[] command)
    {
        var result = Run(command.Concat(new[] { "--wrap-width", "40" }).ToArray(), "AAAA");

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("--wrap-width", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void HelpMentionsTheWidthOptionAndItsRange()
    {
        Assert.Contains("--wrap-width", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("16-128", CommandLine.Usage, StringComparison.Ordinal);
    }
}
