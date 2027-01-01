using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ConsoleApplication;

static class Program
{
    static int Main(string[] args)
    {
        Command command;
        try
        {
            command = CommandLine.ParseCommand(args);
        }
        catch (UsageException error)
        {
            Console.Error.WriteLine(error.Message);
            Console.Error.WriteLine(CommandLine.Usage);
            return 2;
        }

        if (command == Command.Help)
        {
            Console.Out.WriteLine(CommandLine.Usage);
            return 0;
        }

        if (command == Command.Version)
        {
            Console.Out.WriteLine($"TextCipher {CommandLine.Version}");
            return 0;
        }

        var password = Environment.GetEnvironmentVariable("TEXT_CIPHER_PASSWORD");
        if (string.IsNullOrEmpty(password))
        {
            Console.Error.WriteLine("Set TEXT_CIPHER_PASSWORD before running the command.");
            return 2;
        }

        try
        {
            Console.InputEncoding = new UTF8Encoding(false, true);
            Console.OutputEncoding = new UTF8Encoding(false);
        }
        catch (IOException)
        {
            // No console is attached; redirected streams are still usable.
        }

        try
        {
            var input = Console.In.ReadToEnd();
            if (command == Command.Encrypt)
                Console.WriteLine(TextCipher.Encrypt(input, password));
            else
                Console.Write(TextCipher.Decrypt(input, password));
            return 0;
        }
        catch (Exception error) when (
            error is CryptographicException or FormatException or ArgumentException)
        {
            Console.Error.WriteLine(command == Command.Decrypt
                ? "Decryption failed. Check the password and encrypted input."
                : "Encryption failed. Check the UTF-8 input.");
            return 1;
        }
    }
}
