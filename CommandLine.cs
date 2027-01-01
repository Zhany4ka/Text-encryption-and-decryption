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

internal static class CommandLine
{
    internal const string Usage =
        "Usage: TextCipher encrypt|decrypt|--help|--version\n" +
        "\n" +
        "Commands:\n" +
        "  encrypt          Encrypt UTF-8 text read from standard input.\n" +
        "  decrypt          Decrypt a Base64 message read from standard input.\n" +
        "  --help, -h       Show this help.\n" +
        "  --version        Show the program version.\n" +
        "\n" +
        "Set TEXT_CIPHER_PASSWORD to the passphrase before running encrypt or decrypt.";

    internal static Command ParseCommand(string[] args)
    {
        if (args.Length != 1)
            throw new UsageException("Expected exactly one command.");

        return args[0] switch
        {
            "encrypt" => Command.Encrypt,
            "decrypt" => Command.Decrypt,
            "--help" or "-h" or "help" => Command.Help,
            "--version" => Command.Version,
            _ => throw new UsageException($"Unknown command '{args[0]}'."),
        };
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
