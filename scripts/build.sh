#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
# Keep this entry point usable on build hosts that restrict worker-process sockets.
dotnet build ClassroomGuard.sln --configuration Release -m:1 -nr:false -p:UseSharedCompilation=false
dotnet run --no-build --configuration Release --project tests/ClassroomGuard.Tests
dotnet run --no-build --configuration Release --project tests/Migration.Tests
dotnet run --no-build --configuration Release --project tests/Desktop.Tests
