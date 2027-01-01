using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ConsoleApplication;

/// <summary>
/// The command workflow with injectable streams so that every exit path can be
/// exercised by tests without spawning a process. File options are resolved
/// against the current directory; "-" means standard input or output.
/// </summary>
internal static class Cli
{
    internal const string PasswordVariable = "TEXT_CIPHER_PASSWORD";

    private static readonly UTF8Encoding Utf8 = new(false, true);

    internal static int Run(
        string[] args,
        TextReader input,
        TextWriter output,
        TextWriter error,
        Func<string, string?> getEnvironmentVariable)
    {
        CliOptions options;
        try
        {
            options = CommandLine.Parse(args);
        }
        catch (UsageException exception)
        {
            error.WriteLine(exception.Message);
            error.WriteLine(CommandLine.Usage);
            return 2;
        }

        if (options.Command == Command.Help)
        {
            output.WriteLine(CommandLine.Usage);
            return 0;
        }

        if (options.Command == Command.Version)
        {
            output.WriteLine($"TextCipher {CommandLine.Version}");
            return 0;
        }

        if (options.Command == Command.Inspect)
        {
            try
            {
                var encoded = ReadInput(options.InputPath, input);
                var payload = Convert.FromBase64String(encoded);
                var header = CipherHeader.Parse(payload);
                var salt = payload.AsSpan(header.SaltOffset, CipherFormat.SaltSize);
                var nonce = payload.AsSpan(
                    header.SaltOffset + CipherFormat.SaltSize, CipherFormat.NonceSize);
                var saltHex = Convert.ToHexString(salt).ToLowerInvariant();
                var nonceHex = Convert.ToHexString(nonce).ToLowerInvariant();
                string report;
                if (options.Json)
                {
                    report = JsonSerializer.Serialize(new
                    {
                        version = header.Version,
                        iterations = header.Iterations,
                        salt = saltHex,
                        nonce = nonceHex,
                        ciphertextBytes = header.CiphertextLength(payload.Length),
                    }) + "\n";
                }
                else
                {
                    report = new StringBuilder()
                        .Append("version: ").Append(header.Version).Append('\n')
                        .Append("iterations: ").Append(header.Iterations).Append('\n')
                        .Append("salt: ").Append(saltHex).Append('\n')
                        .Append("nonce: ").Append(nonceHex).Append('\n')
                        .Append("ciphertext-bytes: ").Append(header.CiphertextLength(payload.Length)).Append('\n')
                        .ToString();
                }
                WriteOutput(options.OutputPath, output, report);
                return 0;
            }
            catch (Exception exception) when (exception is FormatException or ArgumentException)
            {
                error.WriteLine("Inspect failed. Check the encrypted input.");
                return 1;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                error.WriteLine($"I/O error: {exception.Message}");
                return 1;
            }
        }

        string? password;
        if (options.PasswordFile is not null)
        {
            try
            {
                password = ReadPassphraseFile(options.PasswordFile);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                error.WriteLine($"I/O error: {exception.Message}");
                return 1;
            }
            catch (DecoderFallbackException)
            {
                error.WriteLine("Passphrase file is not valid UTF-8.");
                return 1;
            }
            if (password.Length == 0)
            {
                error.WriteLine("Passphrase file is empty.");
                return 2;
            }
        }
        else
        {
            password = getEnvironmentVariable(PasswordVariable);
            if (string.IsNullOrEmpty(password))
            {
                error.WriteLine(
                    $"Set {PasswordVariable} or pass --password-file before running the command.");
                return 2;
            }
        }

        if (options.Command == Command.Verify)
        {
            try
            {
                var encoded = ReadInput(options.InputPath, input);
                var version = TextCipher.Verify(encoded, password);
                var report = options.Json
                    ? JsonSerializer.Serialize(new
                    {
                        command = "verify",
                        valid = true,
                        version,
                    }) + "\n"
                    : "OK\n";
                WriteOutput(options.OutputPath, output, report);
                return 0;
            }
            catch (Exception exception) when (
                exception is CryptographicException or FormatException or ArgumentException)
            {
                error.WriteLine("Verification failed. Check the password and encrypted input.");
                return 1;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                error.WriteLine($"I/O error: {exception.Message}");
                return 1;
            }
        }

        var decrypting = options.Command == Command.Decrypt;
        try
        {
            var text = ReadInput(options.InputPath, input);
            var result = decrypting
                ? TextCipher.Decrypt(text, password)
                : FormatEncrypted(
                    TextCipher.EncryptWithOptions(
                        text, password, options.FormatVersion, options.Iterations),
                    options.Wrap);
            WriteOutput(options.OutputPath, output, result);
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"I/O error: {exception.Message}");
            return 1;
        }
        catch (Exception exception) when (
            exception is CryptographicException or FormatException or ArgumentException)
        {
            error.WriteLine(decrypting
                ? "Decryption failed. Check the password and encrypted input."
                : "Encryption failed. Check the UTF-8 input.");
            return 1;
        }
    }

    private static string ReadInput(string? inputPath, TextReader standardInput)
    {
        if (inputPath is null || inputPath == "-")
            return standardInput.ReadToEnd();

        var bytes = File.ReadAllBytes(inputPath);
        return Utf8.GetString(StripUtf8Bom(bytes));
    }

    internal const int WrapWidth = 76;

    private static string FormatEncrypted(string ciphertext, bool wrap)
    {
        return (wrap ? WrapBase64(ciphertext) : ciphertext) + Environment.NewLine;
    }

    private static string WrapBase64(string value)
    {
        if (value.Length <= WrapWidth)
            return value;

        var builder = new StringBuilder(value.Length + value.Length / WrapWidth + 1);
        for (var index = 0; index < value.Length; index += WrapWidth)
        {
            if (index > 0)
                builder.Append('\n');
            builder.Append(value, index, Math.Min(WrapWidth, value.Length - index));
        }
        return builder.ToString();
    }

    internal static string ReadPassphraseFile(string path)
    {
        var text = Utf8.GetString(StripUtf8Bom(File.ReadAllBytes(path)));
        if (text.EndsWith("\r\n", StringComparison.Ordinal))
            return text[..^2];
        if (text.EndsWith("\n", StringComparison.Ordinal) || text.EndsWith("\r", StringComparison.Ordinal))
            return text[..^1];
        return text;
    }

    private static ReadOnlySpan<byte> StripUtf8Bom(byte[] bytes)
    {
        return bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF
            ? bytes.AsSpan(3)
            : bytes.AsSpan();
    }

    private static void WriteOutput(string? outputPath, TextWriter standardOutput, string text)
    {
        if (outputPath is null || outputPath == "-")
        {
            standardOutput.Write(text);
            standardOutput.Flush();
            return;
        }

        WriteFileAtomically(outputPath, text);
    }

    private static void WriteFileAtomically(string outputPath, string text)
    {
        var fullPath = Path.GetFullPath(outputPath);
        var directory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrEmpty(directory))
            directory = Directory.GetCurrentDirectory();
        var temporaryPath = Path.Combine(
            directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporaryPath, text, new UTF8Encoding(false));
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        catch
        {
            try
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
            catch (Exception cleanupError) when (cleanupError is IOException or UnauthorizedAccessException)
            {
                // The original failure is more important than a failed cleanup.
            }
            throw;
        }
    }
}
