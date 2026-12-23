# Seeds the other modules with a little Arabic data (DEVELOPMENT ONLY). Every part is optional: a failure is a warning, never
# stops the demo, and the matching scene in scenes.json says what to do by hand. Run by seed.ps1 after the newsroom data.
. (Join-Path $PSScriptRoot 'common.ps1')
function Try-Part([string] $name, [scriptblock] $body) {
    try { & $body; Write-Host "  $name" } catch { Write-Warning "$name was skipped: $($_.Exception.Message)" }
}
function Check($r, [string] $what) { if ($r.Status -ge 300) { throw "$what -> $(Show $r 300)" } }
$stories = @($S.publicStories)

Try-Part 'Content Designer: the new studio is on' {
    Check (Api PUT 'contentdesigner/studio-settings' @{ newStudio = 'on' }) 'studio settings'
}
Try-Part 'SEO: a redirect for a renamed address and a cornerstone article' {
    Check (Api POST 'seo/redirects' @{ from = '/news/old-ferries'; to = '/news/electric-ferries'; status = 301; note = 'تغيير عنوان الخبر' }) 'redirect'
    if ($stories.Count) { Check (Api PUT "seo/cornerstones/$($stories[0].postId)" @{}) 'cornerstone' }
}
Try-Part 'Readers: the published stories are exported to the readers service' {
    # The first export needs the site's settings saved (the first save switches the export on).
    $cur = (Api GET 'readers/settings').Json
    if (-not $cur.configured) {
        Check (Api PUT 'readers/settings' @{ name = @{ ar = 'صحيفة الفجر'; en = 'Al-Fajr' }; hosts = @('alfajr.localhost'); defaultCulture = 'ar'
            cultures = @('ar', 'en'); cdnPurgeKind = 'none'; version = 0 }) 'site settings'
    }
    foreach ($s in $stories) { Check (Api POST "readers/posts/$($s.postId)/export") "export $($s.slug)" }
}
Try-Part 'Archiving: the first published story gets a snapshot' {
    if ($stories.Count) {
        $records = (Api GET 'archiving/records').Json
        $first = @($records.items) | Select-Object -First 1
        if ($first) { Check (Api POST "archiving/records/$($first.id)/snapshots/1/capture") 'snapshot' } else { throw 'no archive record yet' }
    }
}
Try-Part 'Search: the content is indexed' {
    $r = Api POST 'search/reindex' @{}
    Check $r 'reindex'
}

Try-Part 'Tournament: a fictional cup with four teams, their rosters and squads' { & (Join-Path $PSScriptRoot 'seed-tournament.ps1') }
Try-Part 'Site: the real addresses of the public stories (siteStories in state.json)' { & (Join-Path $PSScriptRoot 'site-links.ps1') }
