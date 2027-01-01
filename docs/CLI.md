# Command-line reference

```
TextCipher <command> [options]
```

The same executable is used for every command. Build it once and run the
assembly (or `dotnet run --project TextCipher.csproj -- <command>` during
development):

```sh
dotnet build -o out
dotnet out/TextCipher.dll encrypt --input message.txt --output message.enc
```

## Commands

| Command | Purpose | Needs passphrase |
| --- | --- | --- |
| `encrypt` | Encrypt UTF-8 text from stdin or `--input`. | yes |
| `decrypt` | Decrypt a Base64 message from stdin or `--input`; the format version is detected automatically. | yes |
| `inspect` | Print the version, iteration count, salt, nonce and ciphertext size of a message. | no |
| `verify` | Check that a message authenticates and decodes without printing the plaintext. | yes |
| `--help`, `-h`, `help` | Print usage. Also accepted after any command (`encrypt --help`). | no |
| `--version` | Print `TextCipher <semantic version>`. | no |

## Options

| Option | Commands | Meaning |
| --- | --- | --- |
| `-i`, `--input PATH` | encrypt, decrypt, inspect, verify | Read input from `PATH`. `-` or omission means standard input. The file must be UTF-8; a leading UTF-8 BOM is stripped. |
| `-o`, `--output PATH` | encrypt, decrypt, inspect, verify | Write the result to `PATH`. `-` or omission means standard output. Files are written as UTF-8 without BOM via a temporary file and an atomic replace. |
| `-f`, `--format VERSION` | encrypt | `1`, `v1`, `2` or `v2` (case-insensitive). Default: `2`. |
| `--iterations N` | encrypt | PBKDF2 iterations for format 2, `100000` to `10000000`. Default: `600000`. Rejected with `--format 1`. |
| `--wrap` | encrypt | Break Base64 output into lines. Default width 76. |
| `--wrap-width N` | encrypt | Line width for `--wrap`, `16` to `128`. Requires `--wrap`. |
| `-p`, `--password-file PATH` | encrypt, decrypt, verify | Read the passphrase from `PATH`. |
| `--json` | inspect, verify | Emit a JSON report instead of text. |

Options may appear in any order after the command. Repeating a value option is
an error. `--input` cannot be combined with a positional text argument: input
text is supplied only via `--input` or standard input.

## Passphrase sources

For `encrypt`, `decrypt` and `verify` the passphrase is resolved in this order:

1. `--password-file PATH` (`-p`), if given;
2. otherwise `TEXT_CIPHER_PASSWORD`;
3. otherwise the file named by `TEXT_CIPHER_PASSWORD_FILE`.

An empty passphrase is rejected. For a passphrase file, a leading UTF-8 BOM is
ignored and exactly one trailing line ending (`\r\n`, `\n` or `\r`) is removed;
all other characters, including spaces, are part of the passphrase. The file
must be valid UTF-8 and non-empty. `inspect` never reads any passphrase source.

## Input and output behaviour

- `encrypt` writes the Base64 message followed by one platform newline
  (`Environment.NewLine`); with `--wrap`, lines inside the Base64 body are
  separated by `\n`.
- `decrypt` writes the exact plaintext with no added newline, so round trips
  preserve trailing newlines.
- `inspect` text output is six `key: value` lines: `version`, `iterations`,
  `salt` (lowercase hex), `nonce` (lowercase hex), `ciphertext-bytes` and
  `payload-bytes` (the decoded payload size including header and tag). With
  `--json` the object has the same information as `version`, `iterations`,
  `salt`, `nonce`, `ciphertextBytes` and `payloadBytes`.
- `verify` prints `OK` and a newline on success. With `--json` it prints
  `{"command":"verify","valid":true,"version":2}` (or `1` for legacy messages).
  On failure it prints nothing to standard output.
- On failure, `--output` targets are not created or modified. A temporary file
  used for the atomic write is removed if writing or replacing fails.
- Standard input is decoded as UTF-8. File input is decoded as strict UTF-8
  after an optional BOM.

## Exit codes

| Code | Meaning |
| ---: | --- |
| 0 | Success (including `--help` and `--version`). |
| 1 | Operation failed: authentication/format error, invalid UTF-8 input, or an I/O error. |
| 2 | Usage or configuration error: unknown command/option, missing value, invalid number or language, missing/empty passphrase source, or an empty passphrase file. |

## Examples

```sh
export TEXT_CIPHER_PASSWORD='test-passphrase'

# Encrypt and decrypt through pipes.
printf 'Hello, world!\n' | dotnet out/TextCipher.dll encrypt > message.enc
dotnet out/TextCipher.dll decrypt < message.enc

# Encrypt a file with explicit cost and wrapping.
dotnet out/TextCipher.dll encrypt \
  --input notes.txt --output notes.enc --iterations 800000 --wrap

# Inspect a message without knowing the passphrase.
dotnet out/TextCipher.dll inspect --input notes.enc
# version: 2
# iterations: 800000
# salt: ...
# nonce: ...
# ciphertext-bytes: ...
# payload-bytes: ...

# Check a message without printing the plaintext.
dotnet out/TextCipher.dll verify --input notes.enc
# OK

# Legacy-compatible encryption.
dotnet out/TextCipher.dll encrypt --format 1 --input notes.txt --output notes.v1.enc

# Machine-readable reports.
dotnet out/TextCipher.dll inspect --input notes.enc --json
dotnet out/TextCipher.dll verify --input notes.enc --json

# Passphrase from a file (one trailing newline is ignored).
printf 'test-passphrase\n' > pass.txt
dotnet out/TextCipher.dll decrypt --input notes.enc --password-file pass.txt
```

## Error messages

Errors go to standard error and always include a short action, for example:

| Situation | Message (prefix) |
| --- | --- |
| Missing input file | `I/O error: cannot read input: ...` |
| Unwritable output target | `I/O error: cannot write output: ...` |
| Missing/unreadable passphrase file | `I/O error: cannot read passphrase file: ...` |
| Passphrase file is not UTF-8 | `Passphrase file is not valid UTF-8.` |
| Passphrase file is empty | `Passphrase file is empty.` |
| Wrong passphrase or corrupted message | `Decryption failed. Check the password and encrypted input.` |
| Invalid UTF-8 supplied to `encrypt` | `Encryption failed. Check the UTF-8 input.` |
| `verify` failure | `Verification failed. Check the password and encrypted input.` |
| `inspect` failure | `Inspect failed. Check the encrypted input.` |
| Usage error | description of the problem followed by the usage text |

When a usage error occurs before a command runs, the usage text is printed
after the message. Help output goes to standard output; errors go to standard
error.
