#!/usr/bin/env bash
# Builds the release files into artifacts/. Used by GitHub Actions; also works on Linux and macOS.
set -euo pipefail
cd "$(dirname "$0")"
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)
rm -rf artifacts && mkdir artifacts

publish() { # <runtime> <file suffix> <further options>
  local runtime=$1 suffix=$2 temp
  shift 2
  temp=$(mktemp -d)
  dotnet publish src/ClipVanish -c Release -r "$runtime" -p:PublishSingleFile=true -p:ReleaseVariant="$suffix" -o "$temp" "$@"
  # The update looks for this name, see src/ClipVanish.Core/Release.cs.
  mv "$temp/ClipVanish.exe" "artifacts/ClipVanish-$version-$suffix.exe"
  rm -rf "$temp"
}

full=(--self-contained -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true)
publish win-x64 x64 "${full[@]}"
publish win-arm64 arm64 "${full[@]}"
publish win-x64 x64-small --no-self-contained
(cd artifacts && sha256sum ./*.exe | sed 's:\./::' > SHA256SUMS.txt && cat SHA256SUMS.txt)
