#!/usr/bin/env bash
# Translates the pinned Portfolio Performance sources into ../../src/Generated.
# PP_SRC points to name.abuchen.portfolio/src/name/abuchen/portfolio of a checkout.
# Runs on Linux, macOS and in Git Bash on Windows; it needs a JDK of version 21 or later.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
: "${PP_SRC:?set PP_SRC}" "${JAVAPARSER_JAR:?set JAVAPARSER_JAR}"
bin="$(mktemp -d)"
# Java on Windows takes Windows paths, separated by ";".
sep=":"
case "$(uname -s)" in
  MINGW*|MSYS*|CYGWIN*) sep=";"; bin="$(cygpath -m "$bin")"; here="$(cygpath -m "$here")" ;;
esac
python="$(command -v python3 || command -v python)"
javac -cp "$JAVAPARSER_JAR" -d "$bin" "$here/Transpile.java"
out="$here/../../src/Generated"
rm -rf "$out"
files=()
while read -r f; do f="${f%$'\r'}"; [[ -z "$f" || "$f" == \#* ]] || files+=("$PP_SRC/$f"); done < "$here/files.txt"
java -cp "$JAVAPARSER_JAR$sep$bin" Transpile "$out" "$here/known.txt" "${files[@]}"
"$python" -I "$here/messages.py" "$PP_SRC/messages.properties" "$out/Messages.g.cs" "$PP_SRC/money/currencies.properties" "$out/Currencies.g.cs"

# Tests: the PP test classes of the translated extractors, their matchers and their test texts.
: "${PP_TESTS:?set PP_TESTS to name.abuchen.portfolio.tests/src/name/abuchen/portfolio of the checkout}"
tout="$here/../../tests/Generated"
rm -rf "$tout" "$here/../../tests/TestData"
tfiles=()
while read -r f; do f="${f%$'\r'}"; [[ -z "$f" || "$f" == \#* ]] || tfiles+=("$PP_TESTS/$f"); done < "$here/test-files.txt"
java -cp "$JAVAPARSER_JAR$sep$bin" Transpile "$tout" "$here/known.txt" "${tfiles[@]}"
while read -r d; do
  d="${d%$'\r'}"
  [[ -z "$d" || "$d" == \#* ]] && continue
  mkdir -p "$here/../../tests/TestData/$d"
  cp "$PP_TESTS/datatransfer/pdf/$d/"*.txt "$here/../../tests/TestData/$d/"
done < "$here/test-data.txt"
