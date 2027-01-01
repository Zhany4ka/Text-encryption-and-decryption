# Security notes

This document describes what the program does and does not protect. It is a
small command-line example around standard .NET cryptography; it has not been
independently audited.

## Design

- **Authenticated encryption.** AES-256-GCM encrypts and authenticates the
  payload. The complete header (version, and for version 2 the iteration count,
  salt and nonce) is supplied as associated data, so changing any header byte
  causes authentication to fail. There is no separate MAC that could be
  forgotten or mismatched.
- **Key derivation.** PBKDF2-HMAC-SHA256 with a fresh random 16-byte salt per
  message produces the 32-byte key. Version 2 stores the iteration count in the
  authenticated header; new messages default to 600,000 iterations.
- **Fresh randomness.** Salt and nonce are generated with
  `RandomNumberGenerator.Fill` for every encryption. The nonce is never reused
  with the same key in normal operation. Deterministic salt/nonce helpers are
  `internal` and only visible to the test assembly; they must not be used to
  produce real messages.
- **No custom cryptography.** All primitives come from
  `System.Security.Cryptography` (`Rfc2898DeriveBytes.Pbkdf2`, `AesGcm`).
- **Strict decoding.** Decryption authenticates before interpreting plaintext.
  Plaintext must be valid UTF-8; invalid sequences are rejected rather than
  silently replaced. Unknown versions, truncated payloads and version 2
  iteration counts outside 100,000-10,000,000 are rejected before key
  derivation.
- **Work bounds.** Rejecting out-of-range iteration counts prevents a crafted
  message from forcing an arbitrarily expensive PBKDF2 computation. Messages
  are processed in memory, so this is not a defence against memory exhaustion
  from very large input files.

## Passphrase handling

- **Command-line arguments are not used for passphrases.** Use
  `TEXT_CIPHER_PASSWORD`, `TEXT_CIPHER_PASSWORD_FILE`, or `--password-file`.
  This avoids the passphrase appearing in process listings or shell history.
- Environment variables are visible to the process owner and, on some systems
  or configurations, to other processes. Passphrase files are only as private
  as their filesystem permissions; the program does not check or change them.
- A passphrase file may contain a leading UTF-8 BOM and one trailing line
  ending; those are ignored. Everything else, including spaces, is part of the
  passphrase.
- Empty passphrases are rejected. There is no password-strength policy: use a
  long, unique passphrase. PBKDF2 slows guessing but cannot make a weak
  passphrase safe.
- The passphrase is held as a managed `string`. Unlike keys and plaintext byte
  buffers it cannot be reliably wiped from memory by the program. Avoid
  environments where process memory is exposed.
- `verify` does not print plaintext, and `inspect` needs no passphrase, but
  both still handle the message data in memory. `inspect` reports only public
  header fields; salt, nonce and the iteration count are not secret.

## Memory and temporary data

- Derived keys and plaintext byte buffers are cleared with
  `CryptographicOperations.ZeroMemory` in `finally` blocks. Plaintext returned
  to the caller as a `string` or written to a stream cannot be wiped by the
  library.
- When `--output` is used, the result is first written to a temporary file in
  the target directory and then moved into place, so an existing file is not
  left half-written on failure. If the process crashes at the wrong moment, a
  temporary file whose name starts with `.` and ends with `.tmp` may remain.
  Temporary files are not encrypted; protect the directory accordingly.
- Input files are read fully into memory. There is no streaming or chunked
  format; messages are limited by available memory. Files are decoded as UTF-8
  text, so this tool is intended for text, not arbitrary binary data.
- Replacing an output file is atomic on a best-effort basis via
  `File.Move(..., overwrite: true)`. Filesystems that do not support atomic
  replace may expose intermediate state.

## What is not protected

- **Message length and metadata.** Ciphertext length reveals the plaintext
  length. File names, timestamps and access patterns are outside the format.
- **Endpoint security.** If the machine or the passphrase source is
  compromised, the message can be decrypted. This tool does not defend against
  keyloggers, malicious processes, or a compromised passphrase file.
- **Traffic analysis.** Base64 text is recognisable as encrypted output.
- **Integrity of the executable.** Verify the source and build you run; the
  program does not implement signed releases.
- **Password recovery.** There is no recovery mechanism for a lost passphrase.
- **Non-text payloads.** There is no binary mode; the API encrypts strings and
  validates UTF-8 on decryption.

## Version 1 (legacy)

Version 1 has a fixed cost of 600,000 iterations and authenticates its header.
It is supported for decryption and for `encrypt --format 1` compatibility. It
does not allow a higher iteration count; use the version 2 default for new
messages. Version 1 messages cannot be silently interpreted as version 2 or
vice versa: the version byte is authenticated.

## Rationale for the version 2 limits

- `MinIterations = 100,000` keeps a stored message from selecting a
  pathologically cheap (or zero) cost; it is also the minimum accepted by
  `--iterations`.
- `MaxIterations = 10,000,000` bounds the CPU time a crafted message can
  consume before authentication. Raising it is a deliberate trade-off between
  maximum protection and resistance to denial of service.

The bounds are enforced in both the header parser used by `decrypt`/`verify`
and the encryption parameter validation.

## Dependency surface

The project targets .NET 8 and uses only the base class library at runtime. The
test project uses xUnit from NuGet and is not part of the shipped program.

## Reporting

Security issues in this example project can be reported through the
repository's issue tracker. Please do not include real passphrases or real
encrypted secrets in a report; use synthetic sample data.
