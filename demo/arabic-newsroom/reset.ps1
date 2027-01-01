# Empties the demo so that the next "demo.ps1 start" builds it again from data\demo-data.xlsx (DEVELOPMENT ONLY).
# Unlike "demo.ps1 reset" it keeps: the storage accounts (AWS S3 and others, with their placement), .data\secrets.json
# (passwords), .data\exchange-hosts.txt, the backups, and a full copy of the old database volume.
#   reset.ps1 -Force              stop the demo, keep the storage accounts, copy the database volume, delete the data
#   reset.ps1 -RestoreStorage     (run by import.ps1) put the kept storage accounts back into the new database
param([switch] $Force, [switch] $RestoreStorage)
$ErrorActionPreference = 'Stop'
$data = Join-Path $PSScriptRoot '.data'
$keep = Join-Path $data 'keep'
$sql = Join-Path $keep 'storage.sql'
$tables = 'connection_settings', 'placement_settings'

function Get-Database { $c = docker ps --format '{{.Names}}' | Where-Object { $_ -like 'tenant-data-*' } | Select-Object -First 1; if (-not $c) { throw 'The demo database is not running: demo.ps1 start' }; $c }
# psql inside the database container; the script goes through a file, so that quoting and encoding stay intact.
function Invoke-Sql([string] $container, [string] $database, [string] $file) {
    docker cp $file "${container}:/tmp/demo.sql" | Out-Null
    $out = docker exec $container sh -c "PGPASSWORD=`$POSTGRES_PASSWORD psql -U postgres -d $database -v ON_ERROR_STOP=1 -At -f /tmp/demo.sql"
    if ($LASTEXITCODE) { throw 'psql failed.' }
    $out
}

if ($RestoreStorage) {
    $container = Get-Database
    $probe = Join-Path $keep 'probe.sql'
    Set-Content $probe 'select count(*) from storage.connection_settings where "Provider" = ''AwsS3'';' -Encoding Ascii
    $deadline = (Get-Date).AddMinutes(5)
    while ($true) {
        try { $count = [int](Invoke-Sql $container 'tenant-alfajr' $probe); break }
        catch { if ((Get-Date) -gt $deadline) { throw }; Start-Sleep -Seconds 5 }
    }
    if ($count -eq 0) {
        Invoke-Sql $container 'tenant-alfajr' $sql | Out-Null
        Write-Host 'storage accounts and placement restored'
    }
    else { Write-Host 'the storage account is already there' }
    return
}

if (-not $Force) { throw 'This deletes the demo data. Run: reset.ps1 -Force' }
$container = Get-Database
New-Item -ItemType Directory -Force $keep | Out-Null
$rows = docker exec $container sh -c "PGPASSWORD=`$POSTGRES_PASSWORD pg_dump -U postgres -d tenant-alfajr --data-only --column-inserts --on-conflict-do-nothing $(($tables | ForEach-Object { "-t storage.$_" }) -join ' ') > /tmp/keep.sql"
if ($LASTEXITCODE) { throw 'Keeping the storage accounts failed: nothing was deleted.' }
docker cp "${container}:/tmp/keep.sql" $sql | Out-Null
if (-not (Select-String -Path $sql -Pattern 'AwsS3' -Quiet)) { throw "No AWS S3 account in $sql : nothing was deleted." }

& (Join-Path $PSScriptRoot 'demo.ps1') stop
$stamp = Get-Date -Format 'yyyyMMdd-HHmm'
foreach ($volume in 'arabicdemo2-data', 'arabicdemo2-opensearch') {
    if (@(docker volume ls --format '{{.Name}}') -notcontains $volume) { continue }
    if ($volume -eq 'arabicdemo2-data') {
        $copy = "$volume-before-$stamp"
        docker volume create $copy | Out-Null
        docker run --rm -v "${volume}:/from:ro" -v "${copy}:/to" postgres:18.3 sh -c 'cp -a /from/. /to/'
        if ($LASTEXITCODE) { throw 'Copying the database volume failed: nothing was deleted.' }
        Write-Host "database copied to the volume $copy"
    }
    docker volume rm $volume | Out-Null
}
foreach ($path in (Join-Path $PSScriptRoot 'state.json'), (Join-Path $data 'setup-started'), (Join-Path $data 'catalog'), (Join-Path $data 'client-modules'), (Join-Path $data 'blobs')) {
    if (Test-Path $path) { Move-Item $path (Join-Path $keep "$(Split-Path $path -Leaf)-$stamp") }
}
Write-Host 'The demo is empty. demo.ps1 start builds it from data\demo-data.xlsx.'
