namespace ConsoleApplication;

/// <summary>
/// Layout constants for the encrypted message format. The on-disk layout is
/// documented in docs/FORMAT.md; keep the two in sync.
/// </summary>
internal static class CipherFormat
{
    internal const byte Version1 = 1;
    internal const byte Version2 = 2;

    /// <summary>Version used for new encryptions.</summary>
    internal const byte CurrentVersion = Version1;

    internal const int SaltSize = 16;
    internal const int NonceSize = 12;
    internal const int TagSize = 16;
    internal const int KeySize = 32;

    /// <summary>Size of the big-endian iteration counter in version 2.</summary>
    internal const int IterationsSize = 4;
    internal const int DefaultIterations = 600_000;

    /// <summary>Lowest linear cost accepted for version 2 messages.</summary>
    internal const int MinIterations = 100_000;

    /// <summary>Highest linear cost accepted for version 2 messages.</summary>
    internal const int MaxIterations = 10_000_000;

    /// <summary>Version 1 header: version, salt, nonce.</summary>
    internal const int HeaderSize = 1 + SaltSize + NonceSize;

    /// <summary>Version 2 header: version, iterations, salt, nonce.</summary>
    internal const int Version2HeaderSize = 1 + IterationsSize + SaltSize + NonceSize;
}
