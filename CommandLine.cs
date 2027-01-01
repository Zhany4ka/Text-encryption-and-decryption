using System;
using System.Reflection;

namespace ConsoleApplication;

internal enum Command
{
    Encrypt,
    Decrypt,
    Help,
    Version,
}

internal sealed class CliOptions
{
    internal Command Command { get; init; }
    internal string? InputPath { get; set; }
    internal string? OutputPath { get; set; }
}

internal static class CommandLine
{
    internal const string Usage =
        "Usage: TextCipher <command> [options]\n" +
        "\n" +
        "Commands:\n" +
        "  encrypt          Encrypt UTF-8 text read from standard input or --input.\n" +
        "  decrypt          Decrypt a Base64 message read from standard input or --input.\n" +
        "  --help, -h       Show this help.\n" +
        "  --version        Show the program version.\n" +
        "\n" +
        "Options:\n" +
        "  -i, --input PATH   Read text from PATH (\"-\" for standard input; default).\n" +
        "  -o, --output PATH  Write the result to PATH (\"-\" for standard output; default).\n" +
        "\n" +
        "Set TEXT_CIPHER_PASSWORD to the passphrase before running encrypt or decrypt.";

    internal static CliOptions Parse(string[] args)
    {
        if (args.Length == 0)
            throw new UsageException("Expected a command.");

        var command = args[0] switch
        {
            "encrypt" => Command.Encrypt,
            "decrypt" => Command.Decrypt,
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
                default:
                    throw new UsageException($"Unknown option '{args[index]}'.");
            }
        }

        return options;
    }

    private static string ReadOptionValue(string[] args, ref int index, string optionName)
    {
        if (index + 1 >= args.Length)
            throw new UsageException($"Option '{optionName}' requires a value.");
        index++;
        return args[index];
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
