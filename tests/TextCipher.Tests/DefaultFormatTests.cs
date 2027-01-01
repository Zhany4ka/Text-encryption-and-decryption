using System.Buffers.Binary;
using System.Text;

namespace ConsoleApplication.Tests;

public class DefaultFormatTests
{
    private const string Password = "test-passphrase";

    [Fact]
    public void NewEncryptionsUseVersion2()
    {
        const string text = "Hello";

        var payload = Convert.FromBase64String(TextCipher.Encrypt(text, Password));

        Assert.Equal(CipherFormat.Version2, payload[0]);
        Assert.Equal(
            CipherFormat.Version2HeaderSize + CipherFormat.TagSize
                + Encoding.UTF8.GetByteCount(text),
            payload.Length);
    }

    [Fact]
    public void NewEncryptionsStoreTheDefaultIterationCount()
    {
        var payload = Convert.FromBase64String(TextCipher.Encrypt("Hello", Password));

        var iterations = BinaryPrimitives.ReadInt32BigEndian(
            payload.AsSpan(1, CipherFormat.IterationsSize));

        Assert.Equal(CipherFormat.DefaultIterations, iterations);
        Assert.InRange(iterations, CipherFormat.MinIterations, CipherFormat.MaxIterations);
    }

    [Fact]
    public void Version1MessagesRemainDecryptable()
    {
        var legacy = Convert.ToBase64String(TextCipher.BuildPayload(
            Encoding.UTF8.GetBytes("legacy message"), Password,
            new byte[CipherFormat.SaltSize], new byte[CipherFormat.NonceSize]));

        Assert.Equal("legacy message", TextCipher.Decrypt(legacy, Password));
    }

    [Fact]
    public void Version1AndVersion2MessagesDifferInTheVersionByte()
    {
        var legacy = TextCipher.EncryptWithParameters("same", Password,
            new byte[CipherFormat.SaltSize], new byte[CipherFormat.NonceSize]);
        var current = TextCipher.EncryptWithOptions(
            "same", Password, CipherFormat.Version2, 100_000);

        Assert.Equal(CipherFormat.Version1, Convert.FromBase64String(legacy)[0]);
        Assert.Equal(CipherFormat.Version2, Convert.FromBase64String(current)[0]);
    }

    [Fact]
    public void CurrentVersionConstantMatchesTheSupportedVersions()
    {
        Assert.Equal(CipherFormat.Version2, CipherFormat.CurrentVersion);
        Assert.True(CipherFormat.Version1 < CipherFormat.Version2);
    }
}
