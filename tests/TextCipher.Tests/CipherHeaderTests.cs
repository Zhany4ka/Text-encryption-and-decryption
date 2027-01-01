using System.Buffers.Binary;

namespace ConsoleApplication.Tests;

public class CipherHeaderTests
{
    private static byte[] Payload(byte version, int length, int? iterations = null)
    {
        var payload = new byte[length];
        payload[0] = version;
        if (iterations is not null && length >= 1 + CipherFormat.IterationsSize)
        {
            BinaryPrimitives.WriteInt32BigEndian(
                payload.AsSpan(1, CipherFormat.IterationsSize), iterations.Value);
        }
        return payload;
    }

    [Fact]
    public void ParsesVersion1Header()
    {
        var header = CipherHeader.Parse(Payload(CipherFormat.Version1, CipherFormat.HeaderSize + CipherFormat.TagSize));

        Assert.Equal(CipherFormat.Version1, header.Version);
        Assert.Equal(CipherFormat.DefaultIterations, header.Iterations);
        Assert.Equal(CipherFormat.HeaderSize, header.HeaderSize);
        Assert.Equal(1, header.SaltOffset);
    }

    [Fact]
    public void ParsesVersion2Header()
    {
        var header = CipherHeader.Parse(Payload(
            CipherFormat.Version2,
            CipherFormat.Version2HeaderSize + CipherFormat.TagSize,
            123_456));

        Assert.Equal(CipherFormat.Version2, header.Version);
        Assert.Equal(123_456, header.Iterations);
        Assert.Equal(CipherFormat.Version2HeaderSize, header.HeaderSize);
        Assert.Equal(1 + CipherFormat.IterationsSize, header.SaltOffset);
    }

    [Fact]
    public void ComputesCiphertextLengthFromPayloadLength()
    {
        var length = CipherFormat.Version2HeaderSize + CipherFormat.TagSize + 42;
        var header = CipherHeader.Parse(Payload(CipherFormat.Version1, length));

        Assert.Equal(length - CipherFormat.Version2HeaderSize - CipherFormat.TagSize,
            CipherHeader.Parse(Payload(CipherFormat.Version2, length, 100_000))
                .CiphertextLength(length));
        Assert.Equal(length - CipherFormat.HeaderSize - CipherFormat.TagSize,
            header.CiphertextLength(length));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(16)]
    public void RejectsEmptyOrTooShortPayloads(int length)
    {
        Assert.Throws<FormatException>(() => CipherHeader.Parse(new byte[length]));
    }

    [Fact]
    public void RejectsVersion1PayloadShorterThanHeaderAndTag()
    {
        Assert.Throws<FormatException>(() => CipherHeader.Parse(
            Payload(CipherFormat.Version1, CipherFormat.HeaderSize + CipherFormat.TagSize - 1)));
    }

    [Fact]
    public void AcceptsVersion1PayloadOfExactMinimumLength()
    {
        var header = CipherHeader.Parse(
            Payload(CipherFormat.Version1, CipherFormat.HeaderSize + CipherFormat.TagSize));

        Assert.Equal(CipherFormat.HeaderSize, header.HeaderSize);
    }

    [Fact]
    public void RejectsVersion2PayloadShorterThanHeaderAndTag()
    {
        Assert.Throws<FormatException>(() => CipherHeader.Parse(Payload(
            CipherFormat.Version2,
            CipherFormat.Version2HeaderSize + CipherFormat.TagSize - 1,
            100_000)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99_999)]
    [InlineData(10_000_001)]
    [InlineData(-1)]
    public void RejectsVersion2IterationCountsOutOfRange(int iterations)
    {
        var payload = Payload(
            CipherFormat.Version2,
            CipherFormat.Version2HeaderSize + CipherFormat.TagSize,
            100_000);
        BinaryPrimitives.WriteInt32BigEndian(
            payload.AsSpan(1, CipherFormat.IterationsSize), iterations);

        Assert.Throws<FormatException>(() => CipherHeader.Parse(payload));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(42)]
    [InlineData(255)]
    public void RejectsUnknownVersions(byte version)
    {
        var payload = Payload(version, CipherFormat.Version2HeaderSize + CipherFormat.TagSize, 100_000);

        var error = Assert.Throws<FormatException>(() => CipherHeader.Parse(payload));

        Assert.Contains("Unsupported", error.Message, StringComparison.Ordinal);
    }
}
