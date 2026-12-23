param(
    [Parameter(Mandatory = $true)]
    [string] $PackagePath,
    [string] $Configuration = 'Release',
    [string] $ExpectedVersion = '10.0.0',
    [string] $ExpectedSourceRevision = '',
    [switch] $RunConsumer
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$packagePath = (Resolve-Path $PackagePath).Path
$packageName = 'Sharp.OpenGauss.EntityFrameworkCore'
$version = $ExpectedVersion

if ([System.IO.Path]::GetFileName($packagePath) -ne "$packageName.$version.nupkg") {
    throw "Unexpected package file name: $(Split-Path $packagePath -Leaf)"
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::OpenRead($packagePath)
try {
    $entries = @($zip.Entries | ForEach-Object { $_.FullName })
    $required = @(
        'lib/net10.0/OpenGauss.EntityFrameworkCore.dll',
        'README.md',
        "$packageName.nuspec"
    )
    foreach ($entry in $required) {
        if ($entries -notcontains $entry) {
            throw "Missing package entry: $entry. Entries: $($entries -join ', ')"
        }
    }

    $unexpectedTfms = @($entries | Where-Object {
        $_ -match '^lib/(?!net10\.0/)' -or $_ -match '^ref/'
    })
    if ($unexpectedTfms.Count -gt 0) {
        throw "Unexpected target framework assets: $($unexpectedTfms -join ', ')"
    }

    $nuspecEntry = $zip.GetEntry("$packageName.nuspec")
    $reader = [System.IO.StreamReader]::new($nuspecEntry.Open())
    try {
        [xml]$nuspec = $reader.ReadToEnd()
    }
    finally {
        $reader.Dispose()
    }

    $metadata = $nuspec.package.metadata
    if ($metadata.id -ne $packageName) { throw "Unexpected package id: $($metadata.id)" }
    if ($metadata.version -ne $version) { throw "Unexpected package version: $($metadata.version)" }
    if ($ExpectedSourceRevision -and $metadata.repository.commit -ne $ExpectedSourceRevision) {
        throw "Package source revision '$($metadata.repository.commit)' does not match expected '$ExpectedSourceRevision'."
    }

    $dependencies = @{}
    foreach ($group in $nuspec.package.metadata.dependencies.group) {
        foreach ($dependency in $group.dependency) {
            $dependencies[$dependency.id] = $dependency.version
        }
    }

    $expected = @{
        'Microsoft.EntityFrameworkCore' = '[10.0.0, 11.0.0)'
        'Microsoft.EntityFrameworkCore.Relational' = '[10.0.0, 11.0.0)'
        'OpenGaussConnector' = '[0.2.2]'
        'OpenGaussConnector.NodaTime' = '[0.2.2]'
    }
    foreach ($id in $expected.Keys) {
        if (-not $dependencies.ContainsKey($id)) { throw "Missing dependency: $id" }
        if ($dependencies[$id] -ne $expected[$id]) {
            throw "Dependency $id has version '$($dependencies[$id])', expected '$($expected[$id])'."
        }
    }

    if ($dependencies.ContainsKey('Microsoft.EntityFrameworkCore.Design')) {
        throw 'Design package must not be a runtime dependency of the packed provider.'
    }

    Write-Output "PACKAGE_SHAPE_OK id=$packageName version=$version assets=lib/net10.0"
}
finally {
    $zip.Dispose()
}

if ($RunConsumer) {
    $feed = Join-Path $repoRoot 'artifacts/package-feed'
    $work = Join-Path $repoRoot 'artifacts/package-consumer'
    $packages = Join-Path $work 'packages'
    $app = Join-Path $work 'app'
    if (Test-Path $work) { Remove-Item -Recurse -Force $work }
    New-Item -ItemType Directory -Force -Path $feed, $packages, $app | Out-Null
    Copy-Item -Force $packagePath (Join-Path $feed (Split-Path $packagePath -Leaf))
    Copy-Item -Force (Join-Path $PSScriptRoot 'OpenGauss.EntityFrameworkCore.PackageConsumer.csproj') $app
    Copy-Item -Force (Join-Path $PSScriptRoot 'Program.cs') $app
    Rename-Item (Join-Path $app 'OpenGauss.EntityFrameworkCore.PackageConsumer.csproj') 'PackageConsumer.csproj'

    $nugetConfig = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$feed" />
    <add key="nuget" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <config>
    <add key="globalPackagesFolder" value="$packages" />
  </config>
</configuration>
"@
    Set-Content -Path (Join-Path $app 'NuGet.config') -Value $nugetConfig -Encoding utf8
    Push-Location $app
    try {
        & dotnet restore PackageConsumer.csproj --configfile NuGet.config --force --no-cache "-p:OpenGaussProviderVersion=$version"
        if ($LASTEXITCODE -ne 0) { throw "Isolated consumer restore failed with exit code $LASTEXITCODE." }
        $assets = Get-Content (Join-Path $app 'obj/project.assets.json') -Raw | ConvertFrom-Json
        $libraries = @($assets.libraries.PSObject.Properties.Name)
        if (-not ($libraries -match ('^Sharp\.OpenGauss\.EntityFrameworkCore/' + [regex]::Escape($version)))) {
            throw 'Isolated consumer did not resolve the packed provider from the feed.'
        }
        if ($libraries -match 'OpenGauss\.EntityFrameworkCore\.UnitTests|OceanBase') {
            throw 'Isolated consumer leaked a non-package project dependency.'
        }
        $previousMode = $env:OPENGAUSS_TEST_COMPAT_MODE
        $modeOutput = @()
        try {
            foreach ($mode in @('PG', 'A', 'B', 'C', 'D')) {
                $env:OPENGAUSS_TEST_COMPAT_MODE = $mode
                $output = @(& dotnet run --project PackageConsumer.csproj -c $Configuration --no-restore "-p:OpenGaussProviderVersion=$version")
                if ($LASTEXITCODE -ne 0) {
                    throw "Isolated consumer run failed for mode $mode with exit code $LASTEXITCODE."
                }
                if (-not (($output -join "`n") -match "PACKAGE_CONSUMER_OK mode=$mode ")) {
                    throw "Isolated consumer did not report PACKAGE_CONSUMER_OK for mode $mode."
                }
                $output | ForEach-Object { Write-Output $_ }
                $modeOutput += $output
            }
        }
        finally {
            if ($null -eq $previousMode) {
                Remove-Item Env:OPENGAUSS_TEST_COMPAT_MODE -ErrorAction SilentlyContinue
            }
            else {
                $env:OPENGAUSS_TEST_COMPAT_MODE = $previousMode
            }
        }
        $evidence = Join-Path $repoRoot 'artifacts/evidence'
        New-Item -ItemType Directory -Force -Path $evidence | Out-Null
        Set-Content -Path (Join-Path $evidence 'package-consumer-modes.log') -Value $modeOutput -Encoding utf8
    }
    finally {
        Pop-Location
    }
}
