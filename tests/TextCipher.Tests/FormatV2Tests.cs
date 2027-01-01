using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace ConsoleApplication.Tests;

public class FormatV2Tests
{
    private const string Password = "test-passphrase";
    private const int TestIterations = 100_000;
    private const int Version2SaltOffset = 1 + CipherFormat.IterationsSize;
    private static readonly byte[] Salt = new byte[CipherFormat.SaltSize];
    private static readonly byte[] Nonce = new byte[CipherFormat.NonceSize];

    private static byte[] BuildV2(string plaintext, int iterations = TestIterations)
    {
        return TextCipher.BuildPayload(Encoding.UTF8.GetBytes(plaintext), Password,
            CipherFormat.Version2, iterations, Salt, Nonce);
    }

    private static byte[] BuildV2Header(int iterations)
    {
        var payload = new byte[CipherFormat.Version2HeaderSize + CipherFormat.TagSize];
        payload[0] = CipherFormat.Version2;
        BinaryPrimitives.WriteInt32BigEndian(
            payload.AsSpan(1, CipherFormat.IterationsSize), iterations);
        return payload;
    }

    [Fact]
    public void Version2RoundTripsText()
    {
        const string original = "Version two works: Привет 🌍";

        var message = TextCipher.EncryptWithOptions(
            original, Password, CipherFormat.Version2, TestIterations);

        Assert.Equal(original, TextCipher.Decrypt(message, Password));
    }

    [Fact]
    public void Version2HeaderHasDocumentedLayout()
    {
        const string original = "hi";
        var payload = Convert.FromBase64String(TextCipher.EncryptWithOptions(
            original, Password, CipherFormat.Version2, TestIterations));

        Assert.Equal(CipherFormat.Version2, payload[0]);
        Assert.Equal(TestIterations,
            BinaryPrimitives.ReadInt32BigEndian(payload.AsSpan(1, CipherFormat.IterationsSize)));
        Assert.Equal(
            CipherFormat.Version2HeaderSize + CipherFormat.TagSize
                + Encoding.UTF8.GetByteCount(original),
            payload.Length);
        Assert.Equal(original, TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Fact]
    public void IterationCountIsStoredInTheHeaderAndAuthenticated()
    {
        var fast = Convert.FromBase64String(TextCipher.EncryptWithOptions(
            "same", Password, CipherFormat.Version2, 100_000));
        var slower = Convert.FromBase64String(TextCipher.EncryptWithOptions(
            "same", Password, CipherFormat.Version2, 200_000));

        Assert.Equal(100_000,
            BinaryPrimitives.ReadInt32BigEndian(fast.AsSpan(1, CipherFormat.IterationsSize)));
        Assert.Equal(200_000,
            BinaryPrimitives.ReadInt32BigEndian(slower.AsSpan(1, CipherFormat.IterationsSize)));
        Assert.Equal("same", TextCipher.Decrypt(Convert.ToBase64String(slower), Password));
    }

    [Fact]
    public void Version2RejectsAWrongPassword()
    {
        var message = Convert.ToBase64String(BuildV2("top secret"));

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(message, "wrong-passphrase"));
    }

    [Fact]
    public void ChangingTheIterationCountWithinRangeFailsAuthentication()
    {
        var payload = BuildV2("top secret");
        payload[4] ^= 0x01;

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Fact]
    public void ChangingTheIterationCountOutOfRangeIsRejectedAsMalformed()
    {
        var payload = BuildV2("top secret");
        payload[1] ^= 0x01;

        Assert.Throws<FormatException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(99_999)]
    [InlineData(10_000_001)]
    [InlineData(int.MaxValue)]
    public void OutOfRangeIterationCountsAreRejectedBeforeKeyDerivation(int iterations)
    {
        var payload = BuildV2Header(iterations);

        Assert.Throws<FormatException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Fact]
    public void UnsignedIterationCountAboveIntMaxValueIsRejected()
    {
        var payload = BuildV2Header(0);
        BinaryPrimitives.WriteUInt32BigEndian(payload.AsSpan(1, CipherFormat.IterationsSize), uint.MaxValue);

        Assert.Throws<FormatException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Fact]
    public void LowestAcceptedIterationCountReachesAuthentication()
    {
        var payload = BuildV2Header(CipherFormat.MinIterations);

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Fact]
    public void Version2PayloadShorterThanHeaderAndTagIsRejected()
    {
        var payload = new byte[CipherFormat.Version2HeaderSize + CipherFormat.TagSize - 1];
        payload[0] = CipherFormat.Version2;

        Assert.Throws<FormatException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(12)]
    [InlineData(15)]
    public void TamperingWithVersion2SaltFailsAuthentication(int offset)
    {
        var payload = BuildV2("top secret");
        payload[Version2SaltOffset + offset] ^= 0x01;

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(11)]
    public void TamperingWithVersion2NonceFailsAuthentication(int offset)
    {
        var payload = BuildV2("top secret");
        payload[Version2SaltOffset + CipherFormat.SaltSize + offset] ^= 0x01;

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Fact]
    public void TamperingWithVersion2TagFailsAuthentication()
    {
        var payload = BuildV2("top secret");
        payload[CipherFormat.Version2HeaderSize] ^= 0x80;

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Fact]
    public void TamperingWithVersion2CiphertextFailsAuthentication()
    {
        var payload = BuildV2("top secret");
        payload[^1] ^= 0x01;

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Fact]
    public void TruncatedVersion2CiphertextFailsAuthentication()
    {
        var payload = BuildV2("a message long enough to survive truncation");
        var truncated = payload.AsSpan(0, payload.Length - 1).ToArray();

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(truncated), Password));
    }

    [Fact]
    public void AppendingAByteToAVersion2PayloadFailsAuthentication()
    {
        var payload = BuildV2("top secret");
        Array.Resize(ref payload, payload.Length + 1);

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Fact]
    public void Version2MessageCannotBeDecodedAsVersion1()
    {
        var payload = BuildV2("top secret");
        payload[0] = CipherFormat.Version1;

        Assert.ThrowsAny<CryptographicException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }

    [Theory]
    [InlineData(99_999)]
    [InlineData(10_000_001)]
    public void EncryptionRejectsUnsafeIterationCounts(int iterations)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TextCipher.EncryptWithOptions(
            "data", Password, CipherFormat.Version2, iterations));
    }

    [Fact]
    public void EncryptionRejectsANonDefaultCostForVersion1()
    {
        Assert.Throws<ArgumentException>(() => TextCipher.EncryptWithOptions(
            "data", Password, CipherFormat.Version1, 200_000));
    }

    [Fact]
    public void EncryptionRejectsUnknownFormatVersions()
    {
        Assert.Throws<ArgumentException>(() => TextCipher.EncryptWithOptions(
            "data", Password, 3, CipherFormat.DefaultIterations));
    }
}
