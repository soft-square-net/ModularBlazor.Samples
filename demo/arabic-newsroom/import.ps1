# Builds or updates the demo from data\demo-data.xlsx through the platform's APIs (DEVELOPMENT ONLY). Safe to run again:
# it adds what is missing, updates the fields and posts whose rows changed, and never deletes. Run through demo.ps1
# (demo.ps1 start on an empty database, demo.ps1 import afterwards). Needs Python 3 (standard library only).
. (Join-Path $PSScriptRoot 'common.ps1')
$dataDir = Join-Path $PSScriptRoot '.data'
$modelFile = Join-Path $dataDir 'model.json'
# DEMO_SHEET: another workbook to import, such as a corrected copy while the usual one is open.
$sheet = if ($env:DEMO_SHEET) { $env:DEMO_SHEET } else { Join-Path $PSScriptRoot 'data\demo-data.xlsx' }
python (Join-Path $PSScriptRoot 'data\workbook.py') to-json $sheet $modelFile
if ($LASTEXITCODE) { throw 'Reading data\demo-data.xlsx failed.' }
$M = Get-Content $modelFile -Raw -Encoding UTF8 | ConvertFrom-Json

function Step([string] $text) { Write-Host "`n== $text" -ForegroundColor Cyan }
function Ok($r, [string] $what) { if ($r.Status -ge 300) { throw "$what failed: $(Show $r 900)" }; return $r }
# For things that may already be there: a conflict or a refusal is reported and the import goes on.
function Try-Add($r, [string] $what) { if ($r.Status -ge 300 -and $r.Status -ne 409) { Write-Warning "${what}: $(Show $r 300)" } }
function Split-List([string] $text) { @($text -split '\|') | ForEach-Object { $_.Trim() } | Where-Object { $_ } }
function Get-Hash($value) {
    $bytes = [Text.Encoding]::UTF8.GetBytes(($value | ConvertTo-Json -Depth 10 -Compress))
    [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($bytes)).Replace('-', '')
}
$setting = @{}; foreach ($s in $M.Settings) { $setting[$s.key] = $s.value }
$PostKind = $setting.postKind

# ---------------------------------------------------------------- what earlier runs made
$state = if (Test-Path $statePath) { Get-Content $statePath -Raw -Encoding UTF8 | ConvertFrom-Json } else { [pscustomobject]@{ seeded = $false } }
function Get-Map([string] $name) {
    $map = @{}
    if ($state.$name) { foreach ($p in $state.$name.PSObject.Properties) { $map[$p.Name] = $p.Value } }
    $map
}
$mediaIds = Get-Map 'media'; $postIds = Get-Map 'posts'; $postHashes = Get-Map 'postHashes'; $fieldHashes = Get-Map 'fieldHashes'
function Set-State([string] $name, $value) { $state | Add-Member -NotePropertyName $name -NotePropertyValue $value -Force }
function Save-State {
    Set-State media ([pscustomobject]$mediaIds); Set-State posts ([pscustomobject]$postIds)
    Set-State postHashes ([pscustomobject]$postHashes); Set-State fieldHashes ([pscustomobject]$fieldHashes)
    $state | ConvertTo-Json -Depth 8 | Set-Content $statePath -Encoding UTF8
}

Step 'Accounts'
$people = @($M.Users | Where-Object { $_.tenant -eq 'alfajr' })
$subs = [ordered]@{}
foreach ($u in $people) {
    $k = if ($u.key -eq 'alfajr-admin') { 'admin' } else { $u.key }
    $t = Wait-Until { Token $k } "$k to sign in (a new account needs a restart of the demo)"
    $subs[$k] = (Get-Claims $t).sub
    if ($k -eq 'admin') { $issuer = (Get-Claims $t).iss }
    Api GET 'identity/me' -as $k | Out-Null
}
Set-State subs ([pscustomobject]$subs)

