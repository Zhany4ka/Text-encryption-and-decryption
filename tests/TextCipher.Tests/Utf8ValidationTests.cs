namespace ConsoleApplication.Tests;

public class Utf8ValidationTests
{
    private const string Password = "test-passphrase";
    private static readonly byte[] Salt = Convert.FromHexString("000102030405060708090A0B0C0D0E0F");
    private static readonly byte[] Nonce = Convert.FromHexString("000102030405060708090A0B");

    [Fact]
    public void PayloadWhosePlaintextIsNotValidUtf8IsRejected()
    {
        var invalidUtf8 = new byte[] { 0xFF, 0xFE, 0x80 };
        var payload = TextCipher.BuildPayload(invalidUtf8, Password, Salt, Nonce);

        Assert.ThrowsAny<ArgumentException>(
            () => TextCipher.Decrypt(Convert.ToBase64String(payload), Password));
    }
}
