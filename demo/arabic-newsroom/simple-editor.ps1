# Adds one simple editor to a running, seeded demo (DEVELOPMENT ONLY): a person who writes and sends but does not publish,
# with a draft, a post that came back with a reason, one waiting for review, one published, and two tasks. The person
# opens on "My desk" (contents/desk). Safe to run again: it adds only what is missing. Run through demo.ps1 simple-editor.
. (Join-Path $PSScriptRoot 'common.ps1')
if (-not $S -or -not $S.subs) { throw 'The demo is not seeded yet: run demo.ps1 start first.' }
# The editor who reviews has the right to only while on shift.
& (Join-Path $PSScriptRoot 'shift.ps1')
$S = Get-Content $statePath -Raw -Encoding UTF8 | ConvertFrom-Json
$P = Get-Content (Join-Path $PSScriptRoot 'simple-editor.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$who = $P.key
function Ok($r, [string] $what) { if ($r.Status -ge 300) { throw "$what failed: $(Show $r 900)" }; return $r }
function Keep { $S | ConvertTo-Json -Depth 12 | Set-Content $statePath -Encoding UTF8 }
# Gives a new account the demo password, through the set-password link its invitation made.
function Set-DemoPassword([string] $link) {
    New-Client
    $page = Send GET $link
    $form = @{ Password = $extraPw; ConfirmPassword = $extraPw }
    foreach ($name in 'UserId', 'Token', 'Reset', '__RequestVerificationToken') {
        $tag = [regex]::Match($page.Text, "<input[^>]*name=`"$name`"[^>]*>").Value
        $form[$name] = [System.Net.WebUtility]::HtmlDecode([regex]::Match($tag, 'value="([^"]*)"').Groups[1].Value)
    }
    $answer = Send POST $link $form -Form
    if ($answer.Status -eq 200 -and $answer.Text -match 'id-error') { throw 'The identity service refused the demo password.' }
}
# Signs the new person in and accepts the invitation, as they would on the identity service's invitations page.
function Approve-Invitation([string] $email) {
    New-Client
    $url = "$($Identity)Account/Invitations"
    $antiforgery = { param($page) [regex]::Match($page.Text, 'name="__RequestVerificationToken" type="hidden" value="([^"]+)"').Groups[1].Value }
    $login = "$($Identity)Account/Login?ReturnUrl=%2FAccount%2FInvitations"
    $page = Send GET $login
    $answer = Send POST $login @{ Email = $email; Password = $extraPw; ReturnUrl = '/Account/Invitations'; __RequestVerificationToken = (& $antiforgery $page) } -Form
    if ($answer.Status -lt 300) { throw "Signing in as $email failed." }
    $page = Send GET $url
    Send POST $url @{ tenant = 'alfajr'; __RequestVerificationToken = (& $antiforgery $page) } -Form | Out-Null
}
if (-not $S.simpleEditor) { $S | Add-Member -NotePropertyName simpleEditor -NotePropertyValue ([pscustomobject]@{ made = [pscustomobject]@{} }) }
$made = $S.simpleEditor.made

# The account: invited like any new colleague, and given the demo password through its own set-password link.
$platform = Token platform
$members = "$($Identity)api/admin/tenants/alfajr/members"
$list = Send GET $members -token $platform
$member = @($list.Json) | Where-Object { $_.email -eq $P.email } | Select-Object -First 1
if (-not $member) {
    $invited = (Send POST $members @{ email = $P.email; role = 'member'; displayName = $P.nameAr; jobTitle = $P.jobTitle } -token $platform).Json
    if (-not $invited.newAccount) { throw "$($P.email) already has an account in another organisation." }
    Set-DemoPassword $invited.setPasswordLink.url
    $member = [pscustomobject]@{ userId = $invited.userId; status = 'Invited' }
    Write-Host "$($P.nameAr) ($($P.email)) was added."
}
if ($member.status -eq 'Invited') { Approve-Invitation $P.email }
$sub = (Get-Claims (Token $who)).sub
$S.subs | Add-Member -NotePropertyName $who -NotePropertyValue $sub -Force
Api GET 'identity/me' -as $who | Out-Null
Keep

# What a simple editor needs, and nothing that adds other work to the menu. Arranging is given press by press.
$grants = @(@('content.author', 'tenant'), @('dynamicfields.read', 'tenant'), @('org.read', 'tenant'), @('storage.access', 'tenant'),
    @('keywords.read', 'tenant'), @('shifts.view', 'tenant'), @('contentdesigner.read', 'tenant'), @('contentdesigner.arrange', "press:$($S.press)"), @('contentdesigner.arrange', "press:$($S.sportPress)"))
$held = @((Ok (Api GET "identity/grants?userId=$sub") 'grants').Json)
foreach ($g in $grants) {
    if ($held | Where-Object { $_.permission -eq $g[0] -and $_.scope -eq $g[1] }) { continue }
    Ok (Api POST 'identity/grants' @{ userId = $sub; permission = $g[0]; scope = $g[1] }) $g[0] | Out-Null
}
# Pictures go where they can be published: the picker opens this folder first.
if ($S.pictureFolder) { Ok (Api POST "storage/items/$($S.pictureFolder)/sharing/people" @{ userIds = @($sub); access = 'Edit' }) 'the picture folder' | Out-Null }

function Get-Post($id, $as = $who) { (Ok (Api GET "content/posts/$id" -as $as) "read post $id").Json }
function Step($id, [string] $action, [string] $as, $extra = @{}) {
    $body = @{ version = (Get-Post $id 'admin').version }
    foreach ($key in $extra.Keys) { $body[$key] = $extra[$key] }
    Ok (Api POST "content/posts/$id/$action" $body -as $as) "$action post $id" | Out-Null
}
$sections = @{ local = '7b0f3f6e-0c1a-4a52-9d8e-1f0000000001'; econ = '7b0f3f6e-0c1a-4a52-9d8e-1f0000000002'; sport = '7b0f3f6e-0c1a-4a52-9d8e-1f0000000003' }
# The kinds' newest versions: a post pins the version it is written with.
$version = @{}
foreach ($key in @('block.text')) { $version[$key] = (Ok (Api GET "dynamicfields/fields/$key") $key).Json.latestVersion }
function New-Node([string] $id, [string] $field, $content, $children) {
    @{ nodeId = $id; postKind = $field; schemaId = $field; schemaVersion = $version[$field]; content = $content; style = @{}; children = @($children) }
}

$goal = @{ draft = 'Draft'; returned = 'Returned'; sent = 'InReview'; published = 'Published' }
foreach ($x in $P.posts) {
    $id = $made.($x.key)
    if (-not $id) {
        # As in "New post": a title, a category and a kind. The author and the date are filled in by Content.
        $post = (Ok (Api POST 'content/posts' @{ categoryId = $sections[$x.section]; title = $x.title; postKind = $S.postKind } -as $who) "post $($x.key)").Json
        $id = $post.id
        $doc = $post.document
        $doc.content | Add-Member -NotePropertyName description -NotePropertyValue $x.summary -Force
        $doc | Add-Member -NotePropertyName children -NotePropertyValue @(New-Node 'text1' 'block.text' @{ text = $x.text } @()) -Force
        Ok (Api PUT "content/posts/$id" @{ version = $post.version; title = $x.title; body = $x.summary; document = $doc } -as $who) "write $($x.key)" | Out-Null
        $made | Add-Member -NotePropertyName $x.key -NotePropertyValue $id; Keep
    }
    # On to where the example should stand. A post somebody has moved on since is left as it is.
    if ($S.simpleEditor.ready -contains $x.key) { continue }
    if ($x.until -ne 'draft' -and (Get-Post $id).state -eq 'Draft') { Step $id 'submit' $who }
    if ($x.until -eq 'returned' -and (Get-Post $id).state -eq 'Submitted') { Step $id 'return' 'admin' @{ reason = $x.reason } }
    if ($x.until -in 'sent', 'published') {
        $reviewer = if ($x.until -eq 'sent') { $S.subs.editor } else { $S.subs.admin }
        foreach ($action in 'accept', 'assign', 'approve', 'publish') {
            $now = Get-Post $id 'admin'
            if ($now.state -eq $goal[$x.until]) { break }
            if ($now.actions.$action) { Step $id $action 'admin' $(if ($action -eq 'assign') { @{ assigneeId = $reviewer } } else { @{} }) }
        }
    }
    $state = (Get-Post $id 'admin').state
    if ($state -ne $goal[$x.until]) { throw "Post $id ($($x.key)) stopped at $state." }
    $S.simpleEditor | Add-Member -NotePropertyName ready -NotePropertyValue (@($S.simpleEditor.ready | Where-Object { $_ }) + $x.key) -Force; Keep
    Write-Host "post $($x.key): $id, $state"
}
# Kinds whose name is not Arabic yet get one, as on the content types page; one the tenant has named is left as it is.
$settings = @((Ok (Api GET 'content/kinds/settings') 'the content types').Json)
foreach ($k in $P.kinds) {
    $now = $settings | Where-Object { $_.kind -eq $k.kind } | Select-Object -First 1
    if ($now -and $now.names.ar) { continue }
    $names = @{ en = $k.en; ar = $k.ar }
    if ($now) { foreach ($n in $now.names.PSObject.Properties) { $names[$n.Name] = $n.Value } }
    Ok (Api PUT "content/kinds/$($k.kind)/settings" @{ listPage = [bool]$now.listPage; names = $names; pressIds = @($now.pressIds | Where-Object { $_ }) }) "name $($k.kind)" | Out-Null
    Write-Host "$($k.kind): $($k.ar)"
}
# A task has its deadline from the desk. One that was made before without a deadline gets it now.
function Set-Deadline($c, $x) {
    if (-not $x.dueInHours -or $c.dueAt -or $c.assigneeId -ne $sub -or $c.archivedAt) { return $c }
    $due = [DateTimeOffset]::Now.AddHours($x.dueInHours)
    $due = $due.AddMinutes(-$due.Minute).AddSeconds(-$due.Second)
    (Ok (Api PUT "content/contents/$($c.id)/due" @{ version = $c.version; dueAt = $due.ToString('yyyy-MM-ddTHH:mm:sszzz') }) "the deadline of $($x.key)").Json
}
foreach ($x in $P.tasks) {
    if ($made.($x.key)) {
        $r = Api GET "content/contents/$($made.($x.key))"
        if ($r.Status -eq 200) { Set-Deadline $r.Json $x | Out-Null }
        continue
    }
    $c = (Ok (Api POST 'content/contents' @{ categoryId = $sections[$x.section]; values = (New-Node 'text1' 'block.text' @{ text = $x.text } @()); assigneeId = $sub }) "task $($x.key)").Json
    $made | Add-Member -NotePropertyName $x.key -NotePropertyValue $c.id; Keep
    $c = Set-Deadline $c $x
    Write-Host "task $($x.key): $($c.stage), due $($c.dueAt)"
}
Write-Host "Act as $($P.nameAr) from the user menu, or sign in as $($P.email) with the demo password."
