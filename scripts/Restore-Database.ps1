<#
.SYNOPSIS
    Replaces the ForeverNote database with a backup made by Backup-Database.ps1.
.DESCRIPTION
    Stop the app first, and start it again afterwards. The current database is backed up before it is replaced,
    and it is only replaced after the whole backup has been loaded without errors.
.EXAMPLE
    .\scripts\Restore-Database.ps1
    Lists the backups.
.EXAMPLE
    .\scripts\Restore-Database.ps1 forevernote_2026-12-26_220000.dump
#>
param(
    # A file in the backup folder, or a path
    [string]$File,
    # Don't ask for confirmation
    [switch]$Force,
    [string]$Folder = (Join-Path $PSScriptRoot '..\Presentation\ForeverNote.MVC\App_Data\Backups'),
    [ValidatePattern('^[a-z][a-z0-9_]*$')][string]$Database = 'forevernote',
    [string]$Container = 'forevernote-postgres'
)

$ErrorActionPreference = 'Stop'

function Assert-Success([string]$Message) {
    if ($LASTEXITCODE -ne 0) { throw $Message }
}

function Invoke-Sql([string]$Sql, [string]$On = 'postgres') {
    docker exec -e PGOPTIONS=--client-min-messages=warning $Container psql -U forevernote -d $On -v ON_ERROR_STOP=1 -qAtc $Sql
    Assert-Success "The database reported an error. Is Docker running, and the container '$Container' started?"
}

if (-not $File) {
    Write-Host "Backups in ${Folder}:"
    if (Test-Path $Folder) {
        Get-ChildItem $Folder -Filter *.dump | Sort-Object Name -Descending | ForEach-Object { Write-Host "  $($_.Name)" }
    }
    Write-Host 'Run this again with the name of the one to restore.'
    exit 0
}

if (-not (Test-Path $File -PathType Leaf)) { $File = Join-Path $Folder $File }
if (-not (Test-Path $File -PathType Leaf)) { throw "There is no backup $File" }
$File = (Resolve-Path $File).Path

$exists = (Invoke-Sql "select count(*) from pg_database where datname = '$Database'") -eq '1'

if (-not $Force) {
    Write-Host "This replaces everything in the database '$Database' with $File"
    Write-Host 'Stop the app before you continue.'
    if ((Read-Host "Type 'yes' to continue") -ne 'yes') {
        Write-Host 'Nothing was changed.'
        exit 1
    }
}

$newDatabase = "${Database}_restoring"
$oldDatabase = "${Database}_replaced"
$containerFile = "/tmp/$([guid]::NewGuid()).dump"

try {
    docker cp --quiet $File "${Container}:$containerFile"
    Assert-Success 'The backup could not be copied to the container.'

    if ($exists) {
        Write-Host 'Backing up the current database first...'
        # Keeps all backups, so this can't remove the one that is being restored
        & (Join-Path $PSScriptRoot 'Backup-Database.ps1') -Folder $Folder -Keep 0 -Database $Database -Container $Container
    }

    # Load it next to the current database. A copy that is still there is from a restore that failed.
    Invoke-Sql "drop database if exists $newDatabase with (force)"
    Invoke-Sql "create database $newDatabase template template0"
    docker exec $Container pg_restore -U forevernote -d $newDatabase --no-owner --exit-on-error $containerFile
    Assert-Success 'The backup could not be loaded. The current database was not changed.'
    $noteCount = Invoke-Sql 'select count(*) from notes' $newDatabase

    if ($exists) {
        Invoke-Sql "drop database if exists $oldDatabase with (force)"
        Invoke-Sql "alter database $Database allow_connections false"
        try {
            $null = Invoke-Sql "select pg_terminate_backend(pid) from pg_stat_activity where datname = '$Database'"
            # Both or neither
            Invoke-Sql "begin; alter database $Database rename to $oldDatabase; alter database $newDatabase rename to $Database; commit"
        }
        catch {
            Invoke-Sql "alter database $Database allow_connections true"
            throw
        }
        Invoke-Sql "drop database $oldDatabase with (force)"
    }
    else {
        Invoke-Sql "alter database $newDatabase rename to $Database"
    }
}
finally {
    docker exec $Container rm -f $containerFile
    docker exec -e PGOPTIONS=--client-min-messages=warning $Container dropdb -U forevernote --if-exists --force $newDatabase
}

Write-Host "Restored $(Split-Path $File -Leaf) with $noteCount notes, including the ones in the trash. Start the app again now."
exit 0
