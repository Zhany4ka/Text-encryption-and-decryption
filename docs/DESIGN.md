# Design overview

The project is a small .NET 8 console program plus an xUnit test project. The
source is deliberately flat: each file has one responsibility and the CLI core
is independent of the console.

## Files

| File | Responsibility |
| --- | --- |
| `TextCipher.csproj` | Executable project (nullable enabled, warnings as errors, tests excluded). |
| `CipherFormat.cs` | Layout constants and limits: versions, sizes, iteration bounds, default cost. |
| `CipherHeader.cs` | Parses and validates a header from a decoded payload before any key derivation. |
| `Encrypt.cs` | Public `Encrypt`, internal deterministic/test helpers, PBKDF2 derivation, payload builder, format option validation. |
| `Decrypt.cs` | Public `Decrypt`, internal `Verify`, shared `DecryptToBytes`; key/text buffer clearing. |
| `CommandLine.cs` | Pure argument parsing into `CliOptions`; usage text and version string. |
| `Cli.cs` | Command workflow with injectable input/output/error streams and environment lookup; passphrase sources; file I/O; report formatting. |
| `Program.cs` | Console entry point: configures UTF-8 console encodings and delegates to `Cli.Run`. |
| `tests/TextCipher.Tests/` | xUnit tests; `InternalsVisibleTo` exposes internal API to this assembly only. |

`docs/FORMAT.md` is the byte-level format specification and is kept in sync
with `CipherFormat` and the known-answer tests.

## Layers

```
Program (console setup)
  └── Cli.Run (args, streams, environment)
        ├── CommandLine.Parse ──► CliOptions
        ├── inspect:  Base64 → CipherHeader.Parse → report
        ├── verify:   Base64 → header → AES-GCM → UTF-8 validation → status
        ├── decrypt:  Base64 → header → AES-GCM → UTF-8 string → output
        └── encrypt:  UTF-8 string → random salt/nonce → AES-GCM → Base64 → output
```

### Parsing and validation

`CommandLine.Parse` never touches the filesystem, environment or console. It
distinguishes command-specific options and rejects values that cannot be valid
(`--format`, `--iterations`, `--wrap-width`). Cross-option rules such as
"`--iterations` is encrypt-only", "`--wrap-width` requires `--wrap`" and
"`--json` is inspect/verify-only" are checked after the loop, so the order of
options does not matter. `--help`/`-h` after any command returns the help
pseudo-command, which wins over other options and needs no passphrase.

### Header handling

`CipherHeader.Parse` validates the version byte, the minimum length for that
version and the version 2 iteration range, returning
`(Version, Iterations, HeaderSize, SaltOffset)`. Both `Decrypt`/`Verify` and
`inspect` use it, so the reported header is exactly the header that decryption
authenticates. Any malformed input becomes the same `FormatException` with the
message `Unsupported encrypted message.`; callers turn it into a generic
command failure without echoing attacker-controlled details.

### Cryptography

`Encrypt.BuildPayload` writes the header, computes the tag over the ciphertext
with the header as associated data, and returns the payload bytes. A single
private `ValidateVersionAndIterations` is shared by the public options path
and the internal test helpers. `Decrypt.DecryptToBytes` is the only decryption
path; `Decrypt` decodes bytes to a string and `Verify` validates UTF-8 with
`GetCharCount` and discards the bytes. Keys and plaintext buffers are cleared
with `ZeroMemory`; returned strings cannot be cleared.

### CLI orchestration

`Cli.Run` is a linear sequence of early-returning steps: help/version,
inspect, passphrase resolution, verify, then encrypt/decrypt. Each file
operation has its own error boundary so messages can name the failed action
(`cannot read input`, `cannot write output`, `cannot read passphrase file`).
Input is read into memory before any output is produced; file output goes
through `WriteFileAtomically` (temporary file in the target directory followed
by `File.Move(..., overwrite: true)`), and errors clean up the temporary file.
Standard output is only written after the complete result has been computed, so
a failed decryption never leaks partial plaintext.

`Cli.Run` takes `TextReader`, `TextWriter` and a
`Func<string, string?>` environment lookup as parameters. Tests inject
`StringReader`/`StringWriter` and in-memory environment functions, which makes
exit codes, messages, file effects and stream contents testable without
spawning processes.

## Exit codes and error model

- `0` — success, including help/version/inspect/verify.
- `1` — operation failure: authentication/format errors, invalid UTF-8, I/O.
- `2` — usage/configuration errors: bad arguments, missing or empty
  passphrase source.

The API throws typed exceptions (`FormatException`, `CryptographicException`,
`ArgumentException`/`ArgumentNullException`, `DecoderFallbackException` from
`System.Text`); the CLI maps them to stable messages. The API never returns a
decryption result unless authentication and UTF-8 validation both succeeded.

## Extending

- **New format version:** add constants to `CipherFormat`, teach
  `CipherHeader.Parse` to validate and describe the header, add a case to
  `ValidateVersionAndIterations` and `BuildPayload`/`DecryptToBytes`, then pin a
  known-answer vector and document the layout in `docs/FORMAT.md`.
- **New command:** add a `Command` value, parse it in `CommandLine`, enforce
  which options it accepts, then add a `Run<Command>` helper in `Cli` that
  returns an exit code. Extract a helper before growing `Run` further.
- **New tests:** prefer direct `TextCipher` tests for format/crypto behaviour and
  `Cli.Run` tests for orchestration. Process-level tests are not currently
  included; `Cli.Run` covers every branch, and the console entry point is a thin
  wrapper.

## Deliberate non-goals

Streaming/chunked encryption, binary payloads, multiple recipients, public-key
wrapping, key files with passphrase prompts, and a GUI are intentionally out of
scope. The tool is a readable example of an authenticated text format and a
well-behaved CLI, not a general-purpose file encryption product.
