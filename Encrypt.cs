using System;
using System.Security.Cryptography;
using System.Text;

namespace ConsoleApplication;

static partial class TextCipher
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    private static byte[] DeriveKey(string password, ReadOnlySpan<byte> salt)
    {
        return Rfc2898DeriveBytes.Pbkdf2(password, salt, CipherFormat.Iterations,
            HashAlgorithmName.SHA256, CipherFormat.KeySize);
    }

    public static string Encrypt(string input, string password)
    {
        Span<byte> salt = stackalloc byte[CipherFormat.SaltSize];
        Span<byte> nonce = stackalloc byte[CipherFormat.NonceSize];
        RandomNumberGenerator.Fill(salt);
        RandomNumberGenerator.Fill(nonce);
        return EncryptWithParameters(input, password, salt, nonce);
    }

    /// <summary>
    /// Encrypts with caller-provided salt and nonce. Only meant for tests and
    /// test vectors; production callers must use <see cref="Encrypt"/> so that
    /// every message gets fresh random values.
    /// </summary>
    internal static string EncryptWithParameters(string input, string password,
        ReadOnlySpan<byte> salt, ReadOnlySpan<byte> nonce)
    {
        var plaintext = Utf8.GetBytes(input);
        try
        {
            return Convert.ToBase64String(BuildPayload(plaintext, password, salt, nonce));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    internal static byte[] BuildPayload(ReadOnlySpan<byte> plaintext, string password,
        ReadOnlySpan<byte> salt, ReadOnlySpan<byte> nonce)
    {
        if (salt.Length != CipherFormat.SaltSize)
            throw new ArgumentException("Salt must be 16 bytes long.", nameof(salt));
        if (nonce.Length != CipherFormat.NonceSize)
            throw new ArgumentException("Nonce must be 12 bytes long.", nameof(nonce));

        var payload = new byte[CipherFormat.HeaderSize + CipherFormat.TagSize + plaintext.Length];
        var header = payload.AsSpan(0, CipherFormat.HeaderSize);
        header[0] = CipherFormat.Version1;
        salt.CopyTo(header.Slice(1, CipherFormat.SaltSize));
        nonce.CopyTo(header.Slice(1 + CipherFormat.SaltSize, CipherFormat.NonceSize));

        var key = DeriveKey(password, salt);
        try
        {
            using var aes = new AesGcm(key, CipherFormat.TagSize);
            aes.Encrypt(nonce, plaintext, payload.AsSpan(CipherFormat.HeaderSize + CipherFormat.TagSize),
                payload.AsSpan(CipherFormat.HeaderSize, CipherFormat.TagSize), header);
            return payload;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }
}
