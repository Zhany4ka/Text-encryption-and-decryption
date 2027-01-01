using System;
using System.IO;
using System.Security.Cryptography;

namespace ConsoleApplication;

/// <summary>
/// The command workflow with injectable streams so that every exit path can be
/// exercised by tests without spawning a process.
/// </summary>
internal static class Cli
{
    internal const string PasswordVariable = "TEXT_CIPHER_PASSWORD";

    internal static int Run(
        string[] args,
        TextReader input,
        TextWriter output,
        TextWriter error,
        Func<string, string?> getEnvironmentVariable)
    {
        Command command;
        try
        {
            command = CommandLine.ParseCommand(args);
        }
        catch (UsageException exception)
        {
            error.WriteLine(exception.Message);
            error.WriteLine(CommandLine.Usage);
            return 2;
        }

        if (command == Command.Help)
        {
            output.WriteLine(CommandLine.Usage);
            return 0;
        }

        if (command == Command.Version)
        {
            output.WriteLine($"TextCipher {CommandLine.Version}");
            return 0;
        }

        var password = getEnvironmentVariable(PasswordVariable);
        if (string.IsNullOrEmpty(password))
        {
            error.WriteLine($"Set {PasswordVariable} before running the command.");
            return 2;
        }

        try
        {
            var text = input.ReadToEnd();
            if (command == Command.Encrypt)
                output.WriteLine(TextCipher.Encrypt(text, password));
            else
                output.Write(TextCipher.Decrypt(text, password));
            return 0;
        }
        catch (Exception exception) when (
            exception is CryptographicException or FormatException or ArgumentException)
        {
            error.WriteLine(command == Command.Decrypt
                ? "Decryption failed. Check the password and encrypted input."
                : "Encryption failed. Check the UTF-8 input.");
            return 1;
        }
    }
}
