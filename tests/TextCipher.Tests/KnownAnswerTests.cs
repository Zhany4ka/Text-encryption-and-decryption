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
}
