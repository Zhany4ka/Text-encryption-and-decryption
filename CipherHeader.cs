using System;
using System.Buffers.Binary;

namespace ConsoleApplication;

/// <summary>
/// Parsed header of an encrypted payload. Validates the version, the total
/// length and, for version 2, the stored iteration count before any key
/// derivation happens.
/// </summary>
internal readonly record struct CipherHeader(
    byte Version,
    int Iterations,
    int HeaderSize,
    int SaltOffset)
{
    internal static CipherHeader Parse(ReadOnlySpan<byte> payload)
    {
        if (payload.Length < 1 + CipherFormat.TagSize)
            throw new FormatException("Unsupported encrypted message.");

        switch (payload[0])
        {
            case CipherFormat.Version1:
                if (payload.Length < CipherFormat.HeaderSize + CipherFormat.TagSize)
                    throw new FormatException("Unsupported encrypted message.");
                return new CipherHeader(
                    CipherFormat.Version1,
                    CipherFormat.DefaultIterations,
                    CipherFormat.HeaderSize,
                    1);

            case CipherFormat.Version2:
                if (payload.Length < CipherFormat.Version2HeaderSize + CipherFormat.TagSize)
                    throw new FormatException("Unsupported encrypted message.");
                var iterations = BinaryPrimitives.ReadInt32BigEndian(
                    payload.Slice(1, CipherFormat.IterationsSize));
                if (iterations < CipherFormat.MinIterations
                    || iterations > CipherFormat.MaxIterations)
                    throw new FormatException("Unsupported encrypted message.");
                return new CipherHeader(
                    CipherFormat.Version2,
                    iterations,
                    CipherFormat.Version2HeaderSize,
                    1 + CipherFormat.IterationsSize);

            default:
                throw new FormatException("Unsupported encrypted message.");
        }
    }

    /// <summary>Number of ciphertext bytes after the header and tag.</summary>
    internal int CiphertextLength(int payloadLength)
    {
        return payloadLength - HeaderSize - CipherFormat.TagSize;
    }
}
