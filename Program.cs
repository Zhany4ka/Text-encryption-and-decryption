using System;
using System.Security.Cryptography;
using System.Text;

namespace ConsoleApplication;

static class Program
{
    static int Main(string[] args)
    {
        if (args.Length != 1 || (args[0] != "encrypt" && args[0] != "decrypt"))
        {
            Console.Error.WriteLine("Usage: dotnet run -- encrypt|decrypt");
            return 2;
        }

        var password = Environment.GetEnvironmentVariable("TEXT_CIPHER_PASSWORD");
        if (string.IsNullOrEmpty(password))
        {
            Console.Error.WriteLine("Set TEXT_CIPHER_PASSWORD before running the command.");
            return 2;
        }

        Console.InputEncoding = new UTF8Encoding(false, true);
        Console.OutputEncoding = new UTF8Encoding(false);

        try
        {
            var input = Console.In.ReadToEnd();
            if (args[0] == "encrypt")
                Console.WriteLine(TextCipher.Encrypt(input, password));
            else
                Console.Write(TextCipher.Decrypt(input, password));
            return 0;
        }
        catch (Exception error) when (
            error is CryptographicException or FormatException or ArgumentException)
        {
            Console.Error.WriteLine(args[0] == "decrypt"
                ? "Decryption failed. Check the password and encrypted input."
                : "Encryption failed. Check the UTF-8 input.");
            return 1;
        }
    }
}
