namespace ConsoleApplication;

/// <summary>
/// Layout constants for the encrypted message format. The on-disk layout is
/// documented in docs/FORMAT.md; keep the two in sync.
/// </summary>
internal static class CipherFormat
{
    internal const byte Version1 = 1;
    internal const int SaltSize = 16;
    internal const int NonceSize = 12;
    internal const int TagSize = 16;
    internal const int KeySize = 32;
    internal const int Iterations = 600_000;
    internal const int HeaderSize = 1 + SaltSize + NonceSize;
}
