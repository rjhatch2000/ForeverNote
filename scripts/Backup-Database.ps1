<#
.SYNOPSIS
    Saves the whole ForeverNote database (notes, images, users) to a dated file.
.DESCRIPTION
    The files go to App_Data\Backups of the MVC app, which the website never serves. The newest 30 are kept.
.EXAMPLE
    .\scripts\Backup-Database.ps1
#>
param(
    [string]$Folder = (Join-Path $PSScriptRoot '..\Presentation\ForeverNote.MVC\App_Data\Backups'),
    # How many backups to keep; 0 keeps all of them
    [ValidateRange(0, [int]::MaxValue)][int]$Keep = 30,
    [ValidatePattern('^[a-z][a-z0-9_]*$')][string]$Database = 'forevernote',
    [string]$Container = 'forevernote-postgres'
)

$ErrorActionPreference = 'Stop'

function Assert-Success([string]$Message) {
    if ($LASTEXITCODE -ne 0) { throw $Message }
}

$null = New-Item -ItemType Directory -Force $Folder
$Folder = (Resolve-Path $Folder).Path
$name = '{0}_{1:yyyy-MM-dd_HHmmss}.dump' -f $Database, (Get-Date)
$file = Join-Path $Folder $name
$partialFile = "$file.partial"
$containerFile = "/tmp/$([guid]::NewGuid()).dump"

try {
    # The file is made inside the container and then copied: PowerShell can damage binary output of programs
    docker exec $Container pg_dump -U forevernote -d $Database --format=custom --file=$containerFile
    Assert-Success "The backup failed. Is Docker running, and the container '$Container' started?"

    # Reads all of the data in the file, so a damaged backup is noticed now and not when it is needed
    docker exec $Container pg_restore --file=/dev/null $containerFile
    Assert-Success 'The backup failed: the file could not be read back.'

    docker cp --quiet "${Container}:$containerFile" $partialFile
    Assert-Success "The backup could not be copied to $Folder."
    Move-Item $partialFile $file
}
finally {
    if (Test-Path $partialFile) { Remove-Item $partialFile }
    docker exec $Container rm -f $containerFile
}

Write-Host ('Saved {0} ({1:N0} KB)' -f $file, ((Get-Item $file).Length / 1KB))

if ($Keep -gt 0) {
    # Only files that this script made for this database
    Get-ChildItem $Folder -File |
        Where-Object { $_.Name -match "^${Database}_\d{4}-\d{2}-\d{2}_\d{6}\.dump$" } |
        Sort-Object Name -Descending |
        Select-Object -Skip $Keep |
        ForEach-Object {
            Remove-Item $_.FullName
            Write-Host "Removed old backup $($_.Name)"
        }
}

exit 0
