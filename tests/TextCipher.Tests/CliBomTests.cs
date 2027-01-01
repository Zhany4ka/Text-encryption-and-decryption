using System.Text;

namespace ConsoleApplication.Tests;

public sealed class CliBomTests : IDisposable
{
    private const string Password = "test-passphrase";
    private static readonly byte[] Bom = { 0xEF, 0xBB, 0xBF };
    private readonly string _directory;

    public CliBomTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "textcipher-bom-" + Guid.NewGuid().ToString("N"));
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
        string[] args, string stdin = "", string? password = Password)
    {
        using var input = new StringReader(stdin);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = Cli.Run(args, input, output, error,
            name => name == Cli.PasswordVariable ? password : null);
        return (code, output.ToString(), error.ToString());
    }

    private string WriteBytes(string name, params byte[][] parts)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllBytes(path, parts.SelectMany(part => part).ToArray());
        return path;
    }

    [Fact]
    public void InputFileWithAUtf8BomIsDecodedWithoutTheBom()
    {
        var source = WriteBytes("bom.txt", Bom, Encoding.UTF8.GetBytes("Hello"));

        var encrypted = Run(new[] { "encrypt", "--iterations", "100000", "--input", source });
        var decrypted = Run(new[] { "decrypt" }, encrypted.Output);

        Assert.Equal(0, encrypted.ExitCode);
        Assert.Equal("Hello", decrypted.Output);
    }

    [Fact]
    public void BomOnlyInputFileEncryptsEmptyText()
    {
        var source = WriteBytes("bom-only.txt", Bom);

        var encrypted = Run(new[] { "encrypt", "--iterations", "100000", "--input", source });
        var decrypted = Run(new[] { "decrypt" }, encrypted.Output);

        Assert.Equal(0, encrypted.ExitCode);
        Assert.Equal("", decrypted.Output);
    }

    [Fact]
    public void BomInTheMiddleOfAFileIsPreserved()
    {
        const string original = "A\uFEFFB";
        var source = WriteBytes("middle.txt", Encoding.UTF8.GetBytes(original));

        var encrypted = Run(new[] { "encrypt", "--iterations", "100000", "--input", source });
        var decrypted = Run(new[] { "decrypt" }, encrypted.Output);

        Assert.Equal(original, decrypted.Output);
    }

    [Fact]
    public void OnlyTheFirstBomIsStripped()
    {
        var source = WriteBytes("two-boms.txt", Bom, Bom, Encoding.UTF8.GetBytes("Hello"));

        var encrypted = Run(new[] { "encrypt", "--iterations", "100000", "--input", source });
        var decrypted = Run(new[] { "decrypt" }, encrypted.Output);

        Assert.Equal("\uFEFFHello", decrypted.Output);
    }

    [Fact]
    public void PasswordFileWithABomUsesThePassphraseWithoutTheBom()
    {
        var passFile = WriteBytes("pass.txt", Bom, Encoding.UTF8.GetBytes("file-secret\r\n"));

        var encrypted = Run(new[] { "encrypt", "--iterations", "100000", "--password-file", passFile }, "secret");
        var decrypted = Run(new[] { "decrypt" }, encrypted.Output, password: "file-secret");

        Assert.Equal(0, encrypted.ExitCode);
        Assert.Equal("secret", decrypted.Output);
        Assert.Equal("", decrypted.Error);
    }

    [Fact]
    public void FileWithoutBomIsDecodedAsBefore()
    {
        var source = WriteBytes("plain.txt", Encoding.UTF8.GetBytes("Привет"));

        var encrypted = Run(new[] { "encrypt", "--iterations", "100000", "--input", source });
        var decrypted = Run(new[] { "decrypt" }, encrypted.Output);

        Assert.Equal("Привет", decrypted.Output);
    }
}