Step 'Newsroom, units and people'
$central = $Gateway + 'api/organization/'
$platformAdmin = Token platform
function Org([string] $method, [string] $path, $body = $null) { Send $method ($central + $path) $body -token $platformAdmin -AllowFailure }
$o = @($M.Organization)[0]
$org = (Wait-Until { $r = Org GET 'orgs'; if ($r.Status -eq 200) { [pscustomobject]@{ List = @($r.Json) } } } 'Organization').List | Where-Object key -eq $o.key
if (-not $org) { $org = (Ok (Org POST 'orgs' @{ key = $o.key; nameEn = $o.nameEn; nameAr = $o.nameAr }) 'organization').Json }
$orgPath = "orgs/$($org.id)"
$sectionIds = @{}; foreach ($s in $M.Sections) { $sectionIds[$s.key] = $s.id }
$units = @{}
foreach ($row in $M.Units) {
    $parent = if ($row.parent) { $units[$row.parent].id } else { $org.rootUnitId }
    $unit = @((Ok (Org GET "$orgPath/units") 'units').Json) | Where-Object { $_.parentId -eq $parent -and $_.nameEn -eq $row.nameEn } | Select-Object -First 1
    if (-not $unit) {
        $body = @{ parentId = $parent; typeKey = $row.type; nameEn = $row.nameEn; nameAr = $row.nameAr }
        if ($row.section) { $body.categories = @($sectionIds[$row.section]) }
        $unit = (Ok (Org POST "$orgPath/units" $body) "unit $($row.key)").Json
    }
    $units[$row.key] = $unit
}
$positions = @((Ok (Org GET "$orgPath/positions") 'positions').Json)
if (-not ($positions | Where-Object key -eq 'planning-moderator')) {
    Ok (Org POST "$orgPath/positions" @{ key = 'planning-moderator'; nameEn = $setting.planningPositionEn; nameAr = $setting.planningPositionAr; permissions = @('org.read', 'newsroom.moderate', 'newsroom.projects') }) 'planning position' | Out-Null
    $positions = @((Ok (Org GET "$orgPath/positions") 'positions').Json)
}
$joined = @(Split-List $state.joined)
foreach ($u in $people) {
    $k = if ($u.key -eq 'alfajr-admin') { 'admin' } else { $u.key }
    if ($joined -contains $k -or -not $u.units) { continue }
    $p = Org POST "$orgPath/persons" @{ issuer = $issuer; subject = $subs[$k]; displayName = $u.nameAr }
    if ($p.Status -ge 300) { Write-Warning "person ${k}: $(Show $p 300)"; continue }
    $primary = $true
    foreach ($unitKey in (Split-List $u.units)) {
        $body = @{ personId = $p.Json.id; unitId = $units[$unitKey].id; primary = $primary; from = [DateTimeOffset]::UtcNow.AddDays(-1).ToString('o') }
        $position = if ($u.position) { $positions | Where-Object key -eq $u.position | Select-Object -First 1 }
        if ($position) { $body.positionId = $position.id; $body.positionKey = $position.key }
        Try-Add (Org POST "$orgPath/memberships" $body) "membership of $k in $unitKey"
        $primary = $false
    }
    $joined += $k
}
Set-State joined ($joined -join '|')
if (-not (@((Ok (Org GET "$orgPath/seeds") 'seeds').Json) | Where-Object tenantId -eq 'alfajr')) {
    Ok (Org POST "$orgPath/seeds" @{ rootUnitId = $units.department.id; deploymentId = 'arabicdemo2'; tenantId = 'alfajr'; name = $o.nameEn; hosts = @('alfajr.localhost'); databaseServer = 'tenant-data'; databaseName = 'tenant-alfajr' }) 'tenant seed' | Out-Null
}
Wait-Until { (Api GET 'newsroom/projects').Status -eq 200 } 'NewsRoom' 600 | Out-Null
Wait-Until { (Api GET 'elsa/elsa/api/workflow-instances?page=0&pageSize=1').Status -eq 200 } 'the workflow engine' 600 | Out-Null
Wait-Until { $r = Api GET 'organization/local/units'; $r.Status -eq 200 -and @($r.Json | Where-Object { $_.id -in $units.econ.id, $units.sport.id }).Count -eq 2 } 'the units to reach the tenant' 240 | Out-Null

$pressIds = @{}; foreach ($p in $M.Presses) { $pressIds[$p.key] = $p.id }
$press = $pressIds.fajr; $sportPress = $pressIds.sportpress
$Cats = $sectionIds
foreach ($pair in @{ org = $org.id; local = $units.local.id; econ = $units.econ.id; sport = $units.sport.id; press = $press; sportPress = $sportPress; postKind = $PostKind }.GetEnumerator()) { Set-State $pair.Key $pair.Value }
Save-State

# A storage account kept by reset.ps1 goes back before any file is uploaded.
$keep = Join-Path $dataDir 'keep\storage.sql'
if (Test-Path $keep) {
    Step 'Storage account (kept from before the reset)'
    & (Join-Path $PSScriptRoot 'reset.ps1') -RestoreStorage
}

Step 'Presses, taxonomy terms and sections'
foreach ($p in $M.Presses) { Try-Add (Api POST 'content/presses' @{ id = $p.id; name = $p.name }) "press $($p.key)" }
Wait-Until { (Api GET 'taxonomies/schemes').Status -eq 200 } 'Taxonomies' 600 | Out-Null
$termIds = @{}
foreach ($group in ($M.Terms | Group-Object scheme)) {
    $r = Api GET "taxonomies/schemes/$($group.Name)"
    if ($r.Status -eq 404) { $r = Ok (Api POST 'taxonomies/schemes' @{ key = $group.Name; values = @{ name = (Get-Culture).TextInfo.ToTitleCase($group.Name); language = 'en' } }) "scheme $($group.Name)" }
    $scheme = $r.Json
    foreach ($row in $group.Group) {
        $term = @($scheme.terms) | Where-Object name -eq $row.nameEn | Select-Object -First 1
        if (-not $term) {
            $scheme = (Ok (Api POST "taxonomies/schemes/$($group.Name)/terms" @{ version = $scheme.version; values = @{ name = $row.nameEn } }) "term $($row.nameEn)").Json
            $term = @($scheme.terms) | Where-Object name -eq $row.nameEn | Select-Object -First 1
        }
        $termIds["$($group.Name):$($row.key)"] = [string]$term.id
    }
}
foreach ($s in $M.Sections) {
    Try-Add (Api POST 'content/categories' @{ id = $s.id; pressId = $pressIds[$s.press]; name = $s.nameEn; nameEn = $s.nameEn; nameAr = $s.nameAr; termId = $termIds["sections:$($s.key)"] }) "section $($s.key)"
}

