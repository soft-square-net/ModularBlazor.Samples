# Seeds Al-Fajr's legal entity (Organization -> Legal entity) with FICTIONAL data (DEVELOPMENT ONLY): names, a made-up
# registration number and address, two domains (one primary), a shared mailbox and the signer found by the Development unit rule.
# Run by seed-extras.ps1, or alone: powershell -File .\seed-legal-entity.ps1
. (Join-Path $PSScriptRoot 'common.ps1')
$Central = $Gateway + 'api/organization/'
$platformAdmin = Token platform
function Org([string] $method, [string] $path, $body = $null) { Send $method ($Central + $path) $body -token $platformAdmin }
$Data = Get-Content (Join-Path $PSScriptRoot 'stories.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$org = @((Org GET 'orgs').Json) | Where-Object key -eq $Data.organization.key
if (-not $org) { throw 'the demo organization was not found' }
$seed = @((Org GET "orgs/$($org.id)/seeds").Json) | Where-Object { $_.tenantId -eq 'alfajr' } | Select-Object -First 1
if (-not $seed) { throw 'the alfajr tenant seed was not found' }
# Orgs made before the legal entity existed: their Unit admin position lacks its two permissions (new orgs get them), so
# the tenant admin (a unit admin of the seed's root unit) could not open the page. Add them.
$position = @((Org GET "orgs/$($org.id)/positions").Json) | Where-Object key -eq 'unit-admin'
if ($position) {
    $perms = @($position.permissions)
    $missing = @('org.legal-entity.manage', 'org.legal-entity.read') | Where-Object { $_ -notin $perms }
    if ($missing) {
        $r = Org PUT "orgs/$($org.id)/positions/$($position.id)" @{ version = $position.version; nameEn = $position.nameEn; nameAr = $position.nameAr; permissions = @($perms + $missing) }
        if ($r.Status -ge 300) { throw "unit-admin position -> $(Show $r 300)" }
        Write-Host '  The Unit admin position got the legal entity permissions.'
    }
}
# The tenant admin opens the page: make them a unit admin of the seed's root unit (the demo's seed names no admins).
$cast = Get-Content (Join-Path $PSScriptRoot 'cast.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$adminName = ($cast | Where-Object key -eq 'alfajr-admin').nameAr
$person = @((Org GET "orgs/$($org.id)/persons").Json) | Where-Object displayName -eq $adminName | Select-Object -First 1
if ($person -and $position) {
    $has = @((Org GET "orgs/$($org.id)/memberships?personId=$($person.id)").Json) | Where-Object { $_.unitId -eq $seed.rootUnitId -and $_.positionId -eq $position.id }
    if (-not $has) {
        $r = Org POST "orgs/$($org.id)/memberships" @{ personId = $person.id; unitId = $seed.rootUnitId; positionId = $position.id; positionKey = 'unit-admin'; primary = $false; from = [DateTimeOffset]::UtcNow.AddDays(-1).ToString('o') }
        if ($r.Status -ge 300) { throw "admin membership -> $(Show $r 300)" }
        Write-Host '  The tenant admin is now a unit admin of the tenant root unit.'
    }
}
$path = "orgs/$($org.id)/seeds/$($seed.id)/legal-entity"
# The responsible person: the head of the local section (its manager), so the form shows a name.
$unit = @((Org GET "orgs/$($org.id)/units").Json) | Where-Object nameAr -eq $Data.units.local.ar | Select-Object -First 1
$cur = (Org GET $path).Json
$body = @{
    legalNameAr = 'شركة الفجر للصحافة والنشر (تجريبية)'; legalNameEn = 'Al-Fajr Press and Publishing (demo)'
    displayNameAr = 'صحيفة الفجر'; displayNameEn = 'Al-Fajr'
    registrationNumber = 'DEMO-CR-0001'; taxId = 'DEMO-TAX-0001'; countryCode = 'EG'; address = '١ شارع الصحافة، القاهرة (عنوان تجريبي)'
    domains = @(@{ domain = 'alfajr.localhost'; isPrimary = $true }, @{ domain = 'www.alfajr.localhost'; isPrimary = $false })
    contactEmail = 'legal@alfajr.example.com'; contactPhone = '+20 2 5555 0100'
    responsibleUnitId = $(if ($unit) { $unit.id } else { $null })
    version = [int]$cur.version
}
$r = Org PUT $path $body
if ($r.Status -ge 300) { throw "legal entity -> $(Show $r 400)" }
Write-Host "  Legal entity v$($r.Json.version); responsible: $($r.Json.responsiblePerson.displayName); signer: $($r.Json.signer.displayName)"
