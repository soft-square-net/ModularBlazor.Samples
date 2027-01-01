# Installs every module the way a deployment would (no data): server parts zipped and uploaded through the host's module
# admin API as the platform administrator, settings saved, activated; then the client parts through the client-modules
# admin API (API clients before the UIs). Run through demo.ps1.
. (Join-Path $PSScriptRoot 'common.ps1')
$token = Wait-Until { Token platform } 'the platform admin'
$data = Join-Path $PSScriptRoot '.data'
$zips = Join-Path $data 'zips'
New-Item -ItemType Directory -Force $zips, (Join-Path $data 'blobs') | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
$gw = $Gateway.TrimEnd('/')
$readers = "http://localhost:$env:DEMO_READERS_PORT"
$settings = @{
    # Content:Locks:Timeout: the seeded lock lasts a demo (30 minutes by default).
    content         = @{ 'Content:ApiBaseUrl' = $gw; 'Content:Render:ServiceAuthority' = $Identity; 'Content:Locks:Timeout' = '08:00:00'
        # Public pictures are served by the tenant's own site host (this demo has one tenant), never the internal address.
        'Content:Render:AssetOrigin' = "http://alfajr.localhost:$env:DEMO_GATEWAY_PORT"
        # The readers' site: a post in a list links to its page only when this is set.
        'Content:Render:SiteBaseUrl' = "http://alfajr.localhost:$env:DEMO_GATEWAY_PORT"
        # A post's keywords link to their tag pages.
        'Content:Render:KeywordUrlTemplate' = '/{language}/tags/{slug}'
        # A byline links to its author's page.
        'Content:Render:AuthorUrlTemplate' = '/{language}/authors/{slug}'
        'Content:Newsroom:WorkflowOwnsAssignment' = 'true'; 'Content:Newsroom:ReviewHandoverGrace' = '00:00:30' }
    newsroom        = @{ 'NewsRoom:ApiBaseUrl' = $gw }
    # PublicBaseUrl: the module's empty default would otherwise hide the host's setting, and public pictures would name
    # the server's internal address.
    storage         = @{ 'Storage:Local:Root' = (Join-Path $data 'blobs'); 'Storage:PublicBaseUrl' = "http://{tenant}.localhost:$env:DEMO_GATEWAY_PORT" }
    contentdesigner = @{
        'ContentDesigner:ApiBaseUrl' = $gw; 'ContentDesigner:SiteBaseUrl' = "http://{tenant}.localhost:$env:DEMO_GATEWAY_PORT"
        'ContentDesigner:AssetUrlTemplate' = '/api/storage/public/{tenant}/{id}'; 'ContentDesigner:ServiceAuthority' = $Identity
        'ContentDesigner:KeywordUrlTemplate' = '/{language}/tags/{slug}'
        'ContentDesigner:AuthorUrlTemplate' = '/{language}/authors/{slug}'
    }
    site            = @{ 'Site:ApiBaseUrl' = $gw; 'Site:Formats:BeaconUrl' = "$readers/v1/formats/beacon"; 'Site:Tournaments:Enabled' = 'true' }
    tournament      = @{ 'Tournament:ApiBaseUrl' = $gw }
    media           = @{ 'Media:ApiBaseUrl' = $gw }
    widgets         = @{ 'Widgets:ApiBaseUrl' = $gw }
    # Social: no account is connected in the demo and no key is set, so nothing is ever sent to a network.
    social          = @{ 'Social:ApiBaseUrl' = $gw; 'Social:SiteBaseUrl' = "http://alfajr.localhost:$env:DEMO_GATEWAY_PORT" }
    archiving       = @{ 'Archiving:ApiBaseUrl' = $gw }
    seo             = @{ 'Seo:ApiBaseUrl' = $gw; 'Seo:PublicBaseUrl' = "http://{tenant}.localhost:$env:DEMO_GATEWAY_PORT" }
    # AI answers need a local Ollama (http://localhost:11434) with the chat model; without it the AI screens say it is not reachable.
    ai              = @{ 'Ai:ApiBaseUrl' = $gw; 'Ai:Ollama:ChatModel' = 'qwen3:4b'; 'Ai:Ollama:Parallel' = '1' }
    search          = @{ 'Search:ApiBaseUrl' = $gw; 'Search:OpenSearchUrl' = "http://localhost:$env:DEMO_OPENSEARCH_PORT"; 'Search:IndexPrefix' = 'arabicdemo2' }
    readers         = @{ 'Readers:ApiBaseUrl' = $gw }
    audience        = @{ 'Audience:ApiBaseUrl' = $gw }
    elsa            = @{
        'Elsa:IdentityAuthority' = $Identity; 'Elsa:PlatformApiBaseUrl' = $gw
        # Short waits, so the demo's workflows move on in seconds (the defaults give a manager five minutes).
        'Elsa:Newsroom:ContentRole' = 'writer'; 'Elsa:Newsroom:ReviewerRole' = 'editor'; 'Elsa:Newsroom:RecheckInterval' = '00:01:00'
        'Elsa:Newsroom:ManagerDelay' = '00:00:05'; 'Elsa:Newsroom:ReviewerDelay' = '00:00:05'
    }
}
function Upload([string] $url, [string] $file) {
    $answer = @(& curl.exe -s -w "`n%{http_code}" -H "Authorization: Bearer $token" -F "package=@$file" $url)
    [pscustomobject]@{ Status = $answer[-1]; Text = ($answer[0..($answer.Count - 2)] -join "`n") }
}
. (Join-Path $PSScriptRoot 'modules.ps1')
$names = 'Organization', 'Shifts', 'DynamicFields', 'Keywords', 'Taxonomies', 'Content', 'NewsRoom', 'Storage', 'Media', 'Archiving',
    'Seo', 'ContentDesigner', 'Site', 'Elsa', 'Search', 'Ai', 'Readers', 'Impersonation', 'Audience', 'GeoIP', 'Ads', 'Widgets', 'Social'
