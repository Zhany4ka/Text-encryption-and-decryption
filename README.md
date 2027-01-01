# Text Encryption and Decryption

A .NET 8 command-line tool that encrypts UTF-8 text with AES-256-GCM. It reads
text from standard input or a file, writes Base64 output, and detects the
format version automatically when decrypting. Passphrases are turned into keys
with PBKDF2-HMAC-SHA256; version 2 messages carry their own iteration count in
the authenticated header.

The original demo could not decrypt its own output because it did not save the
salt. The current program uses a versioned, authenticated format and keeps the
older version 1 readable. See [docs/FORMAT.md](docs/FORMAT.md) for the exact
byte layout, [docs/CLI.md](docs/CLI.md) for the command reference,
[docs/SECURITY.md](docs/SECURITY.md) for the threat model, and
[docs/DESIGN.md](docs/DESIGN.md) for the code structure.

## Requirements

- .NET SDK 8.0 (verified with 8.0.428).
- NuGet access for the test project (xUnit). The program itself has no package
  dependencies.

## Build

```sh
dotnet build -o out
```

This produces `out/TextCipher.dll`. Run it with `dotnet out/TextCipher.dll` (or
use `dotnet run --project TextCipher.csproj -- ...` during development). The
test project is excluded from the main project's sources; build it through
`dotnet test` or the solution file.

## Quick start

Provide the passphrase once in the current shell. In Bash:

```sh
read -rsp 'Passphrase: ' TEXT_CIPHER_PASSWORD
echo
export TEXT_CIPHER_PASSWORD
```

Then encrypt and decrypt:

```sh
printf 'Hello, world!\n' | dotnet out/TextCipher.dll encrypt > message.enc
dotnet out/TextCipher.dll decrypt < message.enc
# Hello, world!
```

Encryption adds a trailing newline to its Base64 output. Decryption writes the
original text exactly, including any trailing newlines. New messages use format
version 2 with 600,000 PBKDF2 iterations.

## Commands

| Command | Purpose |
| --- | --- |
| `encrypt` | Encrypt UTF-8 text from standard input or `--input`. |
| `decrypt` | Decrypt a Base64 message; version 1 and version 2 are detected automatically. |
| `inspect` | Print the header (version, iterations, salt, nonce, ciphertext size) without the passphrase. |
| `verify` | Check that a message decrypts with the passphrase without printing the plaintext. |
| `--help` / `-h` | Show usage. Also accepted after a command, e.g. `encrypt --help`. |
| `--version` | Show the program version. |

### Options

| Option | Commands | Description |
| --- | --- | --- |
| `-i`, `--input PATH` | encrypt, decrypt, inspect, verify | Read from PATH (`-` = stdin; the default). UTF-8, optional BOM. |
| `-o`, `--output PATH` | encrypt, decrypt, inspect, verify | Write to PATH (`-` = stdout; the default). UTF-8, atomic replace. |
| `-f`, `--format VER` | encrypt | `1`/`v1` or `2`/`v2`. Default: `2`. |
| `--iterations N` | encrypt | PBKDF2 iterations for format 2, 100,000–10,000,000. Default: 600,000. |
| `--wrap` | encrypt | Wrap Base64 output (default width 76). |
| `--wrap-width N` | encrypt | Width for `--wrap`, 16–128. Requires `--wrap`. |
| `-p`, `--password-file PATH` | encrypt, decrypt, verify | Read the passphrase from PATH. |
| `--json` | inspect, verify | Emit a JSON report. |

### Passphrase sources

`encrypt`, `decrypt` and `verify` resolve the passphrase in this order:

1. `--password-file PATH` (`-p`);
2. `TEXT_CIPHER_PASSWORD`;
3. the file named by `TEXT_CIPHER_PASSWORD_FILE`.

For a passphrase file, a leading UTF-8 BOM is ignored and one trailing line
ending is stripped. The rest, including spaces, is the passphrase; empty
passphrases are rejected. `inspect` never reads passphrase sources.

### Examples

