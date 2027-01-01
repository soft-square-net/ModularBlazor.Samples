# Arabic customer demo of the ModularBlazor platform: Al-Fajr newsroom (DEVELOPMENT ONLY, local machine only).
#   demo.ps1 start          start the platform; on the first run also build, install the modules and seed the demo data
#   demo.ps1 console        open the demo console (scenes, cast, recorder) in the browser
#   demo.ps1 shift          run on the day of a demo: puts the team on duty again (a shift lasts at most 24 hours)
#   demo.ps1 upgrade -Only Organization   install the named modules again (after building them), in a demo that is already running
#   demo.ps1 reactivate -Only organization   stop and start one module (a server module's startup work, like its database migration, runs again)
#   demo.ps1 legal-entity   seed Al-Fajr's legal entity (fictional data) into a demo that is already running
#   demo.ps1 simple-editor  add a person who writes and sends only, with drafts and tasks on their desk (safe to run again)
#   demo.ps1 unlock         the tenant admin force-unlocks the seeded locked content, with a reason
#   demo.ps1 switch-off     turn Content's workflow switch off for alfajr (switch-on turns it on again)
#   demo.ps1 stop           stop the platform and remove its containers (the data stays)
#   demo.ps1 import         apply data\demo-data.xlsx to the running demo (adds and updates, never deletes)
#   demo.ps1 reset -Force   stop and DELETE the demo data, storage accounts included (reset.ps1 keeps them)
# -ReposRoot: the folder that holds Platform and the Module.* repositories side by side. By default it is the folder
# that holds this repository; the script remembers the one you pass.
param(
    [ValidateSet('start', 'console', 'import', 'shift', 'unlock', 'switch-on', 'switch-off', 'legal-entity', 'upgrade', 'reactivate', 'stop', 'reset')] [string] $Command = 'start',
    [string] $ReposRoot,
    # The API gateway's port; identity runs 10 ports above it, the client 10 below. 5280 keeps clear of the platform's own 5080 and of the first demo's 5180.
    [int] $GatewayPort = 5280,
    [switch] $Force,
    # upgrade: the modules to install again, like 'Organization' or 'Organization,Shifts' (their projects must be built)
    [string] $Only
)
$ErrorActionPreference = 'Stop'
$demo = $PSScriptRoot
$data = Join-Path $demo '.data'
$pidFile = Join-Path $demo 'apphost.pid'
$statePath = Join-Path $demo 'state.json'
$linksFile = Join-Path $demo 'demo-links.html'
$rootFile = Join-Path $data 'repos-root.txt'
$secretsFile = Join-Path $data 'secrets.json'
# Its own volume: data of the older NewsRoom-only demo (newsroomdemo-data) cannot be upgraded to this one.
$volumes = 'arabicdemo2-data', 'arabicdemo2-opensearch', 'arabicdemo2-minio'
# Required modules, in install order (dependencies first), then optional ones: they are installed only when their repository is there.
$modules = 'Organization', 'Shifts', 'DynamicFields', 'Keywords', 'Taxonomies', 'Content', 'NewsRoom', 'Storage', 'Media', 'Archiving',
    'Seo', 'ContentDesigner', 'Site', 'Elsa', 'Search', 'Ai', 'Readers', 'Impersonation', 'Audience', 'GeoIP', 'Ads', 'Widgets', 'Social'

