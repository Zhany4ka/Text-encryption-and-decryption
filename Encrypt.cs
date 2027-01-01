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
        var plaintext = Utf8.GetBytes(input);
        var payload = new byte[CipherFormat.HeaderSize + CipherFormat.TagSize + plaintext.Length];
        var header = payload.AsSpan(0, CipherFormat.HeaderSize);
        header[0] = CipherFormat.Version1;
        var salt = header.Slice(1, CipherFormat.SaltSize);
        var nonce = header.Slice(1 + CipherFormat.SaltSize, CipherFormat.NonceSize);
        RandomNumberGenerator.Fill(salt);
        RandomNumberGenerator.Fill(nonce);

        var key = DeriveKey(password, salt);
        try
        {
            using var aes = new AesGcm(key, CipherFormat.TagSize);
            aes.Encrypt(nonce, plaintext, payload.AsSpan(CipherFormat.HeaderSize + CipherFormat.TagSize),
                payload.AsSpan(CipherFormat.HeaderSize, CipherFormat.TagSize), header);
            return Convert.ToBase64String(payload);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }
}
