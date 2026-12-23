# Seeds a small fictional tournament with squads (DEVELOPMENT ONLY): four invented teams, a roster of thirteen invented players
# each, a squad per team, and a published tournament, so the public team pages (squad, SportsTeam data, sitemap) have something to show.
# Every name is made up; the demo's own league uses real club names, so no players are written for those. Safe to run again:
# nothing is added twice. Needs the Tournament module (a warning, not a failure, when it is missing). Run by seed-extras.ps1.
. (Join-Path $PSScriptRoot 'common.ps1')
function Check($r, [string] $what) { if ($r.Status -ge 300) { throw "$what -> $(Show $r 300)" } }
function Items($r) { if ($r.Json -is [array]) { @($r.Json) } elseif ($r.Json.items) { @($r.Json.items) } else { @() } }

$teams = @(
    @{ ar = 'النخيل';  en = 'Palms';   short = 'PLM'; first = 0 },
    @{ ar = 'الصقور';  en = 'Falcons'; short = 'FLC'; first = 3 },
    @{ ar = 'الواحة';  en = 'Oasis';   short = 'OAS'; first = 6 },
    @{ ar = 'الشروق';  en = 'Sunrise'; short = 'SHR'; first = 9 })
$firstNames = @(@('أحمد', 'Ahmed'), @('محمود', 'Mahmoud'), @('خالد', 'Khaled'), @('عمر', 'Omar'), @('يوسف', 'Youssef'), @('حسن', 'Hassan'),
    @('كريم', 'Karim'), @('طارق', 'Tarek'), @('سامي', 'Sami'), @('ماجد', 'Majed'), @('ياسر', 'Yasser'), @('بلال', 'Bilal'),
    @('زياد', 'Ziad'), @('نادر', 'Nader'), @('هاني', 'Hani'), @('وليد', 'Walid'), @('رامي', 'Rami'), @('فادي', 'Fadi'))
$family = @(@('الحداد', 'Haddad'), @('النجار', 'Najjar'), @('الشامي', 'Shami'), @('الرفاعي', 'Rifai'), @('القاضي', 'Qadi'),
    @('الخطيب', 'Khatib'), @('السقا', 'Saqqa'), @('البنا', 'Banna'), @('العطار', 'Attar'), @('الصباغ', 'Sabbagh'))
# shirt number and position of the thirteen players of a roster
$slots = @(@(1, 'goalkeeper'), @(2, 'defender'), @(4, 'defender'), @(5, 'defender'), @(3, 'defender'), @(6, 'midfielder'), @(8, 'midfielder'),
    @(10, 'midfielder'), @(7, 'midfielder'), @(9, 'forward'), @(11, 'forward'), @(12, 'goalkeeper'), @(14, 'forward'))

$all = Items (Api GET 'tournament/teams?pageSize=100')
$ids = @()
for ($t = 0; $t -lt $teams.Count; $t++) {
    $def = $teams[$t]
    $row = $all | Where-Object { $_.nameAr -eq $def.ar } | Select-Object -First 1
    if (-not $row) {
        $r = Api POST 'tournament/teams' @{ nameAr = $def.ar; nameEn = $def.en; shortName = $def.short }
        Check $r "team $($def.en)"; $row = $r.Json
    }
    $ids += [int]$row.id
    if ((Items (Api GET "tournament/teams/$($row.id)/players")).Count -eq 0) {
        $lines = for ($i = 0; $i -lt $slots.Count; $i++) {
            $f = $firstNames[($def.first + $i) % $firstNames.Count]; $l = $family[($i * 3 + $t) % $family.Count]
            "$($f[0]) $($l[0]), $($f[1]) $($l[1]), $($slots[$i][0]), $($slots[$i][1])"
        }
        Check (Api POST "tournament/teams/$($row.id)/players/import" @{ text = ($lines -join "`n") }) "roster of $($def.en)"
    }
}

$cup = (Items (Api GET 'tournament/tournaments?pageSize=100')) | Where-Object { $_.nameAr -eq 'كأس النخيل' } | Select-Object -First 1
if (-not $cup) {
    $r = Api POST 'tournament/tournaments' @{ nameAr = 'كأس النخيل'; nameEn = 'Palms Cup'; sport = 'football'; startsOn = '2027-04-01'; endsOn = '2027-05-15' }
    Check $r 'tournament'; $cup = $r.Json
}
function Cup { (Api GET "tournament/tournaments/$($cup.id)").Json }
foreach ($id in $ids) {
    $cur = Cup
    if (-not ($cur.teams | Where-Object { [int]$_.teamId -eq $id })) { Check (Api POST "tournament/tournaments/$($cup.id)/teams" @{ version = $cur.version; teamId = $id }) "add team $id" }
}
foreach ($id in $ids) {
    $has = Items (Api GET "tournament/tournaments/$($cup.id)/teams/$id/squad")
    if ($has.Count -eq 0) {
        $roster = Items (Api GET "tournament/teams/$id/players")
        Check (Api PUT "tournament/tournaments/$($cup.id)/teams/$id/squad" @{ players = @($roster | ForEach-Object { @{ playerId = $_.id } }) }) "squad of team $id"
    }
}
$cur = Cup
if (-not $cur.published) { Check (Api POST "tournament/tournaments/$($cup.id)/publish" @{ version = $cur.version }) 'publish' }
'  Tournament: Palms Cup with four fictional teams, rosters and squads'
