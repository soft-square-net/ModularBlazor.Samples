<#
.SYNOPSIS
  Sets up the central archive playground (dotnet run --project playground): the org, the three tenants, the tenant links,
  the cross-tenant wiring checks and the archive's MinIO bucket.

.DESCRIPTION
  Against the running playground (client http://localhost:6070, gateway http://localhost:6080, identity http://localhost:6090),
  signed in as the dev accounts, it:

    1. creates (or finds) the org "central-news": the sector "Central Services" with the department "Central Archive" (owns
       the tenant "archive"), and one sector for each publication (owns "daily", "weekly");
    2. creates the three tenant seeds for deployment "central" and waits for the host to provision them;
    3. requests a tenant link from each publication to the archive (archive.deposit, archive.read) and accepts it
       (default visibility "publications", a 50 MB collection quota for "daily", none for "weekly");
    4. gives the Archiving service client the Storage rights it needs in the archive tenant (storage.lifecycle comes from the module; the narrow storage.archive-write is granted here, in this tenant only, for the collections, imports, restores and purging; an older run's storage.admin is taken away) and opens the tenant's Files once and, in each publication, checks the narrow right storage.archive-read (one file by id) that the rules' deposits need;
    5. connects the archive tenant to the playground's MinIO the way the bucket wizard does: tests the connection,
       creates the bucket "archive-central", tests it with the bucket, and attaches it as the Hot placement.

  Every step is idempotent. Windows PowerShell 5.1 or PowerShell 7. Exits with 1 when a check fails.

  DEVELOPMENT ONLY: it signs in with the playground's dev accounts and uses its MinIO credentials (AppHost.cs, README.md).
#>
param(
    [string] $Identity = 'http://localhost:6090/',
    [string] $Gateway = 'http://localhost:6080/',
    [string] $ClientOrigin = 'http://localhost:6070',
    [string] $MinioEndpoint = 'http://localhost:6900',
    [string] $PlatformRoot = (Join-Path $PSScriptRoot '..\..\..\Platform'),
    [string] $AdminEmail = 'admin@modular.local',
    [string] $ArchiveAdminEmail = 'archive-admin@modular.local',
    [string] $ArchiveAdminPassword = 'Dev-Archive-Admin-2026!',
    [int] $TimeoutSeconds = 240
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
Add-Type -AssemblyName System.Web
$script:failed = 0
$Central = $Gateway + 'api/organization/'

function Step([string] $text) { Write-Host "`n== $text" -ForegroundColor Cyan }
function Ok([string] $text) { Write-Host "   ok   $text" -ForegroundColor Green }
function Fail([string] $text) { Write-Host "   FAIL $text" -ForegroundColor Red; $script:failed++ }
function Check([bool] $condition, [string] $text) { if ($condition) { Ok $text } else { Fail $text } }

# ------------------------------------------------------------------ HTTP

# One client per identity session (its cookies); redirects are followed by hand.
function New-Client {
    $handler = New-Object System.Net.Http.HttpClientHandler
    $handler.AllowAutoRedirect = $false
    $handler.CookieContainer = New-Object System.Net.CookieContainer
    $script:http = New-Object System.Net.Http.HttpClient($handler)
    $script:http.Timeout = [TimeSpan]::FromSeconds(30)
}
New-Client

function Send([string] $method, [string] $url, $body = $null, [string] $token = $null, [string] $tenant = $null, [switch] $Form, [switch] $AllowFailure) {
    $request = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::new($method), $url)
    if ($token) { $request.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue('Bearer', $token) }
    if ($tenant) { $request.Headers.Add('X-Tenant', $tenant) }
    if ($null -ne $body) {
        if ($Form) {
            $pairs = New-Object 'System.Collections.Generic.List[System.Collections.Generic.KeyValuePair[string,string]]'
            foreach ($k in $body.Keys) { $pairs.Add((New-Object 'System.Collections.Generic.KeyValuePair[string,string]'($k, [string]$body[$k]))) }
            $request.Content = New-Object System.Net.Http.FormUrlEncodedContent(,$pairs)
        } else {
            $json = $body | ConvertTo-Json -Depth 10 -Compress
            $request.Content = New-Object System.Net.Http.StringContent($json, [System.Text.Encoding]::UTF8, 'application/json')
        }
    }
    $response = $script:http.SendAsync($request).GetAwaiter().GetResult()
    $text = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    $result = [pscustomobject]@{ Status = [int]$response.StatusCode; Location = $response.Headers.Location; Text = $text; Json = $null }
    if ($text -and $response.Content.Headers.ContentType -and $response.Content.Headers.ContentType.MediaType -like '*json*') {
        $result.Json = $text | ConvertFrom-Json
    }
    if (-not $AllowFailure -and $result.Status -ge 400) { throw "$method $url -> $($result.Status): $text" }
    return $result
}

function Absolute([string] $base, $location) {
    if ($location.IsAbsoluteUri) { return $location.AbsoluteUri }
    return (New-Object Uri((New-Object Uri($base)), $location.OriginalString)).AbsoluteUri
}

# ------------------------------------------------------------------ sign-in (authorization code + PKCE, like the Blazor client)

function Get-UserToken([string] $email, [string] $password, [string] $tenant) {
    New-Client   # a fresh identity session per account
    $redirect = "$ClientOrigin/authentication/login-callback"
    $bytes = New-Object byte[] 32; [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $verifier = [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
    $hash = [System.Security.Cryptography.SHA256]::Create().ComputeHash([System.Text.Encoding]::ASCII.GetBytes($verifier))
    $challenge = [Convert]::ToBase64String($hash).TrimEnd('=').Replace('+', '-').Replace('/', '_')
    $query = "client_id=blazor-client&response_type=code&scope=" + [Uri]::EscapeDataString('openid profile email api') +
        "&redirect_uri=" + [Uri]::EscapeDataString($redirect) + "&code_challenge=$challenge&code_challenge_method=S256&state=demo"
    if ($tenant) { $query += "&tenant=$tenant" }
    $url = $Identity + "connect/authorize?$query"
    $code = $null
    for ($i = 0; $i -lt 10 -and -not $code; $i++) {
        $r = Send GET $url -AllowFailure
        if ($r.Status -ge 300 -and $r.Status -lt 400) {
            $next = Absolute $url $r.Location
            if ($next.StartsWith($redirect)) {
                $code = [System.Web.HttpUtility]::ParseQueryString((New-Object Uri($next)).Query)['code']
                if (-not $code) { throw "Sign-in of $email refused: $next" }
                break
            }
            $url = $next; continue
        }
        if ($r.Status -eq 200 -and $r.Text -match 'name="Password"') {
            # The login page: post the form with its antiforgery token and return URL.
            $antiforgery = [regex]::Match($r.Text, 'name="__RequestVerificationToken" type="hidden" value="([^"]+)"').Groups[1].Value
            $returnUrl = [System.Web.HttpUtility]::HtmlDecode([regex]::Match($r.Text, 'name="ReturnUrl" value="([^"]*)"').Groups[1].Value)
            $r = Send POST $url @{ Email = $email; Password = $password; ReturnUrl = $returnUrl; __RequestVerificationToken = $antiforgery } -Form -AllowFailure
            if ($r.Status -lt 300 -or $r.Status -ge 400) { throw "Sign-in of $email failed ($($r.Status))." }
            $url = Absolute $url $r.Location; continue
        }
        throw "Unexpected answer while signing in $email ($($r.Status)) at $url"
    }
    if (-not $code) { throw "No authorization code for $email." }
    $token = Send POST ($Identity + 'connect/token') @{
        grant_type = 'authorization_code'; client_id = 'blazor-client'; code = $code; redirect_uri = $redirect; code_verifier = $verifier
    } -Form
    return $token.Json.access_token
}

function Get-Claims([string] $jwt) {
    $payload = $jwt.Split('.')[1].Replace('-', '+').Replace('_', '/')
    switch ($payload.Length % 4) { 2 { $payload += '==' } 3 { $payload += '=' } }
    return [System.Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($payload)) | ConvertFrom-Json
}

function Wait-Until([scriptblock] $probe, [string] $what) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds); $started = Get-Date
    while ((Get-Date) -lt $deadline) {
        $value = & $probe
        if ($value) { return [pscustomobject]@{ Value = $value; Seconds = [math]::Round(((Get-Date) - $started).TotalSeconds, 1) } }
        Start-Sleep -Seconds 2
    }
    throw "Timed out after $TimeoutSeconds s waiting for $what."
}

# ------------------------------------------------------------------ 0. the playground is up, the accounts sign in

Step 'Playground'
Wait-Until { (Send GET ($Gateway + 'health') -AllowFailure).Status -eq 200 } 'the WebApi' | Out-Null
Wait-Until { (Send GET ($Identity + 'health') -AllowFailure).Status -eq 200 } 'the identity service' | Out-Null
Ok 'the identity service and the WebApi are healthy'

$settings = Join-Path $PlatformRoot 'src\WebApi\Identity\WebApi.Identity.Server\appsettings.Development.json'
if (-not (Test-Path $settings)) { throw "No platform checkout at $PlatformRoot (pass -PlatformRoot)." }
$adminPassword = ((Get-Content $settings -Raw | ConvertFrom-Json).Identity.Seed.Users | Where-Object Email -eq $AdminEmail).Password
$admin = Get-UserToken $AdminEmail $adminPassword $null
Ok "signed in: $AdminEmail (platform admin)"

# ------------------------------------------------------------------ 1. the org

Step 'Org tree on the central service'
$orgKey = 'central-news'
$org = (Send GET ($Central + 'orgs') -token $admin).Json | Where-Object key -eq $orgKey
if (-not $org) {
    $org = (Send POST ($Central + 'orgs') @{ key = $orgKey; nameEn = 'Central News'; nameAr = 'الأخبار المركزية' } -token $admin).Json
    Ok "created org $orgKey ($($org.id))"
} else { Ok "found org $orgKey ($($org.id))" }
$orgUrl = $Central + "orgs/$($org.id)/"

function Find-OrCreate-Unit($parentId, [string] $type, [string] $nameEn, [string] $nameAr) {
    $units = @((Send GET ($orgUrl + 'units') -token $admin).Json)
    $unit = $units | Where-Object { $_.parentId -eq $parentId -and $_.typeKey -eq $type -and $_.nameEn -eq $nameEn } | Select-Object -First 1
    if ($unit) { Ok "found $type '$nameEn'"; return $unit }
    $unit = (Send POST ($orgUrl + 'units') @{ parentId = $parentId; typeKey = $type; nameEn = $nameEn; nameAr = $nameAr } -token $admin).Json
    Ok "created $type '$nameEn'"
    return $unit
}

$central = Find-OrCreate-Unit $org.rootUnitId 'sector' 'Central Services' 'الخدمات المركزية'
$archiveUnit = Find-OrCreate-Unit $central.id 'department' 'Central Archive' 'الأرشيف المركزي'
$daily = Find-OrCreate-Unit $org.rootUnitId 'sector' 'Daily' 'الصحيفة اليومية'
$weekly = Find-OrCreate-Unit $org.rootUnitId 'sector' 'Weekly' 'الصحيفة الأسبوعية'

# ------------------------------------------------------------------ 2. the seeds

Step 'Tenant seeds for deployment central'
$seedSpecs = @(
    @{ Tenant = 'archive'; Unit = $archiveUnit; Name = 'Central Archive' },
    @{ Tenant = 'daily'; Unit = $daily; Name = 'Daily' },
    @{ Tenant = 'weekly'; Unit = $weekly; Name = 'Weekly' }
)
$seeds = @{}
foreach ($spec in $seedSpecs) {
    $seed = @((Send GET ($orgUrl + 'seeds') -token $admin).Json) | Where-Object tenantId -eq $spec.Tenant | Select-Object -First 1
    if (-not $seed) {
        $seed = (Send POST ($orgUrl + 'seeds') @{
            rootUnitId = $spec.Unit.id; deploymentId = 'central'; tenantId = $spec.Tenant; name = $spec.Name; hosts = @("$($spec.Tenant).localhost")
            databaseServer = 'tenant-data'; databaseName = "tenant-$($spec.Tenant)"; adminPersonIds = @()
        } -token $admin).Json
        Ok "created seed $($seed.id) for tenant $($spec.Tenant)"
    } else { Ok "found seed $($seed.id) for tenant $($spec.Tenant) ($($seed.status))" }
    $seeds[$spec.Tenant] = $seed
}
foreach ($spec in $seedSpecs) {
    $id = $seeds[$spec.Tenant].id
    $done = Wait-Until {
        $s = @((Send GET ($orgUrl + 'seeds') -token $admin).Json) | Where-Object id -eq $id
        if ($s.status -in 'Provisioned', 'Adjusted' -and $s.reportedVersion -eq $s.version) { $s }
        elseif ($s.status -in 'Rejected', 'Failed') { throw "Seed of $($spec.Tenant) $($s.status): $($s.reason)" }
    } "the host to provision tenant $($spec.Tenant)"
    $seeds[$spec.Tenant] = $done.Value
    Ok "tenant $($spec.Tenant): $($done.Value.status) after $($done.Seconds) s"
}

# ------------------------------------------------------------------ 3. the tenant links

Step 'Tenant links: each publication deposits to and reads from the archive'
$links = @((Send GET ($orgUrl + 'links') -token $admin).Json)
foreach ($pair in @(@{ From = $daily; Quota = 52428800 }, @{ From = $weekly; Quota = $null })) {
    $existing = $links | Where-Object { $_.fromUnitId -eq $pair.From.id -and $_.toUnitId -eq $archiveUnit.id -and $_.state -in 'Requested', 'Active' } | Select-Object -First 1
    $settings = @{ defaultVisibility = 'publications' }
    if ($pair.Quota) { $settings.collectionQuotaBytes = $pair.Quota }
    if (-not $existing) {
        $existing = (Send POST ($orgUrl + 'links') @{ fromUnitId = $pair.From.id; toUnitId = $archiveUnit.id; capabilities = @('archive.deposit', 'archive.read'); settings = $settings } -token $admin).Json
        Ok "requested the link $($pair.From.nameEn) -> Central Archive"
    }
    if ($existing.state -eq 'Requested') {
        $existing = (Send POST ($orgUrl + "links/$($existing.id)/accept") @{ capabilities = @('archive.deposit', 'archive.read'); settings = $settings } -token $admin).Json
    }
    Check ($existing.state -eq 'Active') "link $($pair.From.nameEn) -> Central Archive is $($existing.state): $($existing.capabilities -join ', ')"
}

# ------------------------------------------------------------------ 4. the archive tenant: service client grant, bucket

Step 'The archive tenant'
$archiveAdmin = Get-UserToken $ArchiveAdminEmail $ArchiveAdminPassword 'archive'
Ok "signed in: $ArchiveAdminEmail (tenant archive)"
# Archiving writes the service client's own grants (storage.lifecycle, storage.legal-holds, storage.archive-read; source module:archiving) in
# every tenant it serves. In the archive tenant the client also makes the collections, imports into them, asks for restores and purges
# files: the narrow right storage.archive-write (inside collections only; Storage's README). The module's manifest cannot ask for it (its
# rights go to every tenant, the publications included), so it is granted here, in this tenant only. An earlier run of this script
# granted storage.admin for the same work: it is taken away. The tenant's shared Files root must exist (opening Files once makes it: GET /roots).
$grants = @((Send GET ($Gateway + 'api/identity/grants?userId=archiving-service') -token $archiveAdmin -tenant 'archive').Json)
Check (@($grants | Where-Object permission -eq 'storage.lifecycle').Count -eq 1) 'the Archiving service client holds storage.lifecycle in tenant archive (written by the module)'
if (-not ($grants | Where-Object permission -eq 'storage.archive-write')) {
    Send POST ($Gateway + 'api/identity/grants') @{ userId = 'archiving-service'; permission = 'storage.archive-write'; scope = 'tenant' } -token $archiveAdmin -tenant 'archive' | Out-Null
    Ok 'granted storage.archive-write to the Archiving service client (collections, imports, restores, purging: inside collections only)'
} else { Ok 'the Archiving service client already holds storage.archive-write' }
foreach ($old in @($grants | Where-Object permission -eq 'storage.admin')) {
    Send DELETE ($Gateway + 'api/identity/grants/' + $old.id) -token $archiveAdmin -tenant 'archive' | Out-Null
    Ok 'took storage.admin away from the Archiving service client (an earlier run of this script gave it; storage.archive-write does the work)'
}
$grants = @((Send GET ($Gateway + 'api/identity/grants?userId=archiving-service') -token $archiveAdmin -tenant 'archive').Json)
Check (-not ($grants | Where-Object permission -eq 'storage.admin')) 'the Archiving service client does not hold storage.admin in tenant archive'
Send GET ($Gateway + 'api/storage/roots') -token $archiveAdmin -tenant 'archive' | Out-Null
Ok "opened the archive tenant's Files (its shared root now exists)"

# Background deposits: a rule reads the publication's file and makes its export ticket with the service client's token in the
# publication's own tenant (Archiving's README), and storage.lifecycle does not cover that. The narrow right for it is storage.archive-read
# (one file by id: no listing, writing or deleting); the module writes it with its other grants, and this only grants it when an older
# Archiving did not. The publications never get storage.admin for this, nor does the archive tenant any more (storage.archive-write above).
foreach ($publication in @(
        @{ Tenant = 'daily'; Email = 'daily-admin@modular.local'; Password = 'Dev-Daily-Admin-2026!' },
        @{ Tenant = 'weekly'; Email = 'weekly-admin@modular.local'; Password = 'Dev-Weekly-Admin-2026!' })) {
    $publicationAdmin = Get-UserToken $publication.Email $publication.Password $publication.Tenant
    $held = @((Send GET ($Gateway + 'api/identity/grants?userId=archiving-service') -token $publicationAdmin -tenant $publication.Tenant).Json)
    if (-not ($held | Where-Object permission -eq 'storage.archive-read')) {
        Send POST ($Gateway + 'api/identity/grants') @{ userId = 'archiving-service'; permission = 'storage.archive-read'; scope = 'tenant' } -token $publicationAdmin -tenant $publication.Tenant | Out-Null
        Ok "granted storage.archive-read to the Archiving service client in tenant $($publication.Tenant) (it reads the files the rules deposit)"
    } else { Ok "the Archiving service client holds storage.archive-read in tenant $($publication.Tenant)" }
    Check (-not ($held | Where-Object permission -eq 'storage.admin')) "the Archiving service client does not hold storage.admin in tenant $($publication.Tenant)"
}

$storage = $Gateway + 'api/storage/connections'
$connection = 'minio'
$have = @((Send GET $storage -token $archiveAdmin -tenant 'archive').Json) | Where-Object name -eq $connection
if (-not $have) {
    Send POST $storage @{
        name = $connection; provider = 'MinIO'; serviceUrl = $MinioEndpoint; region = 'us-east-1'; forcePathStyle = $true
        mode = 'Keys'; accessKey = 'playground'; secretKey = 'playground-minio-secret'
    } -token $archiveAdmin -tenant 'archive' | Out-Null
    Ok "created connection '$connection' (the secret key is write-only)"
} else { Ok "found connection '$connection'" }
$probe = (Send POST "$storage/$connection/test" -token $archiveAdmin -tenant 'archive').Json
Check ($probe.ok -or $probe.success -or $probe.reachable) "connection test without a bucket: $($probe | ConvertTo-Json -Compress)"
$bucket = 'archive-central'
$buckets = @((Send GET "$storage/$connection/buckets" -token $archiveAdmin -tenant 'archive').Json)
if (-not ($buckets | Where-Object name -eq $bucket)) {
    Send POST "$storage/$connection/buckets" @{ name = $bucket; options = @{} } -token $archiveAdmin -tenant 'archive' | Out-Null
    Ok "created bucket $bucket"
} else { Ok "found bucket $bucket" }
$probe = (Send POST "$storage/$connection/test?bucket=$bucket" -token $archiveAdmin -tenant 'archive').Json
Check ($probe.ok -or $probe.success -or $probe.reachable) "connection test with the bucket (probe object): $($probe | ConvertTo-Json -Compress)"
Send PUT "$storage/attach" @{ tier = 'Hot'; connection = $connection; bucket = $bucket; prefix = '' } -token $archiveAdmin -tenant 'archive' | Out-Null
Ok "attached $connection/$bucket as the Hot placement of tenant archive"

Step 'Done'
Write-Host "Open $ClientOrigin and sign in (README.md lists the accounts)."
if ($script:failed -gt 0) { Write-Host "$($script:failed) check(s) failed." -ForegroundColor Red; exit 1 }
