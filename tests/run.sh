#!/bin/sh
# Unity-free unit tests. Needs mono-mcs + mono-runtime. Usage: ./tests/run.sh
set -e
cd "$(dirname "$0")/.."
mkdir -p build
mcs -langversion:latest -out:build/tests.exe tests/*.cs src/RavenfieldController/LoadoutRules.cs
mono build/tests.exe