. (Join-Path $demo 'modules.ps1')
function Step([string] $text) { Write-Host "`n== $text" -ForegroundColor Cyan }
function Get-AppHost {
    if (-not (Test-Path $pidFile)) { return $null }
    $p = Get-Process -Id ([int](Get-Content $pidFile)) -ErrorAction SilentlyContinue
    if ($p -and $p.ProcessName -eq 'dotnet') { return $p }
    return $null
}
function Stop-Demo {
    $p = Get-AppHost
    if ($p) { & taskkill.exe /PID $p.Id /T /F | Out-Null; Start-Sleep -Seconds 15 }
    if (Test-Path $pidFile) { Remove-Item $pidFile }
    # Only this app host's own network (its name ends in the demo project's name) and the containers on it.
    foreach ($network in @(docker network ls --format '{{.Name}}' | Where-Object { $_ -like 'aspire-session-network-*-arabicdemo2' })) {
        $containers = @(docker ps -aq --filter "network=$network")
        if ($containers.Count) { docker rm -f $containers | Out-Null }
        docker network rm $network | Out-Null
    }
}
# Where the repositories are, and the ports the platform's web client is set up for (so that nothing in Platform has to
# be edited): the identity and API ports come from its appsettings.json, the client runs ten ports below the API.
function Set-DemoEnvironment {
    $root = $ReposRoot
    if (-not $root -and (Test-Path $rootFile)) { $root = (Get-Content $rootFile -Raw).Trim() }
    if (-not $root) { $root = Join-Path $demo '..\..\..' }
    $root = (Resolve-Path $root).Path
    $needed = @('Platform\src\WebApi\WebApi\WebApi.csproj', 'Readers\src\Readers.Api\Readers.Api.csproj', 'Module.NewsRoom\docs\proposal.default.json',
        'Module.Elsa\studio\ElsaStudio.Host')
    $needed += $modules | ForEach-Object { $i = Get-ModuleInfo $_; "$($i.Folder)\src\$($i.Server)" }
    $missing = @($needed | Where-Object { -not (Test-Path (Join-Path $root $_)) })
    if ($missing.Count) {
        throw "Not found under $root :`n  $($missing -join "`n  ")`nClone or update (git pull) those repositories, or pass -ReposRoot."
    }
    # The platform's web client has its identity and API ports in wwwroot/appsettings.json (5090 and 5080 by default, which
    # a developer's own platform is probably using). This demo moves them to GatewayPort + 10 (identity) and GatewayPort.
    $clientFile = Join-Path $root 'Platform\src\apps\blazor\ModularBlazor.BlzWebClient\wwwroot\appsettings.json'
    $text = Get-Content $clientFile -Raw
    $fixed = [regex]::Replace([regex]::Replace($text, '("Authority":\s*"http://localhost:)\d+(/")', "`${1}$($GatewayPort + 10)`$2"), '("BaseUrl":\s*"http://localhost:)\d+(/")', "`${1}$GatewayPort`$2")
    if ($fixed -ne $text) { Set-Content $clientFile $fixed -NoNewline -Encoding UTF8; Write-Host "web client ports set: API $GatewayPort, identity $($GatewayPort + 10)" }
    # The home page is the first of these in the person's menu: the publishing dashboard, else a writer's desk. The module
    # list that was the home page has its own menu link.
    $homePages = 'readers/export, contents/desk'
    $text = Get-Content $clientFile -Raw
    $withHome = if ($text -match '"HomePage"') { $text.Replace('"HomePage": "readers/export"', "`"HomePage`": `"$homePages`"") }
        else { ([regex]'\{').Replace($text, "{`r`n  `"Shell`": { `"HomePage`": `"$homePages`" },", 1) }
    if ($withHome -ne $text) { Set-Content $clientFile $withHome -NoNewline -Encoding UTF8; Write-Host "web client home page: $homePages" }
    $settings = Get-Content $clientFile -Raw | ConvertFrom-Json
    $env:DEMO_REPOS = $root
    $env:DEMO_IDENTITY_PORT = ([Uri]$settings.Oidc.Authority).Port
    $env:DEMO_GATEWAY_PORT = ([Uri]$settings.WebApi.BaseUrl).Port
    $env:DEMO_CLIENT_PORT = ([int]$env:DEMO_GATEWAY_PORT) - 10   # 5270
    $env:DEMO_READERS_PORT = ([int]$env:DEMO_GATEWAY_PORT) + 460
    $env:DEMO_OPENSEARCH_PORT = ([int]$env:DEMO_GATEWAY_PORT) + 2   # 5282: below 49152, where Windows reserves port ranges
    $env:DEMO_REDIS_PORT = ([int]$env:DEMO_GATEWAY_PORT) + 3        # 5283
    $env:DEMO_MAIL_PORT = ([int]$env:DEMO_GATEWAY_PORT) + 45   # Mailpit inbox; SMTP on the next port
    $env:DEMO_MAIL_SERVER = 'mailpit'
    $env:DEMO_MINIO_PORT = ([int]$env:DEMO_GATEWAY_PORT) + 20   # 5300: MinIO's S3 API; its console on the next port
    New-Item -ItemType Directory -Force $data | Out-Null
    Set-Content $rootFile $root
    # Passwords are made on this machine on the first start and are never part of the repository.
    $random = { [Guid]::NewGuid().ToString('N').Substring(0, 10) }
    $secrets = if (Test-Path $secretsFile) { Get-Content $secretsFile -Raw | ConvertFrom-Json } else { [pscustomobject]@{ password = "Demo-$(& $random)-1a" } }
    # One secret per service client. A file made by an older demo gets the ones it does not have yet.
    $added = $false
    foreach ($name in 'elsaSecret', 'organizationSecret', 'shiftsSecret', 'contentDesignerSecret', 'impersonationSecret', 'contentRenderSecret', 'readersSecret', 'readersServerSecret', 'audienceKey', 'minioPassword', 'archivingSecret') {
        if (-not $secrets.$name) {
            $secrets | Add-Member -NotePropertyName $name -NotePropertyValue "svc-$([Guid]::NewGuid().ToString('N'))" -Force
            $added = $true
        }
    }
    # MinIO's development access key pair. To use keys of your own, set them in .data\secrets.json before the first
    # start with MinIO (16 and 32 characters here; MinIO takes 3-20 and 8-40).
    foreach ($pair in @{ Name = 'minioAccessKey'; Length = 16 }, @{ Name = 'minioSecretKey'; Length = 32 }) {
        if (-not $secrets.($pair.Name)) {
            $secrets | Add-Member -NotePropertyName $pair.Name -NotePropertyValue ([Guid]::NewGuid().ToString('N').Substring(0, $pair.Length)) -Force
            $added = $true
        }
    }
    if ($added) { $secrets | ConvertTo-Json | Set-Content $secretsFile }
    $env:DEMO_PASSWORD = $secrets.password
    $env:DEMO_ELSA_SECRET = $secrets.elsaSecret
    $env:DEMO_ORGANIZATION_SECRET = $secrets.organizationSecret
    $env:DEMO_SHIFTS_SECRET = $secrets.shiftsSecret
    $env:DEMO_CONTENTDESIGNER_SECRET = $secrets.contentDesignerSecret
    $env:DEMO_IMPERSONATION_SECRET = $secrets.impersonationSecret
    $env:DEMO_CONTENTRENDER_SECRET = $secrets.contentRenderSecret
    $env:DEMO_READERS_SECRET = $secrets.readersSecret
    $env:DEMO_READERS_SERVER_SECRET = $secrets.readersServerSecret
    $env:DEMO_AUDIENCE_KEY = $secrets.audienceKey
    $env:DEMO_ARCHIVING_SECRET = $secrets.archivingSecret
    $env:DEMO_MINIO_PASSWORD = $secrets.minioPassword
    $env:DEMO_MINIO_ACCESS_KEY = $secrets.minioAccessKey
    $env:DEMO_MINIO_SECRET_KEY = $secrets.minioSecretKey
    $hostsFile = Join-Path $data 'exchange-hosts.txt'
    $env:DEMO_EXCHANGE_HOSTS = if (Test-Path $hostsFile) { @(Get-Content $hostsFile | ForEach-Object { $_.Trim() } | Where-Object { $_ }) -join ';' } else { '' }
    $env:DEMO_STUDIO_DIR = Join-Path $data 'studio\wwwroot'
}
# Elsa Studio is not part of the module's package: a deployment publishes it and serves it under /studio/elsa/.
function Publish-Studio {
    $settingsFile = Join-Path $env:DEMO_STUDIO_DIR 'appsettings.json'
    if (-not (Test-Path (Join-Path $env:DEMO_STUDIO_DIR 'index.html'))) {
        Write-Host 'publishing Elsa Studio'
        dotnet publish (Join-Path $env:DEMO_REPOS 'Module.Elsa\studio\ElsaStudio.Host') -c Release -o (Join-Path $data 'studio') -v q -nologo -clp:ErrorsOnly
        if ($LASTEXITCODE) { throw 'Publishing Elsa Studio failed.' }
    }
    # Studio signs in at the identity service; follow the port the platform's client is set up for.
    $studio = Get-Content $settingsFile -Raw -Encoding UTF8 | ConvertFrom-Json
    $authority = "http://localhost:$env:DEMO_IDENTITY_PORT/"
    if ($studio.Authentication.OpenIdConnect.Authority -ne $authority) {
        $studio.Authentication.OpenIdConnect.Authority = $authority
        $studio | ConvertTo-Json -Depth 10 | Set-Content $settingsFile -Encoding UTF8
        Remove-Item "$settingsFile.br", "$settingsFile.gz" -ErrorAction SilentlyContinue
    }
}
# The identity service's development config seeds acme and globex and three people. This demo has its own tenant and cast
# (AppHost.cs), so it keeps only the platform admin and tenant alfajr. This edits the Platform checkout's
# appsettings.Development.json (a development file); `git checkout` brings the original back.
function Set-IdentitySeed {
    $file = Join-Path $env:DEMO_REPOS 'Platform\src\WebApi\Identity\WebApi.Identity.Server\appsettings.Development.json'
    $json = Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json
    $admin = $json.Identity.Seed.Users | Where-Object Email -eq 'admin@modular.local'
    if (-not $admin) { throw "admin@modular.local is not in $file" }
    if (@($json.Identity.Seed.Tenants).Count -eq 1 -and $json.Identity.Seed.Tenants[0].Id -eq 'alfajr' -and @($json.Identity.Seed.Users).Count -eq 1) { return }
    $json.Identity.Seed.Tenants = @([pscustomobject]@{ Id = 'alfajr'; DisplayName = 'صحيفة الفجر'; RequireMfa = $false })
    $json.Identity.Seed.Users = @($admin)
    $json | ConvertTo-Json -Depth 20 | Set-Content $file -Encoding UTF8
    Write-Host 'identity dev seed: tenant alfajr and the platform admin only'
}
# Where each module lives and what it is made of is in modules.ps1.
function Build-Modules {
    foreach ($m in $modules) {
        $info = Get-ModuleInfo $m
        foreach ($project in @($info.Server) + $info.Clients) {
            Write-Host "building $project"
            dotnet build (Join-Path $env:DEMO_REPOS "$($info.Folder)\src\$project") -c Debug -v q -nologo -clp:ErrorsOnly -m:1 -nodeReuse:false
            if ($LASTEXITCODE) { throw "Building $project failed." }
        }
    }
}
# The demo console (cast, scenes, recorder) is served by the studio static host under /demo/.
function Publish-Console {
    $target = Join-Path $env:DEMO_STUDIO_DIR 'demo'
    if (Test-Path $target) { Remove-Item $target -Recurse -Force }
    Copy-Item (Join-Path $demo 'console') $target -Recurse
    Copy-Item (Join-Path $demo 'cast.json') (Join-Path $target 'cast.json')
    python (Join-Path $demo 'data\workbook.py') cast (Join-Path $demo 'data\demo-data.xlsx') (Join-Path $target 'cast.json')
    Copy-Item (Join-Path $demo 'scenes.json') (Join-Path $target 'scenes.json')
    if (Test-Path $statePath) { Copy-Item $statePath (Join-Path $target 'state.json') }
}
function Write-Links {
    & (Join-Path $demo 'links.ps1') -StatePath $statePath -LinksFile $linksFile
    if ($env:DEMO_STUDIO_DIR -and (Test-Path (Join-Path $env:DEMO_STUDIO_DIR 'demo')) -and (Test-Path $statePath)) { Copy-Item $statePath (Join-Path $env:DEMO_STUDIO_DIR 'demo\state.json') -Force }
}
function Show-Accounts {
    $dev = Get-Content (Join-Path $env:DEMO_REPOS 'Platform\src\WebApi\Identity\WebApi.Identity.Server\appsettings.Development.json') -Raw | ConvertFrom-Json
    $list = foreach ($role in 'reporter', 'moderator', 'writer', 'desk', 'editor', 'reviewer', 'manager', 'sportlead', 'designer', 'ads', 'audience', 'member', 'alfajr-admin', 'archive-admin') {
        $email = "$role@modular.local"
        $user = $dev.Identity.Seed.Users | Where-Object Email -eq $email
        [pscustomobject]@{ Role = $role; Email = $email; Password = $(if ($user) { $user.Password } else { $env:DEMO_PASSWORD }) }
    }
    $list | Format-Table -AutoSize | Out-Host
}

if ($Command -eq 'stop') { Stop-Demo; Write-Host 'The demo is stopped. Its data is kept.'; return }
if ($Command -eq 'reset') {
    if (-not $Force) { throw "reset deletes the demo data (Docker volumes $($volumes -join ', ')). Run: demo.ps1 reset -Force" }
    Stop-Demo
    foreach ($v in $volumes) { if (@(docker volume ls --format '{{.Name}}') -contains $v) { docker volume rm $v | Out-Null } }
    $keepRoot = if (Test-Path $rootFile) { (Get-Content $rootFile -Raw).Trim() }
    foreach ($path in $data, $statePath, $linksFile) { if (Test-Path $path) { Remove-Item $path -Recurse -Force } }
    if ($keepRoot) { New-Item -ItemType Directory -Force $data | Out-Null; Set-Content $rootFile $keepRoot }
    Write-Host 'The demo data is deleted. demo.ps1 start seeds it again.'
    return
}
Set-DemoEnvironment
if ($Command -eq 'console') { Start-Process "http://localhost:$env:DEMO_GATEWAY_PORT/demo/index.html"; return }
if ($Command -in 'import', 'shift', 'unlock', 'switch-on', 'switch-off', 'legal-entity', 'upgrade', 'reactivate') {
    if (-not (Get-AppHost)) { throw 'The demo is not running: demo.ps1 start' }
    if ($Command -eq 'import') { & (Join-Path $demo 'import.ps1'); Write-Links; return }
    if ($Command -eq 'shift') { & (Join-Path $demo 'shift.ps1'); return }
    if ($Command -eq 'upgrade') { if (-not $Only) { throw 'Say which modules: -Only Organization' }; $env:DEMO_ONLY = $Only; & (Join-Path $demo 'install.ps1'); return }
    if ($Command -eq 'reactivate') { . (Join-Path $demo 'common.ps1'); $t = Token platform; foreach ($step in 'deactivate', 'activate') { $r = Send POST "$($Gateway)api/admin/modules/$Only/$step" -token $t -AllowFailure; Write-Host "$Only $step -> $($r.Status)" }; return }
    if ($Command -eq 'legal-entity') { & (Join-Path $demo 'seed-legal-entity.ps1'); return }
    if ($Command -eq 'simple-editor') { & (Join-Path $demo 'simple-editor.ps1'); return }
    . (Join-Path $demo 'common.ps1')
    if ($Command -eq 'unlock') {
        if (-not $S.locked) { throw 'The demo has no locked content: is it seeded?' }
        $r = Api POST "content/contents/$($S.locked.contentId)/lock/force" @{ reason = 'Demo: the tenant admin takes the lock off' }
    }
    else { $r = Api PUT 'content/workflow-settings' @{ commandsOnly = ($Command -eq 'switch-on') } }
    if ($r.Status -ge 300) { throw "$Command failed: $(Show $r 600)" }
    Write-Host "$Command -> $(Show $r 600)"
    return
}

# The accounts and their rights come from the workbook; AppHost.cs reads them.
python (Join-Path $demo 'data\workbook.py') people (Join-Path $demo 'data\demo-data.xlsx') (Join-Path $data 'people.json')
if ($LASTEXITCODE) { throw 'Reading data\demo-data.xlsx failed (Python 3 is needed).' }

Step 'Checks'
Write-Host "Repositories: $env:DEMO_REPOS"
docker info --format '{{.ServerVersion}}' | Out-Null
if ($LASTEXITCODE) { throw 'Docker is not running. Start Docker Desktop, then run this again.' }
$state = if (Test-Path $statePath) { Get-Content $statePath -Raw -Encoding UTF8 | ConvertFrom-Json } else { $null }
if (-not (Get-AppHost)) {
    foreach ($port in $env:DEMO_IDENTITY_PORT, $env:DEMO_CLIENT_PORT, $env:DEMO_GATEWAY_PORT, ([int]$env:DEMO_GATEWAY_PORT + 1), $env:DEMO_READERS_PORT, $env:DEMO_OPENSEARCH_PORT, $env:DEMO_REDIS_PORT, $env:DEMO_MAIL_PORT, ([int]$env:DEMO_MAIL_PORT + 1), $env:DEMO_MINIO_PORT, ([int]$env:DEMO_MINIO_PORT + 1)) {
        if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) {
            throw "Port $port is in use. Stop whatever uses it (another playground?), then run this again."
        }
    }
    Step 'Preparing the identity seed'
    Set-IdentitySeed
    Step 'Building (several minutes the first time)'
    dotnet build (Join-Path $demo 'arabicdemo2.csproj') -c Debug -v q -nologo -clp:ErrorsOnly -m:1 -nodeReuse:false
    if ($LASTEXITCODE) { throw 'The build failed.' }
    if (-not $state -or -not $state.seeded) { Build-Modules }
    Publish-Studio
    Publish-Console
    Step 'Starting the platform'
    $p = Start-Process dotnet -ArgumentList 'run', '--project', "`"$(Join-Path $demo 'arabicdemo2.csproj')`"", '--no-build', '--launch-profile', 'dev' `
        -WorkingDirectory $demo -RedirectStandardOutput (Join-Path $demo 'apphost.log') -RedirectStandardError (Join-Path $demo 'apphost.err.log') -WindowStyle Hidden -PassThru
    Set-Content $pidFile $p.Id
}
Write-Host 'Waiting for the platform to answer...'
$deadline = (Get-Date).AddMinutes(8)
$ready = $false
while (-not $ready -and (Get-Date) -lt $deadline) {
    if (-not (Get-AppHost)) { throw "The platform stopped. See $demo\apphost.log and apphost.err.log." }
    try {
        $ready = $true
        foreach ($url in "http://localhost:$env:DEMO_IDENTITY_PORT/health", "http://localhost:$env:DEMO_GATEWAY_PORT/health", "http://localhost:$env:DEMO_CLIENT_PORT/") {
            Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 5 | Out-Null
        }
    }
    catch { $ready = $false; Start-Sleep -Seconds 3 }
}
if (-not $ready) { throw "The platform did not answer in 8 minutes. See $demo\apphost.log." }

if (-not $state) {
    $marker = Join-Path $data 'setup-started'
    if (Test-Path $marker) { throw 'An earlier setup stopped while installing the modules. Run: reset.ps1 -Force, then demo.ps1 start' }
    Set-Content $marker (Get-Date -Format o)
    Step 'Installing the modules'
    & (Join-Path $demo 'install.ps1')
    Step 'Seeding the demo data (about five minutes)'
    & (Join-Path $demo 'import.ps1')
    Step 'Central Archive'
    & (Join-Path $demo 'central-archive.ps1')
}
elseif (-not $state.seeded) {
    Step 'Finishing an import that stopped half way'
    & (Join-Path $demo 'import.ps1')
    & (Join-Path $demo 'central-archive.ps1')
}
else {
    Step 'The demo data is already there'
    # Data seeded before the connectors had clients of their own lacks ContentDesigner's grants.
    & (Join-Path $demo 'service-grants.ps1')
    Step 'Central Archive'
    & (Join-Path $demo 'central-archive.ps1')
    & (Join-Path $demo 'shift.ps1')
}
Write-Links
Step 'Ready'
Write-Host "Links page : $linksFile"
Write-Host "Application: http://localhost:$env:DEMO_CLIENT_PORT/login   (organisation: alfajr; the Central Archive: archive)"
Write-Host "Demo console (scenes, cast, screen recorder): http://localhost:$env:DEMO_GATEWAY_PORT/demo/index.html"
Write-Host "Mail inbox (confirmation mails): http://localhost:$env:DEMO_MAIL_PORT/"
Write-Host 'Demo accounts (made for this machine; use them nowhere else):'
Show-Accounts
