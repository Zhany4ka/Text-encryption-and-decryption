using System.Text;

namespace ConsoleApplication.Tests;

public class RandomizedRoundTripTests
{
    private const int Iterations = 100_000;

    [Fact]
    public void RandomlyGeneratedMixedScriptMessagesRoundTrip()
    {
        var random = new Random(20260101);

        for (var iteration = 0; iteration < 24; iteration++)
        {
            var message = RandomMessage(random);
            var passphrase = RandomPassphrase(random);

            var encrypted = TextCipher.EncryptWithOptions(
                message, passphrase, CipherFormat.Version2, Iterations);

            Assert.Equal(message, TextCipher.Decrypt(encrypted, passphrase));
            Assert.Equal(CipherFormat.Version2, TextCipher.Verify(encrypted, passphrase));
        }
    }

    [Fact]
    public void RandomlyGeneratedMessagesAlsoRoundTripInFormatOne()
    {
        var random = new Random(42);

        for (var iteration = 0; iteration < 6; iteration++)
        {
            var message = RandomMessage(random);
            var passphrase = RandomPassphrase(random);
            var salt = new byte[CipherFormat.SaltSize];
            var nonce = new byte[CipherFormat.NonceSize];
            random.NextBytes(salt);
            random.NextBytes(nonce);

            var payload = TextCipher.BuildPayload(
                Encoding.UTF8.GetBytes(message), passphrase,
                CipherFormat.Version1, CipherFormat.DefaultIterations, salt, nonce);
            var encrypted = Convert.ToBase64String(payload);

            Assert.Equal(message, TextCipher.Decrypt(encrypted, passphrase));
        }
    }

    private static string RandomMessage(Random random)
    {
        var length = random.Next(0, 96);
        var builder = new StringBuilder(length);
        for (var index = 0; index < length; index++)
        {
            builder.Append(random.Next(6) switch
            {
                0 => (char)random.Next('a', 'z' + 1),
                1 => (char)random.Next('A', 'Z' + 1),
                2 => (char)random.Next('А', 'Я' + 1),
                3 => (char)random.Next('а', 'я' + 1),
                4 => (char)random.Next(0x20, 0x7F),
                _ => "\t\n\r\u0000"[random.Next(4)],
            });
        }
        return builder.ToString();
    }

    private static string RandomPassphrase(Random random)
    {
        var length = random.Next(8, 24);
        return new string(Enumerable.Range(0, length)
            .Select(_ => (char)random.Next(0x21, 0x7F))
            .ToArray());
    }
}
