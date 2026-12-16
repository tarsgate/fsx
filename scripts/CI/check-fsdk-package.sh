#!/bin/sh
set -eu

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
unzip -p "$1" lib/netstandard2.0/Fsdk.dll > "$work/Fsdk.dll"
cd "$work"
printf '%s\n' 'module Consumer' 'let success : Fsdk.Either<int, exn> = Fsdk.SuccessfulValue 1' > Consumer.fs
fsharpc --target:library -r:/usr/lib/mono/4.7.1-api/Facades/netstandard.dll -r:Fsdk.dll Consumer.fs
