using System.Security.Cryptography;

namespace ConsoleApplication.Tests;

public class IntegritySweepTests
{
    private const string Password = "test-passphrase";
    private const int Iterations = 100_000;

    [Fact]
    public void FlippingAnySingleByteOfAVersion2PayloadIsDetected()
    {
        const string original = "authenticated message";
        var payload = Convert.FromBase64String(TextCipher.EncryptWithOptions(
            original, Password, CipherFormat.Version2, Iterations));

        for (var index = 0; index < payload.Length; index++)
        {
            var modified = (byte[])payload.Clone();
            modified[index] ^= 0x01;
            var message = Convert.ToBase64String(modified);

            var exception = Record.Exception(() => TextCipher.Decrypt(message, Password));

            Assert.True(exception is FormatException or CryptographicException,
                $"Byte {index} produced {exception?.GetType().Name ?? "no exception"}.");
        }
    }

    [Fact]
    public void TruncatingAVersion2PayloadAtAnyLengthIsDetected()
    {
        const string original = "authenticated message";
        var payload = Convert.FromBase64String(TextCipher.EncryptWithOptions(
            original, Password, CipherFormat.Version2, Iterations));

        for (var length = 0; length < payload.Length; length++)
        {
            var truncated = Convert.ToBase64String(payload.AsSpan(0, length).ToArray());

            var exception = Record.Exception(() => TextCipher.Decrypt(truncated, Password));

            Assert.True(exception is FormatException or CryptographicException,
                $"Prefix of {length} bytes produced {exception?.GetType().Name ?? "no exception"}.");
        }
    }

    [Fact]
    public void AppendingAnyNumberOfZeroBytesIsDetected()
    {
        const string original = "authenticated message";
        var payload = Convert.FromBase64String(TextCipher.EncryptWithOptions(
            original, Password, CipherFormat.Version2, Iterations));

        foreach (var extra in new[] { 1, 2, 3, 16, 32 })
        {
            var extended = payload.Concat(new byte[extra]).ToArray();

            Assert.ThrowsAny<CryptographicException>(() =>
                TextCipher.Decrypt(Convert.ToBase64String(extended), Password));
        }
    }

    [Fact]
    public void IncorrectStandaloneAuthenticationTagIsDetected()
    {
        const string original = "authenticated message";
        var payload = Convert.FromBase64String(TextCipher.EncryptWithOptions(
            original, Password, CipherFormat.Version2, Iterations));
        var tag = payload.AsSpan(CipherFormat.Version2HeaderSize, CipherFormat.TagSize);
        var corrupted = payload.ToArray();
        corrupted[CipherFormat.Version2HeaderSize + CipherFormat.TagSize - 1] ^= 0x80;

        Assert.False(tag.SequenceEqual(
            corrupted.AsSpan(CipherFormat.Version2HeaderSize, CipherFormat.TagSize)));
        Assert.ThrowsAny<CryptographicException>(() =>
            TextCipher.Decrypt(Convert.ToBase64String(corrupted), Password));
    }
}
