# Source archive digests correspond to the versions referenced by the two projects.
$ErrorActionPreference = 'Stop'
$dist = Join-Path $PSScriptRoot '../dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null

function Save-SourceArchive([string]$Name, [string]$Uri, [string]$Digest) {
    $path = Join-Path $dist $Name
    Invoke-WebRequest -Uri $Uri -OutFile $path -MaximumRetryCount 2 -RetryIntervalSec 5
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash -ne $Digest) {
        throw "Source checksum mismatch for $Name"
    }
}

Save-SourceArchive 'vlc-3.0.24.tar.xz' 'https://download.videolan.org/videolan/vlc/3.0.24/vlc-3.0.24.tar.xz' 'e7cab503d1d7d5849b89d2cf0e1ee60d0ef6d012407791b644b9cfc0cc225fdf'
Save-SourceArchive 'LibVLCSharp-3.10.2.tar.gz' 'https://codeload.github.com/videolan/libvlcsharp/tar.gz/3082c09ca955131c705fc4767fde03e9c4a14999' 'b9e12cbca8038fc78b468f53da80c0fb24f01963cb3c7205a23abbc7f832b79f'
