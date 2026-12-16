<#
.SYNOPSIS
  Builds one mod's release zip, <id>-<version>.zip, and its release notes, <id>-<version>.md, into out/.
.DESCRIPTION
  The zip holds exactly what goes into a LocalExile's Mods/Binaries/<id>/, as LocalExile-Mods'
  .github/scripts/build-release.ps1 lays it out for a project mod with a client half:
  - the server build: <id>.dll with mod.json and settings.json, without .pdb files and without the server's own
    assemblies (GameServer.*), which every mod takes from the Gateway;
  - the client half for LECE: the nativeClient assembly beside mod.json, and the payload folder (nativeClient.payloadDir).
  It holds no .cs file: a release without the built .dll is compiled by LocalExile as a script mod, which this mod is
  not (Smart Atlas 1.4.0 and 1.4.1 were shipped that way and failed to load).
  The server half builds against the LocalExile checkout in -LocalExileRoot, the client half against the LECE checkout
  in -NativeModsRoot (the CI checks out LocalExile v0.7.3-beta and LECE 1.6.11).
  -Tag (<id>-v<version>) fails when the mod's mod.json has another version.
  Run from the repository root: .github/scripts/build-release.ps1 smartatlas -LocalExileRoot ..\LocalExile -NativeModsRoot ..\LECE
#>
param(
    [Parameter(Position = 0)][string]$Id,
    [string]$Tag,
    [Parameter(Mandatory)][string]$LocalExileRoot,
    [Parameter(Mandatory)][string]$NativeModsRoot,
    [string]$OutFolder
)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if (-not $OutFolder) { $OutFolder = Join-Path $root 'out' }
$LocalExileRoot = (Resolve-Path -LiteralPath $LocalExileRoot).Path
$NativeModsRoot = (Resolve-Path -LiteralPath $NativeModsRoot).Path
New-Item -ItemType Directory -Force -Path $OutFolder | Out-Null
$OutFolder = (Resolve-Path -LiteralPath $OutFolder).Path

$tagVersion = $null
if ($Tag) {
    if ($Tag -notmatch '\A([a-z0-9][a-z0-9_.-]*)-v(\d+\.\d+\.\d+)\z') { throw "The tag $Tag is not <id>-v<major>.<minor>.<patch>." }
    if ($Id -and $Id -ne $Matches[1]) { throw "The tag $Tag is not for the mod $Id." }
    $Id = $Matches[1]
    $tagVersion = $Matches[2]
}
if (-not $Id) { throw 'Name the mod: .github/scripts/build-release.ps1 <id>, or -Tag <id>-v<version>.' }

$folder = Join-Path (Join-Path $root 'mods') $Id
if (-not (Test-Path -LiteralPath (Join-Path $folder 'mod.json'))) { throw "There is no mod $Id (mods/$Id/mod.json)." }
$manifest = Get-Content -LiteralPath (Join-Path $folder 'mod.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$version = [string]$manifest.version
if ($manifest.id -ne $Id) { throw "mods/$Id/mod.json says its id is $($manifest.id)." }
if ($tagVersion -and $tagVersion -ne $version) { throw "The tag $Tag does not match mods/$Id/mod.json, which is version $version." }

$name = "$Id-$version"
$stage = Join-Path $OutFolder $name
if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage | Out-Null

# The server half.
$servers = @(Get-ChildItem -LiteralPath (Join-Path $folder 'Server') -Filter '*.csproj' -File)
if ($servers.Count -ne 1) { throw "mods/$Id needs one project in its Server folder." }
$serverAssembly = [string]$manifest.assembly
if (-not $serverAssembly) { throw "mods/$Id/mod.json names no server assembly." }
$output = Join-Path $OutFolder "build/$Id"
if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output -Recurse -Force }
& dotnet build $servers[0].FullName -c Release -nologo -v:minimal "-p:LocalExileRoot=$LocalExileRoot" "-p:ModReleaseOutput=$output/"
if ($LASTEXITCODE -ne 0) { throw "The build of $Id failed." }
Get-ChildItem -LiteralPath $output -File |
    Where-Object { $_.Extension -ne '.pdb' -and $_.Name -notlike 'GameServer.*' } |
    Copy-Item -Destination $stage