```sh
# Files, wrapping, and a custom cost
export TEXT_CIPHER_PASSWORD='test-passphrase'
dotnet out/TextCipher.dll encrypt --input notes.txt --output notes.enc --iterations 800000 --wrap

# Inspect without the passphrase
dotnet out/TextCipher.dll inspect --input notes.enc
# version: 2
# iterations: 800000
# salt: ...
# nonce: ...
# ciphertext-bytes: ...
# payload-bytes: ...

# JSON reports
dotnet out/TextCipher.dll inspect --input notes.enc --json
dotnet out/TextCipher.dll verify --input notes.enc --json

# Verify without printing the plaintext
dotnet out/TextCipher.dll verify --input notes.enc
# OK

# Legacy-compatible encryption for readers that only know version 1
dotnet out/TextCipher.dll encrypt --format 1 --input notes.txt --output notes.v1.enc

# Passphrase file
printf 'test-passphrase\n' > pass.txt
dotnet out/TextCipher.dll decrypt --input notes.enc --password-file pass.txt
```

### Exit codes

| Code | Meaning |
| ---: | --- |
| 0 | Success, including help, version, inspect and verify. |
| 1 | Operation failed: wrong passphrase, damaged/invalid message, invalid UTF-8, or an I/O error. |
| 2 | Usage/configuration error: bad arguments, missing or empty passphrase source, empty passphrase file. |

Errors are written to standard error with an action prefix, for example
`I/O error: cannot read input: ...` or
`Decryption failed. Check the password and encrypted input.` No plaintext is
written when decryption fails, and an existing `--output` file is not modified
on failure.

## Message format

Version 2 (default) is a Base64-encoded binary payload:

```
version (1) | iterations (4, big-endian) | salt (16) | nonce (12) | tag (16) | ciphertext
```

The 33-byte header is authenticated as AES-GCM associated data. Version 1 uses
the same layout without the iteration field and a fixed cost of 600,000
iterations:

```
version (1) | salt (16) | nonce (12) | tag (16) | ciphertext
```

AES-256-GCM with a 32-byte key from PBKDF2-HMAC-SHA256, a fresh random salt and
nonce per message, and strict UTF-8 plaintext. Iteration counts outside
100,000–10,000,000 are rejected before key derivation. Full details, error
contract, and pinned test vectors are in [docs/FORMAT.md](docs/FORMAT.md).

## Testing

```sh
dotnet test TextCipher.sln
# or
dotnet test tests/TextCipher.Tests/TextCipher.Tests.csproj
```

The xUnit suite covers round trips (ASCII, Cyrillic, emoji, empty, large
inputs), wrong passphrases, header/tag/ciphertext tampering, truncation,
unknown versions, invalid UTF-8, the fixed test vectors, every single-byte
change of a version 2 payload, format version 2 bounds, CLI options and exit
codes, file and passphrase handling, BOM stripping, inspect/verify JSON, and
atomic output behaviour. Some tests use the default 600,000-iteration cost, so
the full run takes about a minute. See [docs/TESTING.md](docs/TESTING.md) for
the test layout and conventions.

## Security notes

- Use `TEXT_CIPHER_PASSWORD`, `TEXT_CIPHER_PASSWORD_FILE` or `--password-file`
  rather than putting a passphrase in a command line; the program never accepts
  a passphrase as an argument.
- Prefer the version 2 default; raise `--iterations` if your threat model
  warrants the extra cost. Legacy version 1 cannot store a custom cost.
- `inspect` needs no passphrase but only reports public header fields.
- This is a small example around standard .NET cryptography, not an audited
  product. See [docs/SECURITY.md](docs/SECURITY.md) for what is and is not
  protected (message length, memory, passphrase files, non-text payloads,
  streaming and other non-goals).

## Project layout

```
CipherFormat.cs       format constants and limits
CipherHeader.cs       shared header parsing and validation
Encrypt.cs            encryption, payload builder, key derivation
Decrypt.cs            decryption and silent verification
CommandLine.cs        argument parsing, usage text, version
Cli.cs                testable command workflow, file and passphrase handling
Program.cs            console entry point and encoding setup
TextCipher.csproj     .NET 8 executable project
TextCipher.sln        solution with the CLI and test projects
tests/TextCipher.Tests/  xUnit tests
docs/                 FORMAT.md, CLI.md, SECURITY.md, DESIGN.md, TESTING.md
```

## Compatibility

- Existing version 1 messages remain decryptable.
- Version 1 readers cannot read version 2 messages; update readers before
  switching senders. Use `--format 1` to produce messages for old readers.
- The ciphertext format is not compatible with the original demo, which did not
  store the salt.
- The program targets .NET 8; source builds with nullable analysis enabled and
  warnings treated as errors.
