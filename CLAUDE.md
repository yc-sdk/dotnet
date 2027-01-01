# yc-sdk/dotnet — agent and contributor rules

Evergreen Yandex Cloud SDK for .NET (NuGet package `YcSdk`). The master spec is
[docs/spec/2027-01-01-yc-sdk-dotnet-design.md](docs/spec/2027-01-01-yc-sdk-dotnet-design.md) (in Russian), the single
source of requirements. Each subproject (spec §11) gets its own design and plan that reference it. The whole `docs/`
directory is local only (gitignored): the spec in `docs/spec/`, the research in `docs/research/`, the designs and plans
in `docs/superpowers/`. Never copy text from `docs/` into committed files.

## White room (mandatory)

This SDK is a clean-room implementation. You may use ONLY:

- the master spec, the research report and the subproject designs and plans written in this repo;
- the protos in the `cloudapi/` submodule (github.com/yandex-cloud/cloudapi);
- public Yandex Cloud documentation (https://yandex.cloud/docs);
- github.com/yandex-cloud/go-sdk (branch `v2`) as a design reference (architectural principles, not line-by-line
  porting), and its `services/endpoints/dynamic_endpoints.go` as data only, for harvesting the endpoint map;
- our own github.com/yc-sdk/js, github.com/yc-sdk/rust and github.com/yc-sdk/php (`~/oss/yc-sdk/*`): the owner's
  clean-room MIT code, including their endpoint data;
- as a design reference for a .NET SDK (not line-by-line porting): `googleapis/google-cloud-dotnet`,
  `googleapis/gax-dotnet`, `googleapis/gapic-generator-csharp`, `googleapis/google-api-dotnet-client`,
  `Azure/azure-sdk-for-net` and the Azure SDK Guidelines, `aws/aws-sdk-net`;
- source and documentation of dependencies and tools (`grpc/grpc-dotnet`, `protocolbuffers/protobuf`, `grpc/grpc`,
  .NET, NuGet) and specifications (gRPC A6, OpenTelemetry semconv for RPC, JWT RFC 7519/7518, RSASSA-PSS RFC 8017).

FORBIDDEN: the `yandex-cloud/dotnet-sdk` repository, its forks and NuGet packages; any unofficial .NET SDK or .NET
library for the Yandex Cloud API, including YDB clients (they carry their own Yandex Cloud auth); the
`yandex-cloud/nodejs-sdk` repository and its forks; the unofficial PHP and Rust SDKs forbidden in the sibling
repositories. Do not open, search, fetch, install or quote them, not even to "just check". If a task seems to need
them, stop and ask the owner.

Every implementer and reviewer subagent prompt MUST include this section verbatim.

## Commands

- Local toolchain: .NET 10 SDK, 10.0.400 or newer. The official script installs it into the gitignored `.dotnet/`:
  `curl -fsSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 10.0 --install-dir .dotnet --no-path`, then
  `export PATH="$PWD/.dotnet:$PATH"`
- `git submodule update --init`: get `cloudapi/` in an existing clone
- `dotnet run --project tools/Codegen -c Release`: regenerate `src/YcSdk/Generated/` and `tools/Codegen/required.txt` from
  `cloudapi/` (3 seconds, offline; not on Alpine: `protoc` of `Grpc.Tools` needs glibc). CI fails if the committed output
  differs from a fresh one
- `dotnet build -c Release`: build everything; any warning is an error. Use Release everywhere: the library compiles for
  most of a minute, and CI and `tests/aot.sh` use Release too
- `dotnet test -c Release`: the tests; those of the built package are skipped. Only the generator:
  `--filter-namespace YcSdk.Tests.Codegen`
- `bash tests/aot.sh [RID]`: pack `YcSdk`, publish `tests/YcSdk.AotApp` from that package with Native AOT, test the
  package and run the binary. There is no cross-OS compilation: run it on the OS you check. Linux needs `clang` and
  zlib headers; the images `mcr.microsoft.com/dotnet/sdk:10.0-noble-aot` and `10.0-alpine-aot` have them
- `dotnet format whitespace --exclude src/YcSdk/Generated` and `dotnet format style --exclude src/YcSdk/Generated`: fix
  the style; CI runs both with `--verify-no-changes`. The plain `dotnet format` also runs the analyzers and is slow

## Conventions

- One target, `net10.0`; nullable enabled; `TreatWarningsAsErrors` everywhere. `YcSdk` is `IsAotCompatible`. Do not
  enable `VerifyReferenceAotCompatibility`: the dependencies carry no AOT metadata, and IL3058 fails the build for no
  real problem.
- Dependencies of the package are limited by spec §8.1 and checked by `PackageTests`; do not add others. Tests and
  tools are not limited.
- `src/YcSdk/Generated/` and `tools/Codegen/required.txt` are owned by the generator: never edit them; change
  `tools/Codegen`, regenerate, commit both.
- Handwritten files and folders in `src/YcSdk/` must not take the name of a cloudapi folder; the generator checks it.
- The version of `Grpc.Tools` brings `protoc`; `Google.Protobuf` must not be older than that `protoc`.
- Package versions live in `Directory.Packages.props`, the version of `YcSdk` in `Directory.Build.props`.
- A check of SDK behavior goes to `tests/YcSdk.AotApp/Checks.cs`: it runs under JIT in `dotnet test` and in the Native
  AOT binary in `tests/aot.sh`.
- Commit messages follow Conventional Commits. A breaking change of shipped code carries `!`.
- Agents never push tags and never act on nuget.org.

## Review checklist

A change is rejected if it has any of these:

1. A `GrpcChannel` without our own `HttpClient`, or an `HttpClient` with a finite `Timeout`.
2. A channel per call or per client instead of one per address.
3. An assumption that the library leaves streaming calls out of the default retry policy.
4. `MaxAttempts = 1` in a `RetryPolicy`; the right form is a `MethodConfig` without one.
5. A token passed through `CallCredentials`.
6. A new optional parameter on a published method; new settings go to `RequestOptions`.
7. A new member on a published interface.
8. Blocking on async code: `.Result`, `.Wait()`.
9. A wait in core without a `CancellationToken`, or a delay without the `TimeProvider`.
10. A streaming call that is not disposed.
11. `CustomRootTrust` without an explicit `RevocationMode`.
12. Reflection in core: JSON without a source generator, binding of settings, types looked up by name.
13. Tokens, keys, metadata or message bodies in logs or spans.
14. `Grpc.*` types in the public API, other than `StatusCode`.
15. A manual edit of generated code.
16. A list of all message types or clients in shipped code: it defeats trimming.
17. A suppressed IL2xxx or IL3xxx warning without a check that runs in the AOT binary.
18. A token cache keyed by public data, such as the key `id` or `service_account_id`.
19. A shared refresh of a token or of discovery that is tied to one caller's `CancellationToken`.
