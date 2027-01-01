namespace ConsoleApplication.Tests;

public class CommandLineTests
{
    [Fact]
    public void ParsesTheEncryptCommand()
    {
        Assert.Equal(Command.Encrypt, CommandLine.Parse(new[] { "encrypt" }).Command);
    }

    [Fact]
    public void ParsesTheDecryptCommand()
    {
        Assert.Equal(Command.Decrypt, CommandLine.Parse(new[] { "decrypt" }).Command);
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("help")]
    public void ParsesHelpAliases(string argument)
    {
        Assert.Equal(Command.Help, CommandLine.Parse(new[] { argument }).Command);
    }

    [Fact]
    public void ParsesTheVersionOption()
    {
        Assert.Equal(Command.Version, CommandLine.Parse(new[] { "--version" }).Command);
    }

    [Fact]
    public void MissingCommandIsAUsageError()
    {
        Assert.Throws<UsageException>(() => CommandLine.Parse(Array.Empty<string>()));
    }

    [Fact]
    public void ExtraPositionalArgumentsAreAUsageError()
    {
        Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "encrypt", "extra" }));
    }

    [Theory]
    [InlineData("enc")]
    [InlineData("ENCRYPT")]
    [InlineData("encode")]
    [InlineData("--verbose")]
    public void UnknownCommandsAreAUsageError(string argument)
    {
        var error = Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { argument }));

        Assert.Contains(argument, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UsageMentionsCommandsOptionsAndThePassphraseVariable()
    {
        Assert.Contains("encrypt", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("decrypt", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("--help", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("--version", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("--input", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("--output", CommandLine.Usage, StringComparison.Ordinal);
        Assert.Contains("TEXT_CIPHER_PASSWORD", CommandLine.Usage, StringComparison.Ordinal);
    }

    [Fact]
    public void VersionIsASemanticVersionWithoutBuildMetadata()
    {
        Assert.Matches(@"^\d+\.\d+\.\d+$", CommandLine.Version);
    }

    [Fact]
    public void DefaultsUseStandardInputAndOutput()
    {
        var options = CommandLine.Parse(new[] { "encrypt" });

        Assert.Null(options.InputPath);
        Assert.Null(options.OutputPath);
    }

    [Fact]
    public void ParsesLongInputAndOutputOptions()
    {
        var options = CommandLine.Parse(
            new[] { "encrypt", "--input", "plain.txt", "--output", "cipher.txt" });

        Assert.Equal(Command.Encrypt, options.Command);
        Assert.Equal("plain.txt", options.InputPath);
        Assert.Equal("cipher.txt", options.OutputPath);
    }

    [Fact]
    public void ParsesShortInputAndOutputOptions()
    {
        var options = CommandLine.Parse(
            new[] { "decrypt", "-i", "cipher.txt", "-o", "plain.txt" });

        Assert.Equal(Command.Decrypt, options.Command);
        Assert.Equal("cipher.txt", options.InputPath);
        Assert.Equal("plain.txt", options.OutputPath);
    }

    [Fact]
    public void DashPathsAreKeptForStandardStreams()
    {
        var options = CommandLine.Parse(
            new[] { "encrypt", "--input", "-", "--output", "-" });

        Assert.Equal("-", options.InputPath);
        Assert.Equal("-", options.OutputPath);
    }

    [Theory]
    [InlineData("--input")]
    [InlineData("--output")]
    [InlineData("-i")]
    [InlineData("-o")]
    public void OptionsWithoutValuesAreRejected(string option)
    {
        var error = Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "encrypt", option }));

        Assert.Contains("requires a value", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DuplicateInputOptionIsRejected()
    {
        var error = Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "encrypt", "--input", "a", "-i", "b" }));

        Assert.Contains("--input", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DuplicateOutputOptionIsRejected()
    {
        var error = Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "encrypt", "--output", "a", "-o", "b" }));

        Assert.Contains("--output", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnknownOptionNamesTheOption()
    {
        var error = Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "decrypt", "--bogus" }));

        Assert.Contains("--bogus", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void HelpDoesNotAcceptOptions()
    {
        Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "--help", "--input", "x" }));
    }

    [Fact]
    public void VersionDoesNotAcceptOptions()
    {
        Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "--version", "--input", "x" }));
    }

    public static IEnumerable<object[]> EncryptOnlyOptions => new[]
    {
        new object[] { new[] { "--format", "2" } },
        new object[] { new[] { "--iterations", "100000" } },
        new object[] { new[] { "--wrap" } },
        new object[] { new[] { "--wrap-width", "40" } },
    };

    [Theory]
    [MemberData(nameof(EncryptOnlyOptions))]
    public void EncryptOnlyOptionsAreRejectedByDecrypt(string[] options)
    {
        var error = Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "decrypt" }.Concat(options).ToArray()));

        Assert.Contains("encrypt", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(EncryptOnlyOptions))]
    public void EncryptionAndWrappingOptionsAreRejectedByInspect(string[] options)
    {
        var error = Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "inspect" }.Concat(options).ToArray()));

        Assert.Contains("inspect", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(EncryptOnlyOptions))]
    public void EncryptionAndWrappingOptionsAreRejectedByVerify(string[] options)
    {
        var error = Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "verify" }.Concat(options).ToArray()));

        Assert.Contains("verify", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DecryptAcceptsInputOutputAndPasswordFile()
    {
        var options = CommandLine.Parse(
            new[] { "decrypt", "--input", "in.enc", "--output", "out.txt", "--password-file", "pass.txt" });

        Assert.Equal(Command.Decrypt, options.Command);
        Assert.Equal("in.enc", options.InputPath);
        Assert.Equal("out.txt", options.OutputPath);
        Assert.Equal("pass.txt", options.PasswordFile);
        Assert.False(options.Json);
    }

    [Fact]
    public void InspectAcceptsOnlyInputOutputAndJson()
    {
        var options = CommandLine.Parse(
            new[] { "inspect", "--input", "in.enc", "--output", "report.json", "--json" });

        Assert.Equal(Command.Inspect, options.Command);
        Assert.Equal("in.enc", options.InputPath);
        Assert.Equal("report.json", options.OutputPath);
        Assert.True(options.Json);

        foreach (var unsupported in new[]
        {
            new[] { "--password-file", "pass.txt" },
            new[] { "--format", "2" },
            new[] { "--iterations", "100000" },
            new[] { "--wrap" },
            new[] { "--wrap-width", "40" },
        })
        {
            Assert.Throws<UsageException>(
                () => CommandLine.Parse(new[] { "inspect" }.Concat(unsupported).ToArray()));
        }
    }

    [Fact]
    public void VerifyAcceptsInputOutputJsonAndPasswordFile()
    {
        var options = CommandLine.Parse(new[]
        {
            "verify", "-i", "in.enc", "-o", "report.json", "--json", "-p", "pass.txt",
        });

        Assert.Equal(Command.Verify, options.Command);
        Assert.Equal("in.enc", options.InputPath);
        Assert.Equal("report.json", options.OutputPath);
        Assert.Equal("pass.txt", options.PasswordFile);
        Assert.True(options.Json);
    }

    [Fact]
    public void EncryptAcceptsAllOfItsOptionsInAnyOrder()
    {
        var options = CommandLine.Parse(new[]
        {
            "encrypt", "--wrap", "--iterations", "100000", "-o", "out.enc", "--format", "2",
            "--wrap-width", "40", "--password-file", "pass.txt", "-i", "in.txt",
        });

        Assert.Equal(Command.Encrypt, options.Command);
        Assert.Equal("in.txt", options.InputPath);
        Assert.Equal("out.enc", options.OutputPath);
        Assert.Equal("pass.txt", options.PasswordFile);
        Assert.Equal(CipherFormat.Version2, options.FormatVersion);
        Assert.Equal(100_000, options.Iterations);
        Assert.True(options.Wrap);
        Assert.Equal(40, options.WrapWidth);
        Assert.False(options.Json);
    }

    [Fact]
    public void SubcommandHelpWinsOverOtherOptions()
    {
        var options = CommandLine.Parse(new[] { "encrypt", "--wrap", "--input", "x", "--help" });

        Assert.Equal(Command.Help, options.Command);
    }

    [Fact]
    public void JsonIsRejectedByEncryptAndDecrypt()
    {
        var encrypt = Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "encrypt", "--json" }));
        var decrypt = Assert.Throws<UsageException>(
            () => CommandLine.Parse(new[] { "decrypt", "--json" }));

        Assert.Contains("--json", encrypt.Message, StringComparison.Ordinal);
        Assert.Contains("--json", decrypt.Message, StringComparison.Ordinal);
    }
}
