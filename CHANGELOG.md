# Changelog

All notable changes to this project. The format follows Keep a Changelog and
the version numbers follow Semantic Versioning for the CLI.

## [1.0.0] — 2026-01-01

This release turns the two-command demo into a versioned, tested tool while
keeping the original version 1 message format readable.

### Added

- **Format version 2** with a big-endian iteration count stored in the
  authenticated header. New encryptions use it by default (600,000 iterations);
  accepted costs are 100,000–10,000,000 and out-of-range values are rejected
  before key derivation.
- Automatic version detection in `decrypt`; version 1 messages with the fixed
  600,000-iteration cost remain decryptable.
- `--format 1|2` and `--iterations N` options for encryption.
- File input and output: `-i`/`--input`, `-o`/`--output`; `-` selects standard
  input/output. Output files are written via a temporary file and an atomic
  replace, so failures do not create or modify the target and leave no
  temporary file behind.
- `--password-file PATH` (`-p`) and the `TEXT_CIPHER_PASSWORD_FILE` fallback.
  A leading BOM and one trailing line ending are stripped from passphrase
  files; empty files are rejected.
- `--wrap` with `--wrap-width N` (16–128, default 76) for folded Base64 output.
- `inspect` command: prints version, iterations, salt, nonce and ciphertext
  size without a passphrase; `--json` gives a machine-readable report.
- `verify` command: authenticates and validates UTF-8 without printing the
  plaintext; prints `OK` or reports failure, with optional JSON.
- `--help`/`-h` after any command and `--version` with a semantic version.
- UTF-8 BOM stripping for input files.
- API validation: null input and null/empty passphrases are rejected with
  `ArgumentNullException` / `ArgumentException`.
- Clearer error messages: I/O errors name the failed action (read input, write
  output, read passphrase file); invalid UTF-8, malformed messages and
  authentication failures each have stable messages.
- xUnit test project covering round trips (Unicode, empty, large), payload
  layout, fresh salt/nonce, authentication failures, header tampering,
  truncation, unknown versions, invalid UTF-8, option validation, the fixed
  test vectors for both format versions, every single-byte change and every
  truncation of a version 2 payload, seeded randomized round trips, CLI
  parsing/exit codes/file and passphrase handling, BOM handling, inspect and
  verify reports, and atomic output behaviour.
- Documentation: `docs/FORMAT.md` (layout, error contract, test vectors),
  `docs/CLI.md`, `docs/SECURITY.md`, `docs/DESIGN.md`, `docs/TESTING.md`, an
  updated README and this changelog.
- Solution file (`TextCipher.sln`); nullable analysis and warnings-as-errors
  in the main project.

### Changed

- Command parsing moved out of `Program` into `CommandLine`; the command
  workflow moved into `Cli.Run`, which accepts injected streams and an
  environment lookup for testing.
- Format constants live in `CipherFormat`; header parsing/validation is shared
  through `CipherHeader` between decryption, verification and inspection.
- Decryption reuses a single `DecryptToBytes` path; `verify` shares it and only
  validates UTF-8 without materialising plaintext as a string.
- `decrypt` writes exactly the plaintext with no added newline; `encrypt`
  keeps adding one newline to its Base64 output.

### Fixed

- I/O failures no longer masquerade as encryption/decryption errors, and
  `--output` is never left half-written or created on failure.
- Invalid UTF-8 in an input file is reported as an input error instead of an
  unhandled decoder exception.
- A UTF-8 BOM at the start of an input or passphrase file no longer becomes
  part of the text or passphrase.
- `null` input and empty passphrases are rejected at the API boundary instead
  of failing later or producing a message with an empty key.
- Unknown version bytes, truncated payloads and version 2 iteration counts
  outside the supported range are rejected consistently as malformed messages.

### Security

- Version 2 iteration counts are authenticated and bounded; crafted messages
  cannot force an unbounded PBKDF2 cost.
- Keys and plaintext byte buffers are cleared in `finally` blocks; the plaintext
  is decoded as strict UTF-8 only after successful authentication.
- The version byte is part of the authenticated header, so formats cannot be
  confused with each other.

## Earlier history

- Initial commits created `Encrypt.cs`, `Decrypt.cs`, `Program.cs` and a
  README. A later change introduced the versioned, authenticated format with a
  saved salt; the original demo output is not compatible.

[1.0.0]: https://github.com/Zhany4ka/Text-encryption-and-decryption