Step 'Keyword vocabulary'
Wait-Until { (Api GET 'keywords/concepts?pageSize=1').Status -eq 200 } 'Keywords' 300 | Out-Null
$conceptIds = @{}
$have = (Ok (Api GET 'keywords/concepts?pageSize=100') 'concepts').Json
foreach ($c in @(if ($have.items) { $have.items } else { $have })) { if ($c.slug) { $conceptIds[$c.slug] = [string]$c.id } }
foreach ($c in $M.Keywords) {
    if ($conceptIds[$c.slug]) { continue }
    $labels = @(@{ language = 'en'; text = $c.en; kind = 'Preferred' }, @{ language = 'ar'; text = $c.ar; kind = 'Preferred' })
    foreach ($a in (Split-List $c.altEn)) { $labels += @{ language = 'en'; text = $a; kind = 'Alternate' } }
    foreach ($h in (Split-List $c.hiddenEn)) { $labels += @{ language = 'en'; text = $h; kind = 'Hidden' } }
    $body = @{ type = $c.type; slug = $c.slug; labels = $labels }
    if ($c.descriptionEn) { $body.description = $c.descriptionEn }
    $conceptIds[$c.slug] = [string](Ok (Api POST 'keywords/concepts' $body) "keyword $($c.slug)").Json.id
}
Write-Host "  $($conceptIds.Count) keywords"

Step 'Field types (schema.org mapping)'
Wait-Until { (Api GET 'dynamicfields/fields?pageSize=1').Status -eq 200 } 'Dynamic Fields' 600 | Out-Null
$starterKeys = @($M.Fields | Where-Object source -eq 'starter' | ForEach-Object key | Where-Object { (Api GET "dynamicfields/fields/$_").Status -eq 404 })
if ($starterKeys.Count) { Ok (Api POST 'dynamicfields/catalog/starter-fields/install' @{ keys = $starterKeys }) 'starter fields' | Out-Null }
$pending = @()
foreach ($row in $M.Fields) {
    $r = Api GET "dynamicfields/fields/$($row.key)"
    if ($r.Status -eq 404) {
        if (-not $row.draftJson) { Write-Warning "Field $($row.key) is not in the starter library and has no draftJson."; continue }
        $r = Ok (Api POST 'dynamicfields/fields' @{ key = $row.key; draft = ($row.draftJson | ConvertFrom-Json) }) "field $($row.key)"
        $fieldHashes[$row.key] = Get-Hash $row.draftJson
    }
    $field = $r.Json
    $draft = $field.draft
    $changed = $false
    if ($row.draftJson -and $fieldHashes[$row.key] -and $fieldHashes[$row.key] -ne (Get-Hash $row.draftJson)) { $draft = $row.draftJson | ConvertFrom-Json; $changed = $true }
    if ($row.draftJson) { $fieldHashes[$row.key] = Get-Hash $row.draftJson }
    $properties = @($draft.properties)
    foreach ($v in @($M.FieldValues | Where-Object field -eq $row.key)) {
        $p = $properties | Where-Object key -eq $v.key | Select-Object -First 1
        if (-not $p) {
            $properties += [pscustomobject]@{ key = $v.key; label = $v.label; kind = $v.kind; required = ($v.required -eq 'yes'); multiple = ($v.multiple -eq 'yes')
                schemaProperty = $v.schemaProperty; helpText = $v.help; maxLength = $(if ($v.maxLength) { [int]$v.maxLength }) }
            $changed = $true; continue
        }
        foreach ($pair in @(@('label', $v.label), @('required', ($v.required -eq 'yes')), @('schemaProperty', $v.schemaProperty), @('helpText', $v.help), @('maxLength', $(if ($v.maxLength) { [int]$v.maxLength })))) {
            $name = $pair[0]; $wanted = $pair[1]
            if ("$($p.$name)" -cne "$($wanted)") { $p | Add-Member -NotePropertyName $name -NotePropertyValue $(if ([string]$wanted -eq '') { $null } else { $wanted }) -Force; $changed = $true }
        }
    }
    if ($changed) {
        $draft | Add-Member -NotePropertyName properties -NotePropertyValue $properties -Force
        $field = (Ok (Api PUT "dynamicfields/fields/$($row.key)/draft" @{ version = $field.version; draft = $draft }) "field $($row.key) draft").Json
    }
    if ($changed -or -not $field.latestVersion) { $pending += $row.key }
}
# Children are published before the fields that hold them: go round until nothing more publishes.
for ($pass = 1; $pass -le 4 -and $pending.Count; $pass++) {
    $next = @()
    foreach ($key in $pending) {
        $version = (Api GET "dynamicfields/fields/$key").Json.version
        $r = Api POST "dynamicfields/fields/$key/publish" @{ version = $version }
        if ($r.Status -ge 300) { $next += $key; if ($pass -eq 4) { Write-Warning "publishing ${key}: $(Show $r 400)" } }
    }
    $pending = $next
}
# A parent keeps the child versions it was published with: publish again any field that holds an older one.
for ($pass = 1; $pass -le 4; $pass++) {
    $latest = @{}; $fields = @{}
    foreach ($row in $M.Fields) { $f = (Api GET "dynamicfields/fields/$($row.key)").Json; if ($f.latestVersion) { $latest[$row.key] = [int]$f.latestVersion; $fields[$row.key] = $f } }
    $stale = @(foreach ($key in $fields.Keys) {
            $published = (Api GET "dynamicfields/fields/$key/versions/$($latest[$key])").Json.field
            if (@($published.children | Where-Object { $_.fieldKey -and $latest[$_.fieldKey] -and [int]$_.version -lt $latest[$_.fieldKey] }).Count) { $key }
        })
    if (-not $stale.Count) { break }
    foreach ($key in $stale) { Try-Add (Api POST "dynamicfields/fields/$key/publish" @{ version = $fields[$key].version }) "publishing $key" }
}
$schema = @{}
foreach ($row in $M.Fields) { $f = (Api GET "dynamicfields/fields/$($row.key)").Json; if ($f.latestVersion) { $schema[$row.key] = [pscustomobject]@{ Version = $f.latestVersion; Properties = @($f.draft.properties) } } }
Wait-Until { (Api GET 'content/kinds').Text -like "*$PostKind*" } 'Content to list the story type' 240 | Out-Null
Write-Host "  $($schema.Count) field types published"
Save-State

