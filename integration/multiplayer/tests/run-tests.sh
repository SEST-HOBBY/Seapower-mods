#!/usr/bin/env bash
# Builds the multiplayer core and runs its tests. Needs only the .NET 8 SDK:
# the core has no game references.
set -euo pipefail
cd "$(dirname "$0")"
dotnet run -c Release --project MNO.Multiplayer.Core.Tests.csproj
