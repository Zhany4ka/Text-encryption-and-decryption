using System;
using System.Globalization;
using System.Reflection;

namespace ConsoleApplication;

internal enum Command
{
    Encrypt,
    Decrypt,
    Help,
    Version,
    Inspect,
    Verify,
}

internal sealed class CliOptions
{
    internal Command Command { get; init; }
    internal string? InputPath { get; set; }
    internal string? OutputPath { get; set; }
    internal string? PasswordFile { get; set; }
    internal bool Wrap { get; set; }
    internal int WrapWidth { get; set; } = Cli.WrapWidth;
    internal bool Json { get; set; }
    internal byte FormatVersion { get; set; } = CipherFormat.CurrentVersion;
    internal int Iterations { get; set; } = CipherFormat.DefaultIterations;
}

internal static class CommandLine
{
    internal const string Usage =
        "Usage: TextCipher <command> [options]\n" +
        "\n" +
        "Commands:\n" +
        "  encrypt          Encrypt UTF-8 text read from standard input or --input.\n" +
        "  decrypt          Decrypt a Base64 message read from standard input or --input.\n" +
        "  inspect          Print the header of an encrypted message without the passphrase.\n" +
        "  verify           Check that a message decrypts, without printing its plaintext.\n" +
        "  --help, -h       Show this help.\n" +
        "  --version        Show the program version.\n" +
        "\n" +
        "Options:\n" +
        "  -i, --input PATH   Read text from PATH (\"-\" for standard input; default).\n" +
        "  -o, --output PATH  Write the result to PATH (\"-\" for standard output; default).\n" +
        "  -f, --format VER   Format version for encrypt: 1 or 2 (default: 2).\n" +
        "      --iterations N PBKDF2 iterations for format 2, 100000-10000000 (default: 600000).\n" +
        "  -p, --password-file PATH  Read the passphrase from PATH instead of TEXT_CIPHER_PASSWORD.\n" +
        "      --wrap         Wrap encrypted Base64 output at 76 characters (encrypt only).\n" +
        "      --wrap-width N Wrap width for --wrap, 16-128 (default: 76; requires --wrap).\n" +
        "      --json         Emit a JSON report (inspect and verify only).\n" +
        "\n" +
        "Set TEXT_CIPHER_PASSWORD, set TEXT_CIPHER_PASSWORD_FILE to a file path, or pass\n" +
        "--password-file before running encrypt, decrypt, or verify.";

    internal static CliOptions Parse(string[] args)
    {
        if (args.Length == 0)
            throw new UsageException("Expected a command.");

        var command = args[0] switch
        {
            "encrypt" => Command.Encrypt,
            "decrypt" => Command.Decrypt,
            "inspect" => Command.Inspect,
            "verify" => Command.Verify,
            "--help" or "-h" or "help" => Command.Help,
            "--version" => Command.Version,
            _ => throw new UsageException($"Unknown command '{args[0]}'."),
        };

        var options = new CliOptions { Command = command };
        if (command is Command.Help or Command.Version)
        {
            if (args.Length > 1)
                throw new UsageException($"'{args[0]}' does not accept options.");
            return options;
        }

        var formatSpecified = false;
        var iterationsSpecified = false;
        var wrapWidthSpecified = false;
        for (var index = 1; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "-i" or "--input":
                    if (options.InputPath is not null)
                        throw new UsageException("Option '--input' was specified more than once.");
                    options.InputPath = ReadOptionValue(args, ref index, "--input");
                    break;
                case "-o" or "--output":
                    if (options.OutputPath is not null)
                        throw new UsageException("Option '--output' was specified more than once.");
                    options.OutputPath = ReadOptionValue(args, ref index, "--output");
                    break;
                case "-f" or "--format":
                    if (formatSpecified)
                        throw new UsageException("Option '--format' was specified more than once.");
                    formatSpecified = true;
                    options.FormatVersion = ParseFormat(ReadOptionValue(args, ref index, "--format"));
                    break;
                case "--iterations":
                    if (iterationsSpecified)
                        throw new UsageException("Option '--iterations' was specified more than once.");
                    iterationsSpecified = true;
                    options.Iterations = ParseIterations(
                        ReadOptionValue(args, ref index, "--iterations"));
                    break;
                case "-p" or "--password-file":
                    if (options.PasswordFile is not null)
                        throw new UsageException("Option '--password-file' was specified more than once.");
                    options.PasswordFile = ReadOptionValue(args, ref index, "--password-file");
                    break;
                case "--wrap":
                    options.Wrap = true;
                    break;
                case "--wrap-width":
                    if (wrapWidthSpecified)
                        throw new UsageException("Option '--wrap-width' was specified more than once.");
                    wrapWidthSpecified = true;
                    options.WrapWidth = ParseWrapWidth(
                        ReadOptionValue(args, ref index, "--wrap-width"));
                    break;
                case "--json":
                    if (options.Json)
                        throw new UsageException("Option '--json' was specified more than once.");
                    options.Json = true;
                    break;
                case "-h" or "--help":
                    return new CliOptions { Command = Command.Help };
                default:
                    throw new UsageException($"Unknown option '{args[index]}'.");
            }
        }

