namespace ConsoleApplication.Tests;

public class ApiArgumentTests
{
    private const string Password = "test-passphrase";

    [Fact]
    public void EncryptRejectsNullInput()
    {
        Assert.Throws<ArgumentNullException>("input", () => TextCipher.Encrypt(null!, Password));
    }

    [Fact]
    public void EncryptRejectsNullPassword()
    {
        Assert.Throws<ArgumentNullException>("password", () => TextCipher.Encrypt("data", null!));
    }

    [Fact]
    public void EncryptRejectsEmptyPassword()
    {
        var error = Assert.Throws<ArgumentException>("password", () => TextCipher.Encrypt("data", ""));

        Assert.Contains("must not be empty", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DecryptRejectsNullInput()
    {
        Assert.Throws<ArgumentNullException>("input", () => TextCipher.Decrypt(null!, Password));
    }

    [Fact]
    public void DecryptRejectsNullPassword()
    {
        Assert.Throws<ArgumentNullException>("password", () => TextCipher.Decrypt("AAAA", null!));
    }

    [Fact]
    public void DecryptRejectsEmptyPassword()
    {
        Assert.Throws<ArgumentException>("password", () => TextCipher.Decrypt("AAAA", ""));
    }

    [Fact]
    public void VerifyRejectsNullAndEmptyPasswords()
    {
        Assert.Throws<ArgumentNullException>("password", () => TextCipher.Verify("AAAA", null!));
        Assert.Throws<ArgumentException>("password", () => TextCipher.Verify("AAAA", ""));
        Assert.Throws<ArgumentNullException>("input", () => TextCipher.Verify(null!, Password));
    }

    [Fact]
    public void EncryptWithOptionsRejectsInvalidArguments()
    {
        Assert.Throws<ArgumentNullException>("input", () => TextCipher.EncryptWithOptions(
            null!, Password, CipherFormat.Version2, 100_000));
        Assert.Throws<ArgumentNullException>("password", () => TextCipher.EncryptWithOptions(
            "data", null!, CipherFormat.Version2, 100_000));
        Assert.Throws<ArgumentException>("password", () => TextCipher.EncryptWithOptions(
            "data", "", CipherFormat.Version2, 100_000));
    }

    [Fact]
    public void EncryptWithParametersRejectsInvalidArguments()
    {
        var salt = new byte[CipherFormat.SaltSize];
        var nonce = new byte[CipherFormat.NonceSize];

        Assert.Throws<ArgumentNullException>("input", () => TextCipher.EncryptWithParameters(
            null!, Password, salt, nonce));
        Assert.Throws<ArgumentNullException>("password", () => TextCipher.EncryptWithParameters(
            "data", null!, salt, nonce));
        Assert.Throws<ArgumentException>("password", () => TextCipher.EncryptWithParameters(
            "data", "", salt, nonce));
    }

    [Fact]
    public void BuildPayloadRejectsNullAndEmptyPasswords()
    {
        var salt = new byte[CipherFormat.SaltSize];
        var nonce = new byte[CipherFormat.NonceSize];

        Assert.Throws<ArgumentNullException>("password", () => TextCipher.BuildPayload(
            "data"u8, null!, salt, nonce));
        Assert.Throws<ArgumentException>("password", () => TextCipher.BuildPayload(
            "data"u8, "", salt, nonce));
        Assert.Throws<ArgumentNullException>("password", () => TextCipher.BuildPayload(
            "data"u8, null!, CipherFormat.Version2, 100_000, salt, nonce));
        Assert.Throws<ArgumentException>("password", () => TextCipher.BuildPayload(
            "data"u8, "", CipherFormat.Version2, 100_000, salt, nonce));
    }

    [Fact]
    public void PasswordValidationHappensBeforeOtherChecks()
    {
        var error = Assert.Throws<ArgumentException>(() => TextCipher.BuildPayload(
            "data"u8, "", 99, 0, new byte[1], new byte[1]));

        Assert.Equal("password", error.ParamName);
    }

    [Fact]
    public void WhitespaceOnlyPassphrasesAreStillAllowed()
    {
        const string whitespace = "   ";

        var message = TextCipher.Encrypt("data", whitespace);

        Assert.Equal("data", TextCipher.Decrypt(message, whitespace));
    }
}
