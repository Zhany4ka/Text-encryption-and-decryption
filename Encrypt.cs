using System;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace ConsoleApplication;

static partial class TextCipher
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    private static byte[] DeriveKey(string password, ReadOnlySpan<byte> salt, int iterations)
    {
        return Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations,
            HashAlgorithmName.SHA256, CipherFormat.KeySize);
    }

    private static void ValidateInput(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
    }

    private static void ValidatePassword(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        if (password.Length == 0)
            throw new ArgumentException("Passphrase must not be empty.", nameof(password));
    }

    public static string Encrypt(string input, string password)
    {
        return EncryptWithOptions(input, password,
            CipherFormat.CurrentVersion, CipherFormat.DefaultIterations);
    }

    /// <summary>
    /// Encrypts using an explicit format version and iteration count. Version 2
    /// stores the iteration count in the authenticated header; version 1 has a
    /// fixed cost of 600,000 iterations.
    /// </summary>
    internal static string EncryptWithOptions(string input, string password,
        byte version, int iterations)
    {
        ValidateInput(input);
        ValidatePassword(password);
        ValidateVersionAndIterations(version, iterations);
        var plaintext = Utf8.GetBytes(input);
        Span<byte> salt = stackalloc byte[CipherFormat.SaltSize];
        Span<byte> nonce = stackalloc byte[CipherFormat.NonceSize];
        RandomNumberGenerator.Fill(salt);
        RandomNumberGenerator.Fill(nonce);
        try
        {
            return Convert.ToBase64String(
                BuildPayload(plaintext, password, version, iterations, salt, nonce));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    /// <summary>
    /// Encrypts with caller-provided salt and nonce. Only meant for tests and
    /// test vectors; production callers must not supply deterministic values.
    /// </summary>
    internal static string EncryptWithParameters(string input, string password,
        ReadOnlySpan<byte> salt, ReadOnlySpan<byte> nonce)
    {
        ValidateInput(input);
        ValidatePassword(password);
        var plaintext = Utf8.GetBytes(input);
        try
        {
            return Convert.ToBase64String(BuildPayload(plaintext, password,
                CipherFormat.Version1, CipherFormat.DefaultIterations, salt, nonce));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    internal static byte[] BuildPayload(ReadOnlySpan<byte> plaintext, string password,
        ReadOnlySpan<byte> salt, ReadOnlySpan<byte> nonce)
    {
        return BuildPayload(plaintext, password, CipherFormat.Version1,
            CipherFormat.DefaultIterations, salt, nonce);
    }

    internal static byte[] BuildPayload(ReadOnlySpan<byte> plaintext, string password,
        byte version, int iterations, ReadOnlySpan<byte> salt, ReadOnlySpan<byte> nonce)
    {
        ValidatePassword(password);
        ValidateVersionAndIterations(version, iterations);
        if (salt.Length != CipherFormat.SaltSize)
            throw new ArgumentException("Salt must be 16 bytes long.", nameof(salt));
        if (nonce.Length != CipherFormat.NonceSize)
            throw new ArgumentException("Nonce must be 12 bytes long.", nameof(nonce));

        var headerSize = version == CipherFormat.Version1
            ? CipherFormat.HeaderSize
            : CipherFormat.Version2HeaderSize;
        var payload = new byte[headerSize + CipherFormat.TagSize + plaintext.Length];
        var header = payload.AsSpan(0, headerSize);
        header[0] = version;

        var saltOffset = 1;
        if (version == CipherFormat.Version2)
        {
            BinaryPrimitives.WriteInt32BigEndian(
                header.Slice(1, CipherFormat.IterationsSize), iterations);
            saltOffset = 1 + CipherFormat.IterationsSize;
        }
        salt.CopyTo(header.Slice(saltOffset, CipherFormat.SaltSize));
        nonce.CopyTo(header.Slice(saltOffset + CipherFormat.SaltSize, CipherFormat.NonceSize));

        var key = DeriveKey(password, salt, iterations);
        try
        {
            using var aes = new AesGcm(key, CipherFormat.TagSize);
            aes.Encrypt(nonce, plaintext,
                payload.AsSpan(headerSize + CipherFormat.TagSize),
                payload.AsSpan(headerSize, CipherFormat.TagSize), header);
            return payload;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static void ValidateVersionAndIterations(byte version, int iterations)
    {
        switch (version)
        {
            case CipherFormat.Version1:
                if (iterations != CipherFormat.DefaultIterations)
                    throw new ArgumentException(
                        "Version 1 always uses 600,000 iterations.", nameof(iterations));
                break;
            case CipherFormat.Version2:
                if (iterations < CipherFormat.MinIterations || iterations > CipherFormat.MaxIterations)
                    throw new ArgumentOutOfRangeException(nameof(iterations), iterations,
                        $"Iterations must be between {CipherFormat.MinIterations} and {CipherFormat.MaxIterations}.");
                break;
            default:
                throw new ArgumentException(
                    $"Unsupported format version {version}.", nameof(version));
        }
    }
}