# The client half, where Waypoint looks for it: the assembly beside mod.json, the payload folder as it is.
$clientAssembly = [string]$manifest.nativeClient.assembly
if (-not $clientAssembly) { throw "mods/$Id/mod.json names no nativeClient assembly." }
$clients = @(Get-ChildItem -LiteralPath (Join-Path $folder 'Client') -Filter '*.csproj' -File)
if ($clients.Count -ne 1) { throw "mods/$Id needs one project in its Client folder." }
$output = Join-Path $OutFolder "build/$Id.Client"
if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output -Recurse -Force }
& dotnet build $clients[0].FullName -c Release -nologo -v:minimal "-p:NativeModsRoot=$NativeModsRoot" "-p:ModClientOutput=$output/"
if ($LASTEXITCODE -ne 0) { throw "The build of $Id's client half failed." }
Copy-Item -LiteralPath (Join-Path $output $clientAssembly) -Destination $stage
if ($manifest.nativeClient.payloadDir) {
    Copy-Item -LiteralPath (Join-Path $folder $manifest.nativeClient.payloadDir) -Destination $stage -Recurse
}

# What makes it load as a project mod with a client half; never a script mod.
foreach ($required in 'mod.json', $serverAssembly, $clientAssembly) {
    if (-not (Test-Path -LiteralPath (Join-Path $stage $required))) { throw "The package has no $required." }
}
$scripts = @(Get-ChildItem -LiteralPath $stage -Filter '*.cs' -File -Recurse)
if ($scripts.Count) { throw "The package holds scripts ($($scripts.Name -join ', ')): LocalExile would compile them." }

# The zip, written entry by entry so its paths use '/' on every system.
$zip = Join-Path $OutFolder "$name.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in Get-ChildItem -LiteralPath $stage -Recurse -File | Sort-Object FullName) {
        $entry = $file.FullName.Substring($stage.Length + 1).Replace('\', '/')
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entry, [System.IO.Compression.CompressionLevel]::Optimal)
    }
} finally { $archive.Dispose() }

# The release notes: the requirement, this version's changelog section, and what it was built against.
$changelog = Get-Content -LiteralPath (Join-Path $folder 'CHANGELOG.md') -Raw -Encoding UTF8
$section = [regex]::Match($changelog, "(?ms)^## $([regex]::Escape($version))\b[^\n]*\n(.*?)(?=^## |\z)").Groups[1].Value.Trim()
if (-not $section) { throw "mods/$Id/CHANGELOG.md has no section for $version." }
$describe = (& git -C $LocalExileRoot describe --tags --always 2>$null)
$lece = (& git -C $NativeModsRoot describe --tags --always 2>$null)
$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('> [!IMPORTANT]')
$lines.Add('> **Smart Atlas is an add-on for [All The Commands](https://github.com/epitqvistor/AllTheCommands) and does not work without it.**')
$lines.Add('> Install All The Commands 1.3.0 or later first; Smart Atlas adds a tab to its window (F8).')
$lines.Add('')
$lines.Add("## $($manifest.name) $version")
$lines.Add('')
$lines.Add($section)
$lines.Add('')
$lines.Add('## Install')
$lines.Add('')
$lines.Add('1. Waypoint, Mods, Browse: add `epitqvistor/AllTheCommands` and install **All The Commands** (1.3.0 or later).')
$lines.Add('2. Add `epitqvistor/VAALFORGED-SmartAtlas` and install **Smart Atlas**.')
$lines.Add('3. Restart the game, press **F8**, open the **Smart Atlas** tab.')
$lines.Add('')
$lines.Add("Or extract ``$name.zip`` into ``Mods/Binaries/$Id/`` of your LocalExile.")
$lines.Add('')
$lines.Add("Built against LocalExile ``$describe`` and LECE ``$lece``.")
$notes = Join-Path $OutFolder "$name.md"
[System.IO.File]::WriteAllText($notes, (($lines -join "`n") + "`n"), (New-Object System.Text.UTF8Encoding $false))

Write-Host "$zip"
Get-ChildItem -LiteralPath $stage -Recurse -File | ForEach-Object { Write-Host "  $($_.FullName.Substring($stage.Length + 1))" }
