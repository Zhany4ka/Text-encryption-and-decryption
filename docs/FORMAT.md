# Message format

The program reads and writes a **Base64-encoded binary payload**. Standard
Base64 with `+`, `/` and `=` padding is used. The decoder ignores ASCII
whitespace, so messages may be folded across lines; `encrypt --wrap` uses this
to wrap output. Everything after Base64 decoding is part of the authenticated
format described below.

All multi-byte integers are big-endian. Offsets are zero-based.

## Cryptography

| Parameter | Value |
| --- | --- |
| Key derivation | PBKDF2-HMAC-SHA256 |
| Derived key | 32 bytes (AES-256) |
| Cipher | AES-GCM |
| Nonce | 12 bytes |
| Authentication tag | 16 bytes |
| Associated data | the complete header (version-specific, see below) |
| Plaintext encoding | UTF-8, strict (see below) |
| Passphrase encoding | UTF-8, as passed to `Rfc2898DeriveBytes.Pbkdf2(string, ...)` |

Each encryption draws a fresh random salt and nonce from the operating system
CSPRNG. A wrong passphrase, a modified header, tag or ciphertext, or a
truncated payload all fail authentication.

## Version 1

| Offset | Size | Field |
| ---: | ---: | --- |
| 0 | 1 | version = `0x01` |
| 1 | 16 | salt |
| 17 | 12 | nonce |
| 29 | 16 | authentication tag |
| 45 | *n* | ciphertext |

The header is 29 bytes. PBKDF2 always uses **600,000 iterations**, which are
not stored in the message.

## Version 2 (default)

| Offset | Size | Field |
| ---: | ---: | --- |
| 0 | 1 | version = `0x02` |
| 1 | 4 | PBKDF2 iteration count, unsigned 32-bit big-endian |
| 5 | 16 | salt |
| 21 | 12 | nonce |
| 33 | 16 | authentication tag |
| 49 | *n* | ciphertext |

The header is 33 bytes and includes the iteration count, so the cost is
authenticated together with the version, salt and nonce.

- New encryptions use version 2 with **600,000 iterations** by default.
- `--iterations N` selects a different cost for version 2. The accepted range
  is **100,000 to 10,000,000** inclusive. Lower values weaken passphrase
  protection; higher values only slow down decryption.
- Decryption reads the iteration count from the header and rejects values
  outside the accepted range *before* deriving a key, which bounds the work an
  attacker can force with a crafted message.
- Version 2 messages can never be valid version 1 messages: the version byte is
  part of the authenticated header.

`--format 1` still produces version 1 messages so that existing readers can be
served. There is no way to choose a non-default iteration count for version 1,
because version 1 does not store one.

## Decryption procedure

1. Base64-decode the input (`FormatException` on malformed Base64).
2. Parse the header: check the version, the minimum length for that version,
   and for version 2 the iteration range (`FormatException`, message
   `Unsupported encrypted message.`).
3. Derive the key with the version's iteration count.
4. AES-GCM decrypt with the header as associated data
   (`CryptographicException` on any authentication failure).
5. Decode the plaintext as strict UTF-8; invalid sequences are rejected with an
   `ArgumentException`-derived decoder exception. Plaintext is only returned
   after this check.
6. Clear the derived key and plaintext buffers in `finally` blocks.

`verify` performs steps 1-5 without returning or printing the plaintext and
reports only the format version.

## Error contract

| Condition | Exception | CLI result |
| --- | --- | --- |
| Not Base64, unknown version, too short, iteration count out of range | `FormatException` | exit 1, `Decryption failed...` |
| Wrong passphrase, modified header/tag/ciphertext, truncated ciphertext | `CryptographicException` | exit 1, `Decryption failed...` |
| Plaintext is not valid UTF-8 | decoder fallback (`ArgumentException`) | exit 1, `Decryption failed...` |
| Null input, null or empty passphrase (API) | `ArgumentNullException` / `ArgumentException` | CLI reports a usage error before calling the API |

## Test vectors

Both vectors use the passphrase `test-passphrase`, the plaintext
`known answer` (UTF-8) and

- salt = `000102030405060708090A0B0C0D0E0F`
- nonce = `000102030405060708090A0B`

Version 1 (`encrypt --format 1` with these random values):

```
AQABAgMEBQYHCAkKCwwNDg8AAQIDBAUGBwgJCgsLGhGNPEGQNm2nRi8g6xqpLXumrdjlR99z84gF
```

Version 2 with 100,000 iterations (`--format 2 --iterations 100000` with these
random values):

```
AgABhqAAAQIDBAUGBwgJCgsMDQ4PAAECAwQFBgcICQoLqcD8+9LSSGONMlS6oUIyqJi4DdLPqqbYyOQ/AQ==
```

These exact values are asserted in
`tests/TextCipher.Tests/KnownAnswerTests.cs`. Because the salt and nonce are
normally random, a freshly encrypted message will look different even for the
same text and passphrase.

To check a vector manually (Bash):

```sh
export TEXT_CIPHER_PASSWORD='test-passphrase'
printf '%s' 'AQABAgMEBQYHCAkKCwwNDg8AAQIDBAUGBwgJCgsLGhGNPEGQNm2nRi8g6xqpLXumrdjlR99z84gF' \
  | dotnet out/TextCipher.dll decrypt
# known answer
```

## Compatibility notes

- The earlier demo code emitted ciphertext without saving the salt, so it
  cannot be decrypted by this program.
- Version 1 readers reject version 2 messages and vice versa; readers built
  from this source support both and detect the version automatically.
- Changing any header field, including the iteration count, always changes the
  authenticated data and invalidates the tag. A version 2 message whose
  iteration count is edited within range therefore fails as an authentication
  error, while an out-of-range value is rejected as malformed.
