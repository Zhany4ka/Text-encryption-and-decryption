using System;
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace ConsoleApplication;

static partial class TextCipher
{
    public static string Decrypt(string input, string password)
    {
        var payload = Convert.FromBase64String(input);
        if (payload.Length < 1 + CipherFormat.TagSize)
            throw new FormatException("Unsupported encrypted message.");

        int headerSize;
        int iterations;
        switch (payload[0])
        {
            case CipherFormat.Version1:
                headerSize = CipherFormat.HeaderSize;
                iterations = CipherFormat.DefaultIterations;
                break;
            case CipherFormat.Version2:
                headerSize = CipherFormat.Version2HeaderSize;
                if (payload.Length < headerSize + CipherFormat.TagSize)
                    throw new FormatException("Unsupported encrypted message.");
                iterations = BinaryPrimitives.ReadInt32BigEndian(
                    payload.AsSpan(1, CipherFormat.IterationsSize));
                if (iterations < CipherFormat.MinIterations
                    || iterations > CipherFormat.MaxIterations)
                    throw new FormatException("Unsupported encrypted message.");
                break;
            default:
                throw new FormatException("Unsupported encrypted message.");
        }

        if (payload.Length < headerSize + CipherFormat.TagSize)
            throw new FormatException("Unsupported encrypted message.");

        var header = payload.AsSpan(0, headerSize);
        var saltOffset = payload[0] == CipherFormat.Version1
            ? 1
            : 1 + CipherFormat.IterationsSize;
        var salt = header.Slice(saltOffset, CipherFormat.SaltSize);
        var nonce = header.Slice(saltOffset + CipherFormat.SaltSize, CipherFormat.NonceSize);
        var tag = payload.AsSpan(headerSize, CipherFormat.TagSize);
        var ciphertext = payload.AsSpan(headerSize + CipherFormat.TagSize);
        var plaintext = new byte[ciphertext.Length];
        var key = DeriveKey(password, salt, iterations);

        try
        {
            using var aes = new AesGcm(key, CipherFormat.TagSize);
            aes.Decrypt(nonce, ciphertext, tag, plaintext, header);
            return Utf8.GetString(plaintext);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }
}
