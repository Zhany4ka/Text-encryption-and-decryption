using System;
using System.Security.Cryptography;

namespace ConsoleApplication;

static partial class TextCipher
{
    public static string Decrypt(string input, string password)
    {
        ValidateInput(input);
        ValidatePassword(password);
        var plaintext = DecryptToBytes(input, password, out _);
        try
        {
            return Utf8.GetString(plaintext);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    /// <summary>
    /// Authenticates and validates a message without returning its plaintext.
    /// Returns the format version of the message.
    /// </summary>
    internal static byte Verify(string input, string password)
    {
        ValidateInput(input);
        ValidatePassword(password);
        var plaintext = DecryptToBytes(input, password, out var header);
        try
        {
            Utf8.GetCharCount(plaintext);
            return header.Version;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private static byte[] DecryptToBytes(string input, string password, out CipherHeader header)
    {
        var payload = Convert.FromBase64String(input);
        header = CipherHeader.Parse(payload);
        var headerSpan = payload.AsSpan(0, header.HeaderSize);
        var salt = headerSpan.Slice(header.SaltOffset, CipherFormat.SaltSize);
        var nonce = headerSpan.Slice(header.SaltOffset + CipherFormat.SaltSize, CipherFormat.NonceSize);
        var tag = payload.AsSpan(header.HeaderSize, CipherFormat.TagSize);
        var ciphertext = payload.AsSpan(header.HeaderSize + CipherFormat.TagSize);
        var plaintext = new byte[ciphertext.Length];
        var key = DeriveKey(password, salt, header.Iterations);

        try
        {
            using var aes = new AesGcm(key, CipherFormat.TagSize);
            aes.Decrypt(nonce, ciphertext, tag, plaintext, headerSpan);
            return plaintext;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(plaintext);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }
}
