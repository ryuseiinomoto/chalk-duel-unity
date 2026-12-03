#!/usr/bin/env bash
# Unity を使わずに、ルール（Core）のテストだけを動かす。.NET SDK 8 以上がいる（dotnet）。
# Core と Tests は素の C# なので、そのままコンパイルして NUnit で動かせる。
# Unity の画面・入力（Game）のコードは確かめられない。そちらは tools/unity-check.sh。
# 使い方: tools/core-test.sh
set -eu
P="$(cd "$(dirname "$0")/.." && pwd)"
W="${TMPDIR:-/tmp}/chalkduel-core-test"
mkdir -p "$W"
cat > "$W/coretest.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <LangVersion>9.0</LangVersion>
    <Nullable>disable</Nullable>
    <IsPackable>false</IsPackable>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="$P/Assets/ChalkDuel/Core/**/*.cs" />
    <Compile Include="$P/Assets/ChalkDuel/Tests/**/*.cs" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.8.0" />
    <PackageReference Include="NUnit" Version="3.14.0" />
    <PackageReference Include="NUnit3TestAdapter" Version="4.5.0" />
  </ItemGroup>
</Project>
XML
dotnet test "$W/coretest.csproj" --nologo