if ($env:DEMO_ONLY) { $names = @($env:DEMO_ONLY -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ }) }
foreach ($m in $names) {
    $info = Get-ModuleInfo $m
    $id = $m.ToLowerInvariant()
    $out = Join-Path $root "$($info.Folder)\src\$($info.Server)\bin\Debug\net10.0"
    $zip = Join-Path $zips "$id.zip"
    if (Test-Path $zip) { Remove-Item $zip }
    [System.IO.Compression.ZipFile]::CreateFromDirectory($out, $zip)
    $a = Upload "$($Gateway)api/admin/modules/" $zip
    Write-Host "$id upload -> $($a.Status) $(if ($a.Status -ne '201') { $a.Text })"
    Remove-Item $zip
    if ($settings[$id]) {
        # The settings changed by hand are kept (the list's items are { module: { id, settings, ... } }).
        $mine = @((Send GET "$($Gateway)api/admin/modules/" -token $token).Json) | ForEach-Object { $_.module } | Where-Object id -eq $id
        $merged = @{}
        if ($mine.settings) { $mine.settings.PSObject.Properties | ForEach-Object { $merged[$_.Name] = $_.Value } }
        foreach ($k in $settings[$id].Keys) { $merged[$k] = $settings[$id][$k] }
        $r = Send PUT "$($Gateway)api/admin/modules/$id/settings" $merged -token $token -AllowFailure
        Write-Host "$id settings -> $($r.Status) $(if ($r.Status -ge 300) { $r.Text })"
    }
    $r = Send POST "$($Gateway)api/admin/modules/$id/activate" -token $token -AllowFailure
    Write-Host "$id activate -> $($r.Status) $(if ($r.Status -ge 300) { $r.Text })"
}

# Client parts, API clients before the UIs. A UI is uploaded as a zip with every other assembly of its build output: those
# are its private libraries (a repository's renderers, or a sibling's such as DynamicFields.Rendering in ContentDesigner).
$pending = @()
foreach ($m in $names) { foreach ($p in (Get-ModuleInfo $m).Clients) { $pending += "$m|$p" } }
for ($pass = 1; $pass -le 3 -and $pending.Count; $pass++) {
    $next = @()
    foreach ($c in $pending) {
        $m, $p = $c.Split('|')
        $info = Get-ModuleInfo $m
        $bin = Join-Path $root "$($info.Folder)\src\$p\bin\Debug\net10.0"
        $file = Join-Path $bin "$(Get-AssemblyFile $p)"
        if (-not (Test-Path $file)) { throw "$file is not built." }
        $extras = @(Get-ChildItem $bin -Filter *.dll | Where-Object Name -ne (Get-AssemblyFile $p) | ForEach-Object FullName)
        if ($p -notlike '*.Client' -and $extras.Count) {
            $stage = Join-Path $zips $p; if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
            New-Item -ItemType Directory -Force $stage | Out-Null
            Copy-Item (@($file) + $extras) $stage -Force
            $file = Join-Path $zips "$p.zip"; if (Test-Path $file) { Remove-Item $file }
            [System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $file)
        }
        $a = Upload "$($Gateway)api/client-modules/uploads" $file
        if ($a.Status -ne '201') { Write-Host "$p upload -> $($a.Status) $($a.Text)"; continue }
        $u = $a.Text | ConvertFrom-Json
        $r = Send POST "$($Gateway)api/client-modules/uploads/$($u.token)/install" @{ activate = $true; replace = [bool]$env:DEMO_ONLY } -token $token -AllowFailure
        Write-Host "$p -> $($u.id) $($u.version) install $($r.Status) $(if ($r.Status -ge 300) { $r.Text }) $(if ($u.warnings) { 'warnings: ' + ($u.warnings -join ' | ') })"
        if ($r.Status -eq 409) { $next += $c }
    }
    $pending = $next
}
