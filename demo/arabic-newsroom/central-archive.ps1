# The Central Archive of the demo (DEVELOPMENT ONLY): the tenant "archive" and the agreement that connects tenant alfajr
# to it, made through the same APIs the product's screens use. It only adds what is missing, so it is safe to run again.
# The host settings it relies on are in AppHost.cs. Run through demo.ps1. (samples/ArchivingCentral is the long version.)
. (Join-Path $PSScriptRoot 'common.ps1')

$central = $Gateway + 'api/organization/'
$platformAdmin = Token platform
function Org([string] $method, [string] $path, $body = $null) {
    $r = Send $method ($central + $path) $body -token $platformAdmin -AllowFailure
    if ($r.Status -ge 300) { throw "$method organization/$path failed: $(Show $r 900)" }
    $r.Json
}

$data = Get-Content (Join-Path $PSScriptRoot 'stories.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$org = @(Org GET 'orgs') | Where-Object key -eq $data.organization.key
if (-not $org) { throw "The organization $($data.organization.key) is not there: seed the demo first." }
$orgPath = "orgs/$($org.id)"

function Unit($parentId, [string] $type, [string] $nameEn, [string] $nameAr) {
    $unit = @(Org GET "$orgPath/units") | Where-Object { $_.parentId -eq $parentId -and $_.typeKey -eq $type -and $_.nameEn -eq $nameEn } | Select-Object -First 1
    if ($unit) { return $unit }
    Write-Host "  + $type $nameEn"
    Org POST "$orgPath/units" @{ parentId = $parentId; typeKey = $type; nameEn = $nameEn; nameAr = $nameAr }
}
$services = Unit $org.rootUnitId 'sector' 'Central Services' 'الخدمات المركزية'
$archive = Unit $services.id 'department' 'Central Archive' 'الأرشيف المركزي'

# The archive tenant: a seed of this deployment; the platform provisions its database.
$seed = @(Org GET "$orgPath/seeds") | Where-Object tenantId -eq 'archive' | Select-Object -First 1
if (-not $seed) {
    Write-Host '  + tenant archive'
    $seed = Org POST "$orgPath/seeds" @{ rootUnitId = $archive.id; deploymentId = 'arabicdemo2'; tenantId = 'archive'; name = 'الأرشيف المركزي'
        hosts = @('archive.localhost'); databaseServer = 'tenant-data'; databaseName = 'tenant-archive'; adminPersonIds = @() }
}
Wait-Until {
    $s = @(Org GET "$orgPath/seeds") | Where-Object tenantId -eq 'archive' | Select-Object -First 1
    if ($s.status -in 'Rejected', 'Failed') { throw "The archive seed $($s.status): $($s.reason)" }
    $s.status -in 'Provisioned', 'Adjusted' -and $s.reportedVersion -eq $s.version
} 'the archive tenant to be provisioned' 600 | Out-Null

# The agreement: alfajr's unit deposits to and reads from the Central Archive, up to 1 GB.
$publication = @(Org GET "$orgPath/seeds") | Where-Object tenantId -eq 'alfajr' | Select-Object -First 1
$link = @(Org GET "$orgPath/links") | Where-Object { $_.fromUnitId -eq $publication.rootUnitId -and $_.toUnitId -eq $archive.id -and $_.state -in 'Requested', 'Active' } | Select-Object -First 1
$agreement = @{ capabilities = @('archive.deposit', 'archive.read'); settings = @{ defaultVisibility = 'publications'; collectionQuotaBytes = 1073741824 } }
if (-not $link) {
    Write-Host '  + link alfajr -> Central Archive'
    $link = Org POST "$orgPath/links" (@{ fromUnitId = $publication.rootUnitId; toUnitId = $archive.id } + $agreement)
}
if ($link.state -eq 'Requested') { $link = Org POST "$orgPath/links/$($link.id)/accept" $agreement }
if ($link.state -ne 'Active') { throw "The link alfajr -> Central Archive is $($link.state)." }

# In the archive tenant the Archiving service client also makes the collections, imports, restores and purges inside them.
# The module's manifest cannot ask for that (its rights go to every tenant), so it is granted here, in this tenant only.
function Grants([string] $as, [string] $tenant) {
    (Wait-Until { $r = Api GET 'identity/grants?userId=archiving-service' -as $as -tenant $tenant; if ($r.Status -eq 200) { [pscustomobject]@{ List = @($r.Json) } } } "the grants in tenant $tenant" 600).List
}
foreach ($need in @(@{ As = 'archive-admin'; Tenant = 'archive'; Permission = 'storage.archive-write' }, @{ As = 'admin'; Tenant = 'alfajr'; Permission = 'storage.archive-read' })) {
    if (Grants $need.As $need.Tenant | Where-Object permission -eq $need.Permission) { continue }
    $r = Api POST 'identity/grants' @{ userId = 'archiving-service'; permission = $need.Permission; scope = 'tenant' } -as $need.As -tenant $need.Tenant
    if ($r.Status -ge 300) { throw "Granting $($need.Permission) in $($need.Tenant) failed: $(Show $r 900)" }
    Write-Host "  archiving-service + $($need.Permission) (tenant $($need.Tenant))"
}
# Opening Files once makes the tenant's shared root, where the collections go.
Wait-Until { (Api GET 'storage/roots' -as 'archive-admin' -tenant 'archive').Status -eq 200 } "the archive's files" 600 | Out-Null

$status = Api GET 'archiving/connector/status'
Write-Host "  alfajr -> $(Show $status 400)"
if ($status.Status -ge 300) { throw 'alfajr cannot reach its archive connector.' }
$catalog = Wait-Until { $r = Api GET 'archiving/connector/archive/catalog'; if ($r.Status -eq 200) { $r } } 'alfajr to read the central catalogue' 120
Write-Host "  alfajr reads the central catalogue: $($catalog.Status)"