        if (command == Command.Decrypt)
        {
            if (formatSpecified)
                throw new UsageException("Option '--format' is only supported by the encrypt command.");
            if (iterationsSpecified)
                throw new UsageException("Option '--iterations' is only supported by the encrypt command.");
            if (options.Wrap)
                throw new UsageException("Option '--wrap' is only supported by the encrypt command.");
            if (wrapWidthSpecified)
                throw new UsageException("Option '--wrap-width' is only supported by the encrypt command.");
        }
        if ((command is Command.Encrypt or Command.Decrypt) && options.Json)
            throw new UsageException("Option '--json' is only supported by the inspect and verify commands.");
        if (command == Command.Inspect)
        {
            if (formatSpecified)
                throw new UsageException("Option '--format' is not supported by the inspect command.");
            if (iterationsSpecified)
                throw new UsageException("Option '--iterations' is not supported by the inspect command.");
            if (options.PasswordFile is not null)
                throw new UsageException("Option '--password-file' is not supported by the inspect command.");
            if (options.Wrap)
                throw new UsageException("Option '--wrap' is not supported by the inspect command.");
            if (wrapWidthSpecified)
                throw new UsageException("Option '--wrap-width' is not supported by the inspect command.");
        }
        if (command == Command.Verify)
        {
            if (formatSpecified)
                throw new UsageException("Option '--format' is not supported by the verify command.");
            if (iterationsSpecified)
                throw new UsageException("Option '--iterations' is not supported by the verify command.");
            if (options.Wrap)
                throw new UsageException("Option '--wrap' is not supported by the verify command.");
            if (wrapWidthSpecified)
                throw new UsageException("Option '--wrap-width' is not supported by the verify command.");
        }
        if (options.FormatVersion == CipherFormat.Version1 && iterationsSpecified)
            throw new UsageException("Option '--iterations' cannot be used with format version 1.");
        if (wrapWidthSpecified && !options.Wrap)
            throw new UsageException("Option '--wrap-width' requires --wrap.");

        return options;
    }

    private static string ReadOptionValue(string[] args, ref int index, string optionName)
    {
        if (index + 1 >= args.Length)
            throw new UsageException($"Option '{optionName}' requires a value.");
        index++;
        return args[index];
    }

    private static byte ParseFormat(string value)
    {
        return value.Trim().ToLowerInvariant() switch
        {
            "1" or "v1" => CipherFormat.Version1,
            "2" or "v2" => CipherFormat.Version2,
            _ => throw new UsageException($"Unsupported format '{value}'; expected 1 or 2."),
        };
    }

    private static int ParseIterations(string value)
    {
        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture,
                out var iterations))
            throw new UsageException(
                $"Option '--iterations' requires an integer value, got '{value}'.");
        if (iterations < CipherFormat.MinIterations || iterations > CipherFormat.MaxIterations)
            throw new UsageException(
                $"Option '--iterations' must be between {CipherFormat.MinIterations} and {CipherFormat.MaxIterations}.");
        return iterations;
    }

    private static int ParseWrapWidth(string value)
    {
        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture,
                out var width))
            throw new UsageException(
                $"Option '--wrap-width' requires an integer value, got '{value}'.");
        if (width < Cli.MinWrapWidth || width > Cli.MaxWrapWidth)
            throw new UsageException(
                $"Option '--wrap-width' must be between {Cli.MinWrapWidth} and {Cli.MaxWrapWidth}.");
        return width;
    }

    /// <summary>Version of the entry assembly without build metadata.</summary>
    internal static string Version
    {
        get
        {
            var assembly = typeof(CommandLine).Assembly;
            var informational = assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion;
            return informational?.Split('+')[0]
                ?? assembly.GetName().Version?.ToString()
                ?? "unknown";
        }
    }
}

internal sealed class UsageException : Exception
{
    internal UsageException(string message) : base(message)
    {
    }
}