Step 'Rights, shift roles, processing times and workflows'
& (Join-Path $PSScriptRoot 'service-grants.ps1')
Try-Add (Api POST 'shifts/roles' @{ key = 'writer'; nameEn = 'Writer'; nameAr = ([string]::Join('', [char[]](0x643, 0x627, 0x62A, 0x628))); permissions = @('content.author'); isLead = $false }) 'writer role'
Try-Add (Api POST 'shifts/roles' @{ key = 'reviewer'; nameEn = $setting.reviewerRoleEn; nameAr = $setting.reviewerRoleAr; permissions = @('content.review', 'content.richtext.full'); isLead = $false }) 'reviewer role'
function Grant([string] $who, [string] $permission, [string] $scope = 'tenant') {
    $held = @((Api GET "identity/grants?userId=$($subs[$who])").Json)
    if ($held | Where-Object { $_.permission -eq $permission -and $_.scope -eq $scope }) { return }
    Try-Add (Api POST 'identity/grants' @{ userId = $subs[$who]; permission = $permission; scope = $scope }) "$permission for $who"
}
foreach ($p in 'workflow.view', 'workflow.design', 'workflow.run', 'newsroom.manage', 'content.return') { Grant sportlead $p "press:$sportPress" }
Grant manager 'org.read'
foreach ($k in 'writer', 'editor', 'desk', 'reviewer') { Grant $k 'shifts.view' }
foreach ($g in @(@('admin', 'widgets.read'), @('admin', 'widgets.manage'), @('admin', 'widgets.place'), @('designer', 'widgets.place'), @('designer', 'widgets.read'))) { Grant $g[0] $g[1] }
# Social: the tenant's administrator runs the accounts, posting and settings (never social.workflow.command: that is the workflow's own).
foreach ($p in 'social.accounts.manage', 'social.publish', 'social.analytics.read', 'social.rules.manage', 'social.posts.approve', 'social.stats.read', 'social.settings.read', 'social.settings.manage') { Grant admin $p }
foreach ($p in $M.Presses) { Try-Add (Api PUT "content/presses/$($p.id)/processing-time" @{ minutes = [int]$p.processingMinutes }) "processing time $($p.key)" }
if (-not $state.seeded) {
    Try-Add (Api POST 'newsroom/routing-rules' @{ contentKind = 'block.text'; unitId = $units.local.id }) 'routing rule'
    Try-Add (Api PUT "content/presses/$press/sections/$($units.local.id)/processing-time" @{ minutes = 4320 } -as manager) 'local processing time'
    Try-Add (Api PUT "content/presses/$sportPress/sections/$($units.sport.id)/processing-time" @{ minutes = 1 } -as sportlead) 'sport processing time'
}
if (-not $state.workflows) {
    $shippedFile = Join-Path $root 'Module.Elsa\src\WebApi.Modules.Elsa.Infrastructure\Shipped\Workflows\newsroom-run-post-v1.json'
    $shipped = Get-Content $shippedFile -Raw -Encoding UTF8 | ConvertFrom-Json
    $copy = @{ definitionId = 'sport-run-post'; name = 'Sport post (decisions)'; root = $shipped.root; customProperties = @{ 'softsquare.press' = $sportPress } }
    Try-Add (Api POST 'elsa/elsa/api/workflow-definitions' @{ model = $copy; publish = $true }) 'sport press workflow'
    function Add-PostWorkflow($key, $definition, [int] $version, $pressId) {
        $body = @{ postKind = $PostKind; pressId = $pressId; definitionId = $definition; definitionVersion = $version; name = $setting["workflow.$key.en"]; nameAr = $setting["workflow.$key.ar"]; isDefault = $true }
        (Ok (Api POST 'newsroom/post-workflows' $body) "post workflow $key").Json.id
    }
    Set-State workflows ([pscustomobject]@{
        classic = Add-PostWorkflow 'classic' 'newsroom-post' 2 $null
        decisions = Add-PostWorkflow 'decisions' 'newsroom-run-post' 1 $press
        sport = Add-PostWorkflow 'sport' 'sport-run-post' 1 $sportPress })
    Save-State
}

if (-not $state.seeded) { Step 'The team goes on shift'; Save-State; & (Join-Path $PSScriptRoot 'shift.ps1'); $state = Get-Content $statePath -Raw -Encoding UTF8 | ConvertFrom-Json }

