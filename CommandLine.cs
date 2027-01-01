using System;

namespace ConsoleApplication;

internal enum Command
{
    Encrypt,
    Decrypt,
}

internal static class CommandLine
{
    internal const string Usage =
        "Usage: TextCipher encrypt|decrypt\n" +
        "Reads text from standard input and writes the result to standard output.\n" +
        "Set TEXT_CIPHER_PASSWORD to the passphrase before running a command.";

    internal static Command ParseCommand(string[] args)
    {
        if (args.Length != 1)
            throw new UsageException("Expected exactly one command.");

        return args[0] switch
        {
            "encrypt" => Command.Encrypt,
            "decrypt" => Command.Decrypt,
            _ => throw new UsageException($"Unknown command '{args[0]}'."),
        };
    }
}

internal sealed class UsageException : Exception
{
    internal UsageException(string message) : base(message)
    {
    }
}
