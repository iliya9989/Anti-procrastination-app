#!/usr/bin/env bash
# Runs dotnet from the project's own tools folder: ./dev.sh build | test | run ...
cd "$(dirname "$0")" || exit 1
export DOTNET_ROOT="$PWD/.tools/dotnet" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_HOME="$PWD/.tools/home" DOTNET_MULTILEVEL_LOOKUP=0
mkdir -p .tools/home
exec "$DOTNET_ROOT/dotnet.exe" "$@"
