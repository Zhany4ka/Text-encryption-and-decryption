# Testing

## Prerequisites

- .NET SDK 8.0 (the repository was verified with 8.0.428).
- NuGet access on the first restore, because the test project uses
  `Microsoft.NET.Test.Sdk`, `xunit` and `xunit.runner.visualstudio`.

## Commands

Run the suite from the repository root:

```sh
dotnet test tests/TextCipher.Tests/TextCipher.Tests.csproj
```

or through the solution (builds the CLI project as well):

```sh
dotnet test TextCipher.sln
```

Run a subset:

```sh
dotnet test tests/TextCipher.Tests --filter "FullyQualifiedName~FormatV2Tests"
dotnet test tests/TextCipher.Tests --filter "FullyQualifiedName~Cli"
```

Build only the program:

```sh
dotnet build TextCipher.csproj -o out
```

The project enables nullable analysis and treats warnings as errors; the test
project has `<Nullable>enable</Nullable>` and implicit `Xunit` usings.

## Layout

| File | Focus |
| --- | --- |
| `RoundTripTests.cs` | Text round trips: ASCII, empty, newline styles, punctuation, long input, Base64 output. |
| `UnicodeTests.cs` | Cyrillic, emoji, CJK, combining marks, NUL, RTL, zero-width characters. |
| `PayloadLayoutTests.cs` | Version 2 default header and length, fresh salt/nonce per encryption. |
| `AuthenticationTests.cs` | Wrong passphrase, tampered ciphertext, tag and empty plaintext. |
| `HeaderTamperTests.cs` | Version 2 salt/nonce flips and version-byte rejection. |
| `PayloadValidationTests.cs` | Malformed Base64, too-short, truncated and extended payloads. |
| `UnsupportedVersionTests.cs` | Unknown version bytes. |
| `InputValidationTests.cs` | Unpaired surrogates rejected on encryption; valid surrogate pairs round-trip. |
| `KnownAnswerTests.cs` | Pinned version 1 and version 2 test vectors (deterministic salt/nonce). |
| `Utf8ValidationTests.cs` | Authenticated payloads whose plaintext is not valid UTF-8 are rejected. |
| `PayloadBuilderTests.cs` | Internal builder argument checks and header layout. |
| `LargeInputTests.cs` | Block boundary lengths, 1 MB ASCII, large Cyrillic text. |
| `FormatV2Tests.cs` | Version 2 round trips, iteration count handling, tamper cases, bounds, option validation. |
| `DefaultFormatTests.cs` | Version 2 is the default; legacy v1 messages remain decryptable. |
| `CipherHeaderTests.cs` | Shared header parser boundaries and error paths. |
| `IntegritySweepTests.cs` | Every single-byte flip and every truncation of a version 2 payload is detected. |
| `RandomizedRoundTripTests.cs` | Seeded random messages/passphrases for both formats. |
| `ApiArgumentTests.cs` | Null input, null/empty passphrase, validation ordering, whitespace passphrases. |
| `CommandLineTests.cs` | Parsing of commands, options, duplicates, missing values, help/version. |
| `CliTests.cs` | Help/version, stream round trips, missing password, failure exit codes. |
| `CliFileTests.cs` | `--input`/`--output`, atomic replacement, failure preservation, same-file round trip. |
| `CliPasswordFileTests.cs` | Password file newline handling, precedence, empty/invalid files. |
| `CliPasswordEnvironmentTests.cs` | `TEXT_CIPHER_PASSWORD_FILE` fallback and precedence. |
| `CliFormatOptionTests.cs` | `--format`/`--iterations` in the CLI, v1/v2 autodetection. |
| `CliWrapTests.cs`, `CliWrapWidthTests.cs` | Base64 wrapping and width validation. |
| `CliBomTests.cs` | UTF-8 BOM handling for input and passphrase files. |
| `CliSubcommandHelpTests.cs` | `--help`/`-h` after each command without touching passphrase sources. |
| `InspectCommandTests.cs` | Inspect text/JSON reports, no passphrase access, malformed input. |
| `VerifyCommandTests.cs` | Verify success/failure, no plaintext output, JSON, files, invalid UTF-8. |
| `CliIoErrorTests.cs` | Actionable I/O error messages for read/write/passphrase failures. |

## Conventions

- Tests avoid real secrets and personal data. Passphrases such as
  `test-passphrase`, `file-secret` and `direct-secret` are synthetic; keys are
  zero or deterministic hex bytes; messages are invented.
- Temporary files are created under `Path.GetTempPath()` in per-test
  directories and removed in `Dispose`. No test writes inside the repository.
- Direct `TextCipher` tests exercise cryptography and format rules with
  explicitly pinned iteration counts where possible. Where the default cost is
  under test, the default 600,000 iterations are used; this makes the full
  suite take roughly a minute. Version 2 tests that only need a valid payload
  use 100,000 iterations.
- `Cli.Run` accepts injected streams and an environment lookup, so CLI tests run
  in-process. `InspectCommandTests` passes an environment delegate that throws
  to prove `inspect` never reads passphrase variables.
- To inspect a CLI regression, run the specific class, for example
  `--filter "FullyQualifiedName~CliPasswordFileTests"`.
- Known-answer vectors in `KnownAnswerTests.cs` are mirrored in
  `docs/FORMAT.md`. Changing the format must update both, plus
  `CipherFormat`/`CipherHeader` documentation.
- Usage-text assertions in option test classes act as a drift guard: adding an
  option should add it to `CommandLine.Usage` and to the relevant test.

## What is not covered

- No process-level test launches the compiled executable; console encoding
  setup in `Program.cs` is therefore not exercised by automated tests.
- Platform-specific behaviour of `File.Move(..., overwrite: true)` and console
  encoding is assumed from the .NET contract, not tested on every OS.
- No performance benchmarks or fuzzing harness are included.
