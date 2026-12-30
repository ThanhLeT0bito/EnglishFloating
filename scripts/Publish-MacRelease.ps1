#requires -Version 7.4
[CmdletBinding()]
param(
    [ValidateSet('osx-arm64', 'osx-x64')]
    [string[]]$RuntimeIdentifiers = @('osx-arm64', 'osx-x64'),
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version = '0.1.0',
    [string]$OutputRoot = (Join-Path (Split-Path $PSScriptRoot -Parent) 'release-macos')
)

$ErrorActionPreference = 'Stop'
$sdkVersionText = & dotnet --version
if ($LASTEXITCODE -ne 0 -or ([version]($sdkVersionText -split '-')[0]).Major -lt 10) {
    throw 'Use .NET SDK 10 or newer to publish macOS app hosts with cross-platform ad-hoc signing.'
}
$projectPath = Join-Path (Split-Path $PSScriptRoot -Parent) 'src/PteFloatingSentence.Mac/PteFloatingSentence.Mac.csproj'
$buildId = (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0, 6)
$buildRoot = Join-Path ([System.IO.Path]::GetFullPath($OutputRoot)) $buildId
[System.IO.Directory]::CreateDirectory($buildRoot) | Out-Null

function Write-AppArchive([string]$BundlePath, [string]$ArchivePath) {
    $bundleParent = Split-Path $BundlePath -Parent
    $output = [System.IO.File]::Create($ArchivePath)
    $gzip = [System.IO.Compression.GZipStream]::new($output, [System.IO.Compression.CompressionLevel]::Optimal)
    $tar = [System.Formats.Tar.TarWriter]::new($gzip, $false)
    try {
        $items = @((Get-Item -LiteralPath $BundlePath)) + @(Get-ChildItem -LiteralPath $BundlePath -Recurse | Sort-Object FullName)
        foreach ($item in $items) {
            $relative = [System.IO.Path]::GetRelativePath($bundleParent, $item.FullName).Replace('\', '/')
            $entryType = if ($item.PSIsContainer) { [System.Formats.Tar.TarEntryType]::Directory } else { [System.Formats.Tar.TarEntryType]::RegularFile }
            $entry = [System.Formats.Tar.PaxTarEntry]::new($entryType, $relative)
            $executable = $item.PSIsContainer -or $item.Name -eq 'EnglishFloating' -or $item.Extension -eq '.dylib'
            $entry.Mode = [System.IO.UnixFileMode]$(if ($executable) { 493 } else { 420 })
            $entry.ModificationTime = [DateTimeOffset]$item.LastWriteTimeUtc
            $source = $null
            try {
                if (-not $item.PSIsContainer) {
                    $source = [System.IO.File]::OpenRead($item.FullName)
                    $entry.DataStream = $source
                }
                $tar.WriteEntry($entry)
            }
            finally { if ($null -ne $source) { $source.Dispose() } }
        }
    }
    finally { $tar.Dispose(); $gzip.Dispose(); $output.Dispose() }
}

foreach ($runtime in $RuntimeIdentifiers | Select-Object -Unique) {
    $bundle = Join-Path $buildRoot "$runtime/EnglishFloating.app"
    $contents = Join-Path $bundle 'Contents'
    $macOs = Join-Path $contents 'MacOS'
    [System.IO.Directory]::CreateDirectory($macOs) | Out-Null
    [System.IO.Directory]::CreateDirectory((Join-Path $contents 'Resources')) | Out-Null

    & dotnet publish $projectPath --configuration Release --runtime $runtime --self-contained true --output $macOs `
        -p:UseAppHost=true -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false "-p:Version=$Version"
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for $runtime (exit $LASTEXITCODE)." }
    # Whisper.net ships its native libraries for every OS.
    Get-ChildItem -LiteralPath (Join-Path $macOs 'runtimes') -Directory |
        Where-Object Name -ne $runtime.Replace('osx', 'macos') | Remove-Item -Recurse
    if (-not (Test-Path -Path (Join-Path $macOs 'runtimes/*/libwhisper.dylib'))) { throw "Missing speech recognition library for $runtime." }
    $executable = Join-Path $macOs 'EnglishFloating'
    if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) { throw "Missing app host for $runtime." }
    if (-not (Test-Path -LiteralPath (Join-Path $macOs 'EnglishFloating.dll') -PathType Leaf)) { throw "Missing managed application for $runtime." }

    # Check the actual host, not only the SDK version: Apple Silicon requires a signature.
    $hostBytes = [System.IO.File]::ReadAllBytes($executable)
    $expectedCpu = if ($runtime -eq 'osx-arm64') { 16777228 } else { 16777223 }
    if ($hostBytes.Length -lt 32 -or [BitConverter]::ToUInt32($hostBytes, 0) -ne 4277009103 -or
        [BitConverter]::ToUInt32($hostBytes, 4) -ne $expectedCpu) {
        throw "The app host is not a valid 64-bit Mach-O executable for $runtime."
    }
    $commandCount = [BitConverter]::ToUInt32($hostBytes, 16)
    $commandOffset = 32
    $signedHost = $false
    for ($index = 0; $index -lt $commandCount; $index++) {
        if ($commandOffset + 8 -gt $hostBytes.Length) { throw 'Invalid Mach-O load command.' }
        $command = [BitConverter]::ToUInt32($hostBytes, $commandOffset)
        $commandSize = [BitConverter]::ToUInt32($hostBytes, $commandOffset + 4)
        if ($commandSize -lt 8 -or $commandOffset + $commandSize -gt $hostBytes.Length) { throw 'Invalid Mach-O load command size.' }
        if ($command -eq 29 -and $commandSize -ge 16) {
            $signatureOffset = [BitConverter]::ToUInt32($hostBytes, $commandOffset + 8)
            $signatureSize = [BitConverter]::ToUInt32($hostBytes, $commandOffset + 12)
            $signedHost = $signatureSize -gt 0 -and $signatureOffset + $signatureSize -le $hostBytes.Length
        }
        $commandOffset += $commandSize
    }
    if (-not $signedHost) { throw "Missing app-host code signature for $runtime. Use an SDK that supports macOS cross-platform signing." }

    $plist = @"
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleExecutable</key><string>EnglishFloating</string>
<key>CFBundleName</key><string>EnglishFloating</string>
<key>CFBundleDisplayName</key><string>EnglishFloating</string>
<key>CFBundleIdentifier</key><string>dev.englishfloating.desktop</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleInfoDictionaryVersion</key><string>6.0</string>
<key>CFBundleVersion</key><string>$Version</string>
<key>CFBundleShortVersionString</key><string>$Version</string>
<key>LSMinimumSystemVersion</key><string>14.0</string>
<key>NSHighResolutionCapable</key><true/>
<key>NSMicrophoneUsageDescription</key><string>Records your voice for Retell Lecture, Conversation and Live Transcript.</string>
<key>NSAudioCaptureUsageDescription</key><string>Captions the sound of other apps while Live Transcript is recording.</string>
</dict></plist>
"@
    [System.IO.File]::WriteAllText((Join-Path $contents 'Info.plist'), $plist, [System.Text.UTF8Encoding]::new($false))
    if (-not $IsWindows) {
        [System.IO.File]::SetUnixFileMode($executable, [System.IO.UnixFileMode]493)
    }
    $archive = Join-Path $buildRoot "EnglishFloating-$runtime.tar.gz"
    Write-AppArchive -BundlePath $bundle -ArchivePath $archive
    Write-Host "Created $archive"
}
Write-Host "Build output: $buildRoot"