Step 'Pictures'
$imageDir = Join-Path $dataDir 'img'
& (Join-Path $PSScriptRoot 'images.ps1') -OutDir $imageDir
$folderId = $state.pictureFolder
if (-not $folderId) {
    $roots = (Ok (Api GET 'storage/roots') 'storage').Json
    $folder = (Ok (Api POST 'storage/folders' @{ parentId = $roots.files.id; name = 'Published pictures' }) 'picture folder').Json
    Ok (Api PUT "storage/items/$($folder.id)/sharing/public" @{ public = $true }) 'public folder' | Out-Null
    $folderId = $folder.id; Set-State pictureFolder $folderId
}
foreach ($picture in $M.Media) {
    if ($mediaIds[$picture.key]) { continue }
    $file = if ($picture.file) { Join-Path $PSScriptRoot "data\media\$($picture.file)" } else { Join-Path $imageDir "$($picture.art).png" }
    if (-not (Test-Path -LiteralPath $file)) { Write-Warning "Picture $($picture.key): $file is not there."; continue }
    $type = if ($file -match '\.jpe?g$') { 'image/jpeg' } elseif ($file -match '\.webp$') { 'image/webp' } else { 'image/png' }
    $up = (Ok (Api POST 'storage/uploads' @{ folderId = $folderId; name = (Split-Path $file -Leaf); size = (Get-Item -LiteralPath $file).Length; contentType = $type }) "upload $($picture.key)").Json
    $code = & curl.exe -s -o NUL -w "%{http_code}" -X PUT -H "Authorization: Bearer $(Token admin)" -H 'X-Tenant: alfajr' -F "chunk=@$file;type=$type" "$($Gateway)api/storage/uploads/$($up.id)/chunks?offset=0"
    if ([int]$code -ge 300) { throw "Uploading $file failed ($code)." }
    $mediaIds[$picture.key] = [string](Ok (Api POST "storage/uploads/$($up.id)/complete") 'upload complete').Json.id
    Save-State
}

