using System;
using System.Security.Cryptography;

namespace ConsoleApplication;

static partial class TextCipher
{
    public static string Decrypt(string input, string password)
    {
        var payload = Convert.FromBase64String(input);
        var parsed = CipherHeader.Parse(payload);
        var header = payload.AsSpan(0, parsed.HeaderSize);
        var salt = header.Slice(parsed.SaltOffset, CipherFormat.SaltSize);
        var nonce = header.Slice(parsed.SaltOffset + CipherFormat.SaltSize, CipherFormat.NonceSize);
        var tag = payload.AsSpan(parsed.HeaderSize, CipherFormat.TagSize);
        var ciphertext = payload.AsSpan(parsed.HeaderSize + CipherFormat.TagSize);
        var plaintext = new byte[ciphertext.Length];
        var key = DeriveKey(password, salt, parsed.Iterations);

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
