using System;
using System.Security.Cryptography;

namespace ConsoleApplication;

static partial class TextCipher
{
    public static string Decrypt(string input, string password)
    {
        var payload = Convert.FromBase64String(input);
        if (payload.Length < CipherFormat.HeaderSize + CipherFormat.TagSize
            || payload[0] != CipherFormat.Version1)
            throw new FormatException("Unsupported encrypted message.");

        var header = payload.AsSpan(0, CipherFormat.HeaderSize);
        var salt = header.Slice(1, CipherFormat.SaltSize);
        var nonce = header.Slice(1 + CipherFormat.SaltSize, CipherFormat.NonceSize);
        var tag = payload.AsSpan(CipherFormat.HeaderSize, CipherFormat.TagSize);
        var ciphertext = payload.AsSpan(CipherFormat.HeaderSize + CipherFormat.TagSize);
        var plaintext = new byte[ciphertext.Length];
        var key = DeriveKey(password, salt);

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