Step 'Posts'
function Get-Cell($row, [string] $name) { [string]$row.$name }
function ConvertTo-Value($property, [string] $text) {
    $many = [bool]$property.multiple
    $items = if ($many -or $property.kind -eq 'Keyword') { Split-List $text } else { , @($text) }
    $out = @(foreach ($item in $items) {
            switch ($property.kind) {
                'Asset' { $mediaIds[$item] }
                'Keyword' { $conceptIds[$item] }
                'Term' { $termIds[$item] }
                'Boolean' { $item -eq 'yes' }
                'Integer' { [int]$item }
                'Decimal' { [double]::Parse($item, [Globalization.CultureInfo]::InvariantCulture) }
                'Date' { if ($item -match '^-?\d+$') { [DateTime]::UtcNow.AddDays([int]$item).ToString('yyyy-MM-dd') } else { $item } }
                'RichText' {
                    $e = { param($x) [Net.WebUtility]::HtmlEncode($x) }
                    if ($item.StartsWith('<')) { $item }
                    elseif ($item.Contains('|')) { '<ol>' + ((Split-List $item | ForEach-Object { "<li>$(& $e $_)</li>" }) -join '') + '</ol>' }
                    else { "<p>$(& $e $item)</p>" }
                }
                default { $item }
            }
        }) | Where-Object { $null -ne $_ }
    if ($many) { return , @($out) }
    @($out)[0]
}
# The values of one row for a field type: columns named after the value (key, or key_en); key_ar is the translation.
function Get-Values([string] $fieldKey, $row, [string] $suffix) {
    $values = @{}
    foreach ($p in $schema[$fieldKey].Properties) {
        $text = Get-Cell $row "$($p.key)$suffix"
        if (-not $text -and $suffix -eq '_en') { $text = Get-Cell $row $p.key }
        if (-not $text) { continue }
        $value = ConvertTo-Value $p $text
        if ($null -ne $value) { $values[$p.key] = $value }
    }
    $values
}
function New-Node([string] $id, [string] $fieldKey, $content, $children) {
    @{ nodeId = $id; postKind = $fieldKey; schemaId = $fieldKey; schemaVersion = $schema[$fieldKey].Version; content = $content; style = @{}; children = @($children) }
}
function Get-Children($slug, [string] $parent) {
    , @(foreach ($b in @($M.Blocks | Where-Object { $_.post -eq $slug -and [string]$_.parent -eq $parent })) {
            New-Node "$($b.block)" $b.type (Get-Values $b.type $b '_en') (Get-Children $slug $b.block)
        })
}
function Get-Post($id, $as = 'admin') { (Ok (Api GET "content/posts/$id" -as $as) "read post $id").Json }
function Invoke-Post($id, [string] $action, [string] $as = 'admin', $extra = @{}) {
    $body = @{ version = (Get-Post $id).version }
    foreach ($key in $extra.Keys) { $body[$key] = $extra[$key] }
    Ok (Api POST "content/posts/$id/$action" $body -as $as) "$action post $id" | Out-Null
}
$designs = @{
    'corniche-festival' = @('Picture-led story', 'Big picture first, then summary, byline, date and text.', $true, 'خبر بصورة رئيسية', 'صورة كبيرة أولاً ثم الملخص والكاتب والتاريخ والنص.', @('أخبار', 'صورة'))
    'library-late-hours' = @('Text-first brief', 'Summary and text first; the picture follows.', $false, 'خبر موجز يبدأ بالنص', 'الملخص والنص أولاً ثم الصورة.', @('أخبار', 'موجز'))
    'electric-ferries' = @('Transport report', 'Picture, summary, byline, date and text.', $false, 'تقرير المدينة والنقل', 'صورة وملخص ثم الكاتب والتاريخ والنص.', @('محليات', 'تقرير'))
    'youth-football-final' = @('Sport result', 'Picture, summary, byline, date and text.', $false, 'نتيجة مباراة', 'صورة وملخص النتيجة ثم تفاصيل المباراة.', @('رياضة', 'صورة'))
}
$publicStories = @(); $failed = @()
foreach ($row in $M.Posts) {
    try {
        $slug = $row.slug
        $hash = Get-Hash @($row, @($M.Blocks | Where-Object post -eq $slug), $schema[$row.kind].Version)
        $id = $postIds[$slug]
        if (-not $id -or $postHashes[$slug] -ne $hash) {
            $content = Get-Values $row.kind $row '_en'
            $known = @($schema[$row.kind].Properties | ForEach-Object key)
            if ($known -contains 'datePublished') { $content.datePublished = [DateTimeOffset]::UtcNow.AddDays(-[int]$row.daysAgo).ToString('o') }
            if ($known -contains 'section') { $content.section = $termIds["sections:$($row.section)"] }
            $body = New-Node 'body1' 'block.body' @{} (Get-Children $slug '')
            $document = @{ schemaId = $row.kind; schemaVersion = $schema[$row.kind].Version; style = @{}; content = $content; children = @($body) }
            if (-not $id) {
                $post = (Ok (Api POST 'content/posts' @{ categoryId = $Cats[$row.section]; title = $row.headline_en; postKind = $row.kind; body = $row.description_en; document = $document }) "post $slug").Json
                $id = $post.id; $postIds[$slug] = $id; Save-State
                Ok (Api PUT "content/posts/$id/slugs" @{ version = (Get-Post $id).version; slugs = @{ en = $slug } }) "address $slug" | Out-Null
            }
            else { Ok (Api PUT "content/posts/$id" @{ version = (Get-Post $id).version; title = $row.headline_en; body = $row.description_en; document = $document }) "update $slug" | Out-Null }

            $nodes = @{}
            $translate = @(@{ Id = '$root'; Field = $row.kind; Row = $row }) + @($M.Blocks | Where-Object post -eq $slug | ForEach-Object { @{ Id = "$($_.block)"; Field = $_.type; Row = $_ } })
            foreach ($t in $translate) {
                $ar = Get-Values $t.Field $t.Row '_ar'
                if (-not $ar.Count) { continue }
                $node = @{}; foreach ($key in $ar.Keys) { $node[$key] = @{ value = $ar[$key]; sourceHash = 'demo' } }
                $nodes[$t.Id] = $node
            }
            $tr = Api PUT "content/posts/$id/translations/ar" @{ version = (Get-Post $id).version; nodes = $nodes }
            if ($tr.Status -ge 300) { Write-Warning "Arabic of ${slug}: $(Show $tr 500)" }

            if ($row.state -eq 'published') {
                foreach ($step in 'submit', 'accept', 'assign', 'approve', 'publish') {
                    $now = Get-Post $id
                    if ($now.actions.$step) {
                        $extra = @{}; if ($step -eq 'assign') { $extra.assigneeId = $subs.admin }
                        Invoke-Post $id $step 'admin' $extra
                    }
                }
                if ((Get-Post $id).state -ne 'Published') { throw "it stopped at $((Get-Post $id).state)" }
            }
            $postHashes[$slug] = $hash; Save-State
            Write-Host "  $($row.kind): $slug"
        }
        if ($designs[$slug] -and -not $state.seeded) {
            try {
                $design = Api GET "contentdesigner/posts/$id/design"
                if ($design.Status -eq 404) { $design = Ok (Api POST "contentdesigner/posts/$id/design" @{}) 'open design' }
                $mobile = $design.Json.draft.mobile
                $list = @($mobile.placements | Where-Object { $_.part -notin 'body', 'prop:image', 'prop:description', 'prop:author', 'prop:datePublished' })
                $n = $list.Count
                $order = if ($slug -eq 'library-late-hours') { 'prop:description', 'body', 'prop:image', 'prop:author', 'prop:datePublished' } else { 'prop:image', 'prop:description', 'prop:author', 'prop:datePublished', 'body' }
                foreach ($part in $order) { $list += @{ part = $part; regionId = 'main'; order = $n; hidden = $false; tokens = @{} }; $n++ }
                $mobile.placements = $list
                Ok (Api PUT "contentdesigner/posts/$id/design/views/mobile" @{ version = $design.Json.version; design = $mobile }) 'arrange design' | Out-Null
                $design = Ok (Api GET "contentdesigner/posts/$id/design") 'read design'
                Ok (Api POST "contentdesigner/posts/$id/design/publish" @{ version = $design.Json.version }) 'publish design' | Out-Null
                $t = $designs[$slug]
                Try-Add (Api POST "contentdesigner/posts/$id/design/save-as-template" @{ name = $t[0]; description = $t[1]; makeDefault = $t[2]; nameAr = $t[3]; descriptionAr = $t[4]; tags = $t[5] }) "template $($t[0])"
            } catch { Write-Warning "Design of $slug was skipped: $($_.Exception.Message)" }
        }
        # A public page gets the post's full schema.org markup only with a published design: give the others the default one.
        if ($row.state -eq 'published' -and -not $designs[$slug]) {
            $design = Api GET "contentdesigner/posts/$id/design"
            if ($design.Status -eq 404) {
                $design = Api POST "contentdesigner/posts/$id/design" @{}
                if ($design.Status -lt 300) { Try-Add (Api POST "contentdesigner/posts/$id/design/publish" @{ version = $design.Json.version }) "design of $slug" }
            }
        }
        if ($row.cornerstone -eq 'yes') {
            # Search and SEO learn of a publication a moment later.
            for ($try = 1; $try -le 6; $try++) { $r = Api PUT "seo/cornerstones/$id" @{}; if ($r.Status -ne 404) { break }; Start-Sleep -Seconds 5 }
            Try-Add $r "cornerstone $slug"
        }
        $publicStories += [pscustomobject]@{ title = $row.headline_en; titleAr = $row.headline_ar; slug = $slug; postId = $id }
    }
    catch { $failed += $row.slug; Write-Warning "Post $($row.slug): $($_.Exception.Message)" }
}
Set-State publicStories $publicStories
foreach ($r in $M.Redirects) { Try-Add (Api POST 'seo/redirects' @{ from = $r.from; to = $r.to; status = [int]$r.status; note = $r.note }) "redirect $($r.from)" }
Save-State

