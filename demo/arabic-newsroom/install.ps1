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
        'Content:Newsroom:WorkflowOwnsAssignment' = 'true'; 'Content:Newsroom:ReviewHandoverGrace' = '00:00:30' }
    newsroom        = @{ 'NewsRoom:ApiBaseUrl' = $gw }
    storage         = @{ 'Storage:Local:Root' = (Join-Path $data 'blobs') }
    contentdesigner = @{
        'ContentDesigner:ApiBaseUrl' = $gw; 'ContentDesigner:SiteBaseUrl' = "http://{tenant}.localhost:$env:DEMO_GATEWAY_PORT"
        'ContentDesigner:AssetUrlTemplate' = '/api/storage/public/{tenant}/{id}'; 'ContentDesigner:ServiceAuthority' = $Identity
    }
    site            = @{ 'Site:ApiBaseUrl' = $gw; 'Site:Formats:BeaconUrl' = "$readers/v1/formats/beacon" }
    media           = @{ 'Media:ApiBaseUrl' = $gw }
    archiving       = @{ 'Archiving:ApiBaseUrl' = $gw }
    seo             = @{ 'Seo:ApiBaseUrl' = $gw }
    # AI answers need a local Ollama (http://localhost:11434) with the chat model; without it the AI screens say it is not reachable.
    ai              = @{ 'Ai:ApiBaseUrl' = $gw; 'Ai:Ollama:ChatModel' = 'qwen3:4b'; 'Ai:Ollama:Parallel' = '1' }
    search          = @{ 'Search:ApiBaseUrl' = $gw; 'Search:OpenSearchUrl' = "http://localhost:$env:DEMO_OPENSEARCH_PORT"; 'Search:IndexPrefix' = 'arabicdemo' }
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
$server = [ordered]@{ organization = 'Organization'; shifts = 'Shifts'; dynamicfields = 'DynamicFields'; keywords = 'Keywords'
    taxonomies = 'Taxonomies'; content = 'Content'; newsroom = 'NewsRoom'; storage = 'Storage'; media = 'Media'; archiving = 'Archiving'
    seo = 'Seo'; contentdesigner = 'ContentDesigner'; site = 'Site'; elsa = 'Elsa'; search = 'Search'; ai = 'Ai'; readers = 'Readers'
    impersonation = 'Impersonation' }
# Optional modules: installed only when their repository is next to the others.
if (Test-Path (Join-Path $root 'Module.Audience\src')) { $server['audience'] = 'Audience' }
foreach ($id in $server.Keys) {
    $name = $server[$id]
    $project = if ($id -eq 'elsa') { 'WebApi.Modules.Elsa.Infrastructure' } else { "WebApi.Modules.$name.Web" }
    $out = Join-Path $root "Module.$name\src\$project\bin\Debug\net10.0"
    $zip = Join-Path $zips "$id.zip"
    if (Test-Path $zip) { Remove-Item $zip }
    [System.IO.Compression.ZipFile]::CreateFromDirectory($out, $zip)
    $a = Upload "$($Gateway)api/admin/modules/" $zip
    Write-Host "$id upload -> $($a.Status) $(if ($a.Status -ne '201') { $a.Text })"
    Remove-Item $zip
    if ($settings[$id]) {
        $mine = (Send GET "$($Gateway)api/admin/modules/" -token $token).Json | Where-Object id -eq $id
        $merged = @{}
        if ($mine.settings) { $mine.settings.PSObject.Properties | ForEach-Object { $merged[$_.Name] = $_.Value } }
        foreach ($k in $settings[$id].Keys) { $merged[$k] = $settings[$id][$k] }
        $r = Send PUT "$($Gateway)api/admin/modules/$id/settings" $merged -token $token -AllowFailure
        Write-Host "$id settings -> $($r.Status) $(if ($r.Status -ge 300) { $r.Text })"
    }
    $r = Send POST "$($Gateway)api/admin/modules/$id/activate" -token $token -AllowFailure
    Write-Host "$id activate -> $($r.Status) $(if ($r.Status -ge 300) { $r.Text })"
}

# Client parts. A UI is uploaded as a zip with the private libraries of its own repository (renderers and the like).
$private = 'DynamicFields.Rendering', 'ContentDesigner.Rendering', 'Seo.Linking', 'Seo.Linking.Rendering'
$pending = @()
foreach ($m in $server.Values) {
    foreach ($p in "WebApi.Modules.$m.Client", "Module.$m", 'Module.Storage.Shares') {
        if ($p -eq 'Module.Storage.Shares' -and $m -ne 'Storage') { continue }
        if (Test-Path (Join-Path $root "Module.$m\src\$p\bin\Debug\net10.0\soft.square.net.$p.dll")) { $pending += "$m|$p" }
    }
}
for ($pass = 1; $pass -le 3 -and $pending.Count; $pass++) {
    $next = @()
    foreach ($c in $pending) {
        $m, $p = $c.Split('|')
        $bin = Join-Path $root "Module.$m\src\$p\bin\Debug\net10.0"
        $file = Join-Path $bin "soft.square.net.$p.dll"
        $extras = @($private | Where-Object { $_ -like "$m.*" -or ($m -eq 'Seo' -and $_ -like 'Seo.*') } |
            ForEach-Object { Join-Path $bin "soft.square.net.$_.dll" } | Where-Object { Test-Path $_ })
        if ($p -like 'Module.*' -and $extras.Count) {
            $stage = Join-Path $zips $p; if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
            New-Item -ItemType Directory -Force $stage | Out-Null
            Copy-Item (@($file) + $extras) $stage -Force
            $file = Join-Path $zips "$p.zip"; if (Test-Path $file) { Remove-Item $file }
            [System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $file)
        }
        $a = Upload "$($Gateway)api/client-modules/uploads" $file
        if ($a.Status -ne '201') { Write-Host "$p upload -> $($a.Status) $($a.Text)"; continue }
        $u = $a.Text | ConvertFrom-Json
        $r = Send POST "$($Gateway)api/client-modules/uploads/$($u.token)/install" @{ activate = $true } -token $token -AllowFailure
        Write-Host "$p -> $($u.id) $($u.version) install $($r.Status) $(if ($r.Status -ge 300) { $r.Text }) $(if ($u.warnings) { 'warnings: ' + ($u.warnings -join ' | ') })"
        if ($r.Status -eq 409) { $next += $c }
    }
    $pending = $next
}
