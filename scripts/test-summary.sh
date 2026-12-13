#!/usr/bin/env bash
# Runs the full `dotnet test` (any arguments are passed on) and prints only what decides the
# result: build errors, one Passed!/Failed! line per test project and the name of each failed test.
# Exits with the exit code of dotnet test. The full suite takes about 5 minutes.
dotnet test --nologo "$@" 2>&1 | grep -E '^(Passed|Failed)!|^  Failed |: error ' | awk '!seen[$0]++'
status=${PIPESTATUS[0]}
if [ "$status" -ne 0 ]; then
  echo "dotnet test exited with $status"
fi
exit "$status"