if (-not $state.files) {
    Step 'Shared files (Storage)'
    & (Join-Path $PSScriptRoot 'seed-files.ps1') -ImageDir $imageDir -Subs $subs
    Set-State files $true; Save-State
}

Step 'Newsroom work'
$workflows = $state.workflows
$unitOf = @{ local = $units.local.id; econ = $units.econ.id; sport = $units.sport.id }
$done = @(Split-List $state.work)
function New-Proposal($item) {
    $r = Ok (Api POST 'newsroom/proposals' @{ unitId = $unitOf[$item.section]; values = @{ title = $item.title; body = $item.summary }; suggestedCategories = @($Cats[$item.section]) } -as reporter) "proposal $($item.title)"
    (Ok (Api POST "newsroom/proposals/$($r.Json.id)/submit" @{ version = $r.Json.version } -as reporter) 'submit proposal').Json
}
function Get-Project([string] $title) { @((Ok (Api GET 'newsroom/projects?pageSize=50') 'projects').Json.items) | Where-Object title -eq $title | Select-Object -First 1 }
function Wait-Project([string] $title, [string] $wanted) { Wait-Until { $p = Get-Project $title; if ($p -and $p.state -eq $wanted) { $p } } "'$title' to become $wanted" 240 }
function Get-Item2($id, $as = 'writer') { (Api GET "content/contents/$id" -as $as).Json }
function Invoke-Item($id, [string] $action, [string] $as) {
    $now = Get-Item2 $id 'desk'
    Ok (Api POST "content/contents/$id/act" @{ action = $action; version = $now.version } -as $as) "$action content" | Out-Null
}
function Approve-Proposal($proposal, [string] $section, [int] $workflowId) {
    $fresh = (Ok (Api GET "newsroom/proposals/$($proposal.id)" -as moderator) 'read proposal').Json
    $line = @{ postKind = $PostKind; sectionId = $unitOf[$section]; categories = @($Cats[$section]); workflowId = $workflowId }
    Ok (Api POST "newsroom/proposals/$($proposal.id)/approve" @{ version = $fresh.version; projects = @($line) } -as moderator) 'approve proposal' | Out-Null
}
function Wait-DraftPost([string] $title, [string] $summary) {
    $x = Wait-Until { $x = Get-Project $title; if ($x.postId) { $x } } 'the draft post'
    if ($summary) {
        $post = Get-Post $x.postId 'moderator'
        Ok (Api PUT "content/posts/$($x.postId)/root" @{ version = $post.version; fieldVersion = $schema[$PostKind].Version; content = @{ headline = $title; description = $summary } } -as moderator) 'story summary' | Out-Null
    }
    $x
}
function Add-Content2([int] $postId, [string] $section, [string] $text) {
    $node = New-Node 'text1' 'block.text' @{ text = $text } @()
    (Ok (Api POST 'content/contents' @{ categoryId = $Cats[$section]; values = $node; postId = $postId; postVersion = (Get-Post $postId).version } -as moderator) 'content item').Json
}
$projects = @($state.projects | Where-Object { $_ }); $runs = [ordered]@{}; foreach ($x in @($state.runs | Where-Object { $_ })) { $runs[$x.key] = $x }
function Complete-Work([string] $title) { $script:done += $title; Set-State work ($script:done -join '|'); Set-State projects $script:projects; Set-State runs @($script:runs.Values); Save-State }

