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
    internal const string PasswordFileVariable = "TEXT_CIPHER_PASSWORD_FILE";
    internal const int WrapWidth = 76;
    internal const int MinWrapWidth = 16;
    internal const int MaxWrapWidth = 128;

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
            return RunInspect(options, input, output, error);

        string? password = getEnvironmentVariable(PasswordVariable);
        if (options.PasswordFile is not null)
        {
            var fileResult = ReadPasswordFile(options.PasswordFile, error, out var fromFile);
            if (fileResult != 0)
                return fileResult;
            password = fromFile;
        }
        else if (string.IsNullOrEmpty(password))
        {
            var passwordFileFromEnvironment = getEnvironmentVariable(PasswordFileVariable);
            if (string.IsNullOrEmpty(passwordFileFromEnvironment))
            {
                error.WriteLine(
                    $"Set {PasswordVariable}, {PasswordFileVariable}, or pass --password-file before running the command.");
                return 2;
            }
            var fileResult = ReadPasswordFile(passwordFileFromEnvironment, error, out var fromFile);
            if (fileResult != 0)
                return fileResult;
            password = fromFile;
        }

        if (options.Command == Command.Verify)
            return RunVerify(options, password, input, output, error);

        var decrypting = options.Command == Command.Decrypt;
        if (!TryReadInput(options.InputPath, input, error,
                decrypting
                    ? "Decryption failed. Check the password and encrypted input."
                    : "Encryption failed. Check the UTF-8 input.",
                out var text))
            return 1;

        string result;
        try
        {
            result = decrypting
                ? TextCipher.Decrypt(text, password)
                : FormatEncrypted(
                    TextCipher.EncryptWithOptions(
                        text, password, options.FormatVersion, options.Iterations),
                    options.Wrap, options.WrapWidth);
        }
        catch (Exception exception) when (
            exception is CryptographicException or FormatException or ArgumentException)
        {
            error.WriteLine(decrypting
                ? "Decryption failed. Check the password and encrypted input."
                : "Encryption failed. Check the UTF-8 input.");
            return 1;
        }

        return TryWriteOutput(options.OutputPath, output, result, error) ? 0 : 1;
    }

    private static int RunInspect(
        CliOptions options, TextReader input, TextWriter output, TextWriter error)
    {
        if (!TryReadInput(options.InputPath, input, error,
                "Inspect failed. Check the encrypted input.", out var encoded))
            return 1;

        try
        {
            var payload = Convert.FromBase64String(encoded);
            var header = CipherHeader.Parse(payload);
            var salt = payload.AsSpan(header.SaltOffset, CipherFormat.SaltSize);
            var nonce = payload.AsSpan(
                header.SaltOffset + CipherFormat.SaltSize, CipherFormat.NonceSize);
            var saltHex = Convert.ToHexString(salt).ToLowerInvariant();
            var nonceHex = Convert.ToHexString(nonce).ToLowerInvariant();
            var ciphertextBytes = header.CiphertextLength(payload.Length);
            var report = options.Json
                ? JsonSerializer.Serialize(new
                {
                    version = header.Version,
                    iterations = header.Iterations,
                    salt = saltHex,
                    nonce = nonceHex,
                    ciphertextBytes,
                    payloadBytes = payload.Length,
                }) + "\n"
                : new StringBuilder()
                    .Append("version: ").Append(header.Version).Append('\n')
                    .Append("iterations: ").Append(header.Iterations).Append('\n')
                    .Append("salt: ").Append(saltHex).Append('\n')
                    .Append("nonce: ").Append(nonceHex).Append('\n')
                    .Append("ciphertext-bytes: ").Append(ciphertextBytes).Append('\n')
                    .Append("payload-bytes: ").Append(payload.Length).Append('\n')
                    .ToString();
            return TryWriteOutput(options.OutputPath, output, report, error) ? 0 : 1;
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException)
        {
            error.WriteLine("Inspect failed. Check the encrypted input.");
            return 1;
        }
    }

    private static int RunVerify(
        CliOptions options, string password, TextReader input, TextWriter output, TextWriter error)
    {
        if (!TryReadInput(options.InputPath, input, error,
                "Verification failed. Check the password and encrypted input.", out var encoded))
            return 1;

        try
        {
            var version = TextCipher.Verify(encoded, password);
            var report = options.Json
                ? JsonSerializer.Serialize(new
                {
                    command = "verify",
                    valid = true,
                    version,
                }) + "\n"
                : "OK\n";
            return TryWriteOutput(options.OutputPath, output, report, error) ? 0 : 1;
        }
        catch (Exception exception) when (
            exception is CryptographicException or FormatException or ArgumentException)
        {
            error.WriteLine("Verification failed. Check the password and encrypted input.");
            return 1;
        }
    }

    private static bool TryReadInput(
        string? inputPath, TextReader standardInput, TextWriter error,
        string invalidTextMessage, out string text)
    {
        try
        {
            text = ReadInput(inputPath, standardInput);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"I/O error: cannot read input: {exception.Message}");
            text = string.Empty;
            return false;
        }
        catch (DecoderFallbackException)
        {
            error.WriteLine(invalidTextMessage);
            text = string.Empty;
            return false;
        }
    }

    private static bool TryWriteOutput(
        string? outputPath, TextWriter standardOutput, string text, TextWriter error)
    {
        try
        {
            WriteOutput(outputPath, standardOutput, text);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"I/O error: cannot write output: {exception.Message}");
            return false;
        }
    }

    private static string ReadInput(string? inputPath, TextReader standardInput)
    {
        if (inputPath is null || inputPath == "-")
            return standardInput.ReadToEnd();

        var bytes = File.ReadAllBytes(inputPath);
        return Utf8.GetString(StripUtf8Bom(bytes));
    }

    private static string FormatEncrypted(string ciphertext, bool wrap, int wrapWidth)
    {
        return (wrap ? WrapBase64(ciphertext, wrapWidth) : ciphertext) + Environment.NewLine;
    }

    private static string WrapBase64(string value, int width)
    {
        if (value.Length <= width)
            return value;

        var builder = new StringBuilder(value.Length + value.Length / width + 1);
        for (var index = 0; index < value.Length; index += width)
        {
            if (index > 0)
                builder.Append('\n');
            builder.Append(value, index, Math.Min(width, value.Length - index));
        }
        return builder.ToString();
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

    private static int ReadPasswordFile(string path, TextWriter error, out string password)
    {
        try
        {
            password = ReadPassphraseFile(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"I/O error: cannot read passphrase file: {exception.Message}");
            password = string.Empty;
            return 1;
        }
        catch (DecoderFallbackException)
        {
            error.WriteLine("Passphrase file is not valid UTF-8.");
            password = string.Empty;
            return 1;
        }
        if (password.Length == 0)
        {
            error.WriteLine("Passphrase file is empty.");
            return 2;
        }
        return 0;
    }
}
