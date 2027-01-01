# Text Encryption and Decryption

A .NET 8 console example that encrypts UTF-8 text with AES-GCM. It reads input from standard input and writes the result to standard output. Both commands read the same passphrase from the `TEXT_CIPHER_PASSWORD` environment variable.

## Run

In Bash, set the passphrase for the current shell and build the project once.

```sh
read -rsp 'Passphrase: ' TEXT_CIPHER_PASSWORD
echo
export TEXT_CIPHER_PASSWORD
dotnet build -o out
```

Use the built executable assembly to run both commands.

```sh
printf 'Hello world\n' | dotnet out/TextCipher.dll encrypt > message.txt
dotnet out/TextCipher.dll decrypt < message.txt
```

Decryption returns the original text, including its trailing newlines if present. If the input or passphrase is invalid, the program returns a failure status and writes no plaintext.

## Message format

Version 1 is a Base64-encoded sequence containing one version byte, a 16-byte salt, a 12-byte nonce, a 16-byte authentication tag and the encrypted text. The header is authenticated. The key is derived with PBKDF2-HMAC-SHA256 and 600,000 iterations. Each encryption generates a fresh salt and nonce.

The earlier demos emitted ciphertext without saving the salt needed for decryption. The versioned format is required by the new commands.