foreach ($item in @($M.Newsroom | Where-Object kind -eq 'newsroom')) {
    if ($done -contains $item.title) { continue }
    Write-Host "  $($item.title) -> $($item.stage)"
    Approve-Proposal (New-Proposal $item) 'local' $workflows.classic
    $project = Wait-Project $item.title 'InProduction'
    $postId = (Wait-DraftPost $item.title $item.summary).postId
    $content = Add-Content2 $postId $item.section $item.text
    Wait-Until { $c = Get-Item2 $content.id; $c.stage -eq 'assigned' -and $c.assigneeId -eq $subs.writer } 'the workflow to assign the writer' 240 | Out-Null
    $projects += [pscustomobject]@{ key = $item.stage; title = $item.title; projectId = $project.id; postId = $postId; contentId = $content.id; publicId = (Get-Post $postId).publicId }
    if ($item.stage -ne 'writing') {
        Invoke-Item $content.id 'start' 'writer'
        Invoke-Item $content.id 'submit' 'writer'
        if ($item.stage -ne 'review') {
            Invoke-Item $content.id 'review' 'desk'
            Invoke-Item $content.id 'accept' 'desk'
            Wait-Project $item.title 'ReadyForDesk' | Out-Null
            Invoke-Post $postId 'submit' 'moderator'
            Wait-Until { $x = Get-Post $postId; $x.state -eq 'InReview' -and $x.assigneeId -eq $subs.editor } 'the workflow to assign the reviewer' 240 | Out-Null
            Invoke-Post $postId 'approve' 'editor'
            Start-Sleep -Seconds 5
            if ($item.stage -eq 'scheduled') { Invoke-Post $postId 'schedule' 'desk' @{ publishAt = [DateTimeOffset]::UtcNow.AddDays(5).ToString('o') }; Wait-Project $item.title 'Scheduled' | Out-Null }
            elseif ($item.stage -eq 'published') { Invoke-Post $postId 'publish' 'desk'; Wait-Project $item.title 'Published' | Out-Null }
        }
    }
    Complete-Work $item.title
}
foreach ($item in @($M.Newsroom | Where-Object kind -eq 'queue')) {
    if ($done -contains $item.title) { continue }
    New-Proposal $item | Out-Null; Write-Host "  $($item.title) -> waiting for moderation"
    Complete-Work $item.title
}

if (-not $state.seeded) {
    Step 'Workflow runs with decisions'
    foreach ($item in @($M.Newsroom | Where-Object kind -eq 'flow')) {
        if ($runs[$item.stage]) { continue }
        Approve-Proposal (New-Proposal $item) 'local' $workflows.decisions
        $project = Wait-DraftPost $item.title $item.summary
        $content = Add-Content2 $project.postId 'local' $item.text
        $runs[$item.stage] = [pscustomobject]@{ key = $item.stage; title = $item.title; projectId = $project.id; postId = $project.postId; contentId = $content.id; publicId = (Get-Post $project.postId).publicId }
        Complete-Work $item.title
    }
    foreach ($late in @($M.Newsroom | Where-Object kind -eq 'overdue')) {
        if ($runs['overdue']) { continue }
        Approve-Proposal (New-Proposal $late) 'sport' $workflows.sport
        $project = Wait-DraftPost $late.title $late.summary
        $runs['overdue'] = [pscustomobject]@{ key = 'overdue'; title = $late.title; projectId = $project.id; postId = $project.postId; contentId = $null; publicId = (Get-Post $project.postId).publicId }
        Complete-Work $late.title
    }
    # Content's per-tenant workflow switch is off by default; a run workflow waits at its first step while it is off.
    Ok (Api PUT 'content/workflow-settings' @{ commandsOnly = $true }) 'workflow switch' | Out-Null
    function Get-Decision([string] $as, [string] $title) {
        @((Api GET 'my-work?take=200' -as $as).Json.items) | Where-Object { $_.item.type -eq 'decision' -and $_.title -like "*$title*" } | Select-Object -First 1
    }
    function Wait-Decision([string] $as, [string] $title) { Wait-Until { Get-Decision $as $title } "a decision task for $as on '$title'" 300 }
    foreach ($key in 'locked', 'decision', 'approve') {
        $run = $runs[$key]
        if (-not $run) { continue }
        Write-Host "  $($run.title) -> $key"
        Wait-Until { $c = Get-Item2 $run.contentId; $c.stage -eq 'assigned' -and $c.assigneeId -eq $subs.writer } 'the run to give the content to the writer' 300 | Out-Null
        Invoke-Item $run.contentId 'start' 'writer'
        if ($key -eq 'locked') {
            $l = Ok (Api POST "content/contents/$($run.contentId)/lock" @{ postId = $run.postId } -as writer) 'content lock'
            if (-not $l.Json.applies) { throw "The lock does not apply: $($l.Text)" }
            Set-State locked ([pscustomobject]@{ contentId = $run.contentId; postId = $run.postId }); Save-State
            continue
        }
        Invoke-Item $run.contentId 'submit' 'writer'
        Invoke-Item $run.contentId 'review' 'desk'
        Invoke-Item $run.contentId 'accept' 'desk'
        $handIn = Wait-Decision 'moderator' $run.title
        if ($key -eq 'approve') {
            Ok (Api POST "elsa/decisions/$($handIn.item.id)/answer" @{ choice = 'hand-in' } -as moderator) 'hand in' | Out-Null
            Wait-Until { $x = Get-Post $run.postId; $x.state -eq 'InReview' -and $x.assigneeId -eq $subs.reviewer } 'the run to assign the reviewer' 300 | Out-Null
            Wait-Decision 'reviewer' $run.title | Out-Null
        }
    }
    if ($runs['overdue']) { Wait-Decision 'moderator' $runs['overdue'].title | Out-Null }
}

$first = -not $state.seeded
Set-State seeded $true
Save-State
if ($first) {
    Step 'Other modules (Readers, Archiving, Search)'
    & (Join-Path $PSScriptRoot 'seed-extras.ps1')
}
else {
    Step 'Updating the readers export and the search index'
    foreach ($s in $publicStories) { Try-Add (Api POST "readers/posts/$($s.postId)/export") "export $($s.slug)" }
    Try-Add (Api POST 'search/reindex' @{}) 'reindex'
}
if ($failed.Count) { Write-Warning "Posts not imported: $($failed -join ', ')" } else { Step 'Import done' }
