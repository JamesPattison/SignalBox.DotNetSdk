#!/usr/bin/env sh
# Repacks Pattisoft.Signalbox.Evaluation from ../Api and vendors it here. Run after the engine or the snapshot format changes.
set -e
cd "$(dirname "$0")/.."
sh ../Api/scripts/pack-evaluation.sh
cp ../Api/artifacts/Pattisoft.Signalbox.Evaluation.*.nupkg vendor/
# The restore cache keeps the old package under the same version: clear it so the new one is used.
rm -rf "$(dotnet nuget locals global-packages --list | sed 's/^global-packages: //')/pattisoft.signalbox.evaluation"
dotnet restore
