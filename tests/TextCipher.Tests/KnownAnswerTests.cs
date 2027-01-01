using System.Security.Cryptography;

namespace ConsoleApplication.Tests;

public class KnownAnswerTests
{
    private const string Password = "test-passphrase";
    private const string Plaintext = "known answer";

    // Version 1, PBKDF2-HMAC-SHA256 with 600,000 iterations, AES-256-GCM.
    // Salt and nonce are the first 16 and next 12 bytes of 00..1A.
    internal const string Version1Message =
        "AQABAgMEBQYHCAkKCwwNDg8AAQIDBAUGBwgJCgsLGhGNPEGQNm2nRi8g6xqpLXumrdjlR99z84gF";

    // Version 2, PBKDF2-HMAC-SHA256 with 100,000 iterations, AES-256-GCM,
    // same salt and nonce as the version 1 vector.
    internal const string Version2Message =
        "AgABhqAAAQIDBAUGBwgJCgsMDQ4PAAECAwQFBgcICQoLqcD8+9LSSGONMlS6oUIyqJi4DdLPqqbYyOQ/AQ==";

    private static readonly byte[] Salt = Convert.FromHexString("000102030405060708090A0B0C0D0E0F");
    private static readonly byte[] Nonce = Convert.FromHexString("000102030405060708090A0B");

    [Fact]
    public void Version1TestVectorMatchesThePinnedMessage()
    {
        var actual = TextCipher.EncryptWithParameters(Plaintext, Password, Salt, Nonce);

        Assert.Equal(Version1Message, actual);
    }

    [Fact]
    public void Version1TestVectorDecryptsToTheExpectedPlaintext()
    {
        Assert.Equal(Plaintext, TextCipher.Decrypt(Version1Message, Password));
    }

    [Fact]
    public void Version1TestVectorDoesNotDecryptWithAnotherPassphrase()
    {
        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Version1Message, "another-passphrase"));
    }

    [Fact]
    public void Version2TestVectorMatchesThePinnedMessage()
    {
        var payload = TextCipher.BuildPayload("known answer"u8, Password,
            CipherFormat.Version2, 100_000, Salt, Nonce);

        Assert.Equal(Version2Message, Convert.ToBase64String(payload));
    }

    [Fact]
    public void Version2TestVectorDecryptsToTheExpectedPlaintext()
    {
        Assert.Equal(Plaintext, TextCipher.Decrypt(Version2Message, Password));
    }

    [Fact]
    public void Version2TestVectorHeaderMatchesTheDocumentedLayout()
    {
        var payload = Convert.FromBase64String(Version2Message);

        Assert.Equal(CipherFormat.Version2, payload[0]);
        Assert.Equal(100_000, System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(
            payload.AsSpan(1, CipherFormat.IterationsSize)));
        Assert.Equal(Salt, payload.AsSpan(1 + CipherFormat.IterationsSize, CipherFormat.SaltSize).ToArray());
        Assert.Equal(Nonce, payload.AsSpan(
            1 + CipherFormat.IterationsSize + CipherFormat.SaltSize, CipherFormat.NonceSize).ToArray());
    }

    [Fact]
    public void Version1AndVersion2VectorsDiffer()
    {
        Assert.NotEqual(Version1Message, Version2Message);
        Assert.Equal(Version1Message, TextCipher.EncryptWithParameters(Plaintext, Password, Salt, Nonce));
    }
}
