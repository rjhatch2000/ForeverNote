<#
.SYNOPSIS
    Puts the browser plugin in a ZIP file, for Firefox.
.DESCRIPTION
    Firefox Developer Edition can install the file, and Mozilla can sign it for the normal Firefox. See the README.
    Build the solution first: that downloads the library of the plugin.
.EXAMPLE
    .\scripts\Pack-Plugin.ps1
#>
param(
    [string]$Folder = (Join-Path $PSScriptRoot '..\Presentation\ForeverNote.BrowserPlugin\bin')
)

$ErrorActionPreference = 'Stop'

$plugin = (Resolve-Path (Join-Path $PSScriptRoot '..\Presentation\ForeverNote.BrowserPlugin\plugin')).Path
if (-not (Test-Path (Join-Path $plugin 'lib\readability\Readability.js'))) {
    throw 'The library of the plugin is missing. Build the solution first: dotnet build'
}

$version = (Get-Content (Join-Path $plugin 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json).version
$null = New-Item -ItemType Directory -Force $Folder
$file = Join-Path (Resolve-Path $Folder).Path "forevernote-plugin-$version.zip"
if (Test-Path $file) { Remove-Item $file }

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::Open($file, 'Create')
try {
    foreach ($item in Get-ChildItem $plugin -Recurse -File) {
        # Not Compress-Archive: in Windows PowerShell that writes paths with \, which Firefox doesn't understand
        $name = $item.FullName.Substring($plugin.Length + 1).Replace('\', '/')
        $null = [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $item.FullName, $name)
    }
}
finally {
    $zip.Dispose()
}

Write-Host "Made $file"
