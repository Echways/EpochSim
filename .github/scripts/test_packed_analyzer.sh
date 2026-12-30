#!/usr/bin/env bash
set -euo pipefail

packages=$(realpath "$1")
version=$2
consumer=$(mktemp -d)
trap 'rm -rf "$consumer"' EXIT
cp global.json "$consumer/"
cd "$consumer"
# Avoid resolving a previously published build of the same version.
dependencies=${NUGET_PACKAGES:-$HOME/.nuget/packages}
export NUGET_PACKAGES="$consumer/packages"
cat > Consumer.csproj <<EOF_PROJECT
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="EpochSim" Version="$version" />
  </ItemGroup>
</Project>
EOF_PROJECT
cat > Clock.cs <<'CS'
using EpochSim.Kernel.Determinism;

[Deterministic]
public class Clock
{
    public System.DateTime Read() => System.DateTime.UtcNow;
}
CS
dotnet restore --source "$packages" --source "$dependencies"
cmp "$packages/EpochSim.$version.nupkg" "$NUGET_PACKAGES/epochsim/$version/epochsim.$version.nupkg"
dotnet build --no-restore -warnaserror -p:WarningsNotAsErrors=ESIM001 | tee build.log
grep -F 'warning ESIM001:' build.log
