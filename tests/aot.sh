#!/usr/bin/env bash
# Packs YcSdk, publishes tests/YcSdk.AotApp from that package with Native AOT, then tests the package and the binary.
# Usage: bash tests/aot.sh [RID]. The RID must belong to this OS: there is no cross-OS Native AOT compilation.
set -euo pipefail
cd "$(dirname "$0")/.."

rid=${1:-$(dotnet --info | sed -n 's/^ *RID: *//p' | tr -d '\r')}
out=artifacts/aot
# The version does not change between runs: without this, NuGet would reuse the previous package.
rm -rf "$out/feed" "$out/app" "$out/packages/ycsdk"

dotnet pack src/YcSdk -o "$out/feed"
dotnet publish tests/YcSdk.AotApp -r "$rid" -p:PublishAot=true -p:YcSdkPackage=true -o "$out/app"
YCSDK_ARTIFACTS="$PWD/$out" dotnet test -c Release --project tests/YcSdk.Tests --filter-class YcSdk.Tests.PackageTests
