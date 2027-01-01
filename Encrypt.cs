using System;
using System.Security.Cryptography;
using System.Text;

namespace ConsoleApplication;

static partial class TextCipher
{
    private const byte Version = 1;
    private const int SaltSize = 16;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;
    private const int Iterations = 600_000;
    private const int HeaderSize = 1 + SaltSize + NonceSize;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    private static byte[] DeriveKey(string password, ReadOnlySpan<byte> salt)
    {
        return Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
    }

    public static string Encrypt(string input, string password)
    {
        var plaintext = Utf8.GetBytes(input);
        var payload = new byte[HeaderSize + TagSize + plaintext.Length];
        var header = payload.AsSpan(0, HeaderSize);
        header[0] = Version;
        var salt = header.Slice(1, SaltSize);
        var nonce = header.Slice(1 + SaltSize, NonceSize);
        RandomNumberGenerator.Fill(salt);
        RandomNumberGenerator.Fill(nonce);

        var key = DeriveKey(password, salt);
        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Encrypt(nonce, plaintext, payload.AsSpan(HeaderSize + TagSize),
                payload.AsSpan(HeaderSize, TagSize), header);
            return Convert.ToBase64String(payload);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }
}
