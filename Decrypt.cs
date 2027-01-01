using System;
using System.Security.Cryptography;

namespace ConsoleApplication;

static partial class TextCipher
{
    public static string Decrypt(string input, string password)
    {
        var payload = Convert.FromBase64String(input);
        if (payload.Length < HeaderSize + TagSize || payload[0] != Version)
            throw new FormatException("Unsupported encrypted message.");

        var header = payload.AsSpan(0, HeaderSize);
        var salt = header.Slice(1, SaltSize);
        var nonce = header.Slice(1 + SaltSize, NonceSize);
        var tag = payload.AsSpan(HeaderSize, TagSize);
        var ciphertext = payload.AsSpan(HeaderSize + TagSize);
        var plaintext = new byte[ciphertext.Length];
        var key = DeriveKey(password, salt);

        try
        {
            using var aes = new AesGcm(key, TagSize);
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
