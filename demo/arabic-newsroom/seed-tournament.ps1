# Seeds a small fictional tournament with squads (DEVELOPMENT ONLY): four invented teams, a roster of thirteen invented players
# each, a squad per team, and a published tournament, so the public team pages (squad, SportsTeam data, sitemap) have something to show.
# Every name is made up; the demo's own league uses real club names, so no players are written for those. Safe to run again:
# nothing is added twice. Also fixtures and a played first match with line-ups. Needs the Tournament module (a warning, not a failure, when it is missing). Run by seed-extras.ps1.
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

# Fixtures (a league, one leg) and the first match played, with line-ups, a substitution, goals and a card, so the match page, the
# team pages' minutes and the admin Line-up page have something to show. Skipped when the fixtures exist and the match is played.
$cur = Cup
$planUrl = "tournament/tournaments/$($cup.id)/fixtures"
if (-not (Api GET $planUrl).Json.saved) {
    # Fixtures cannot change while the tournament is published: unpublish, generate, publish again.
    if ($cur.published) { Check (Api POST "tournament/tournaments/$($cup.id)/unpublish" @{ version = $cur.version }) 'unpublish'; $cur = Cup }
    Check (Api PUT $planUrl @{ version = $cur.version; request = @{ format = 'league'; legs = 1; groupCount = 1; advancing = 1; shuffleSeed = $null; thirdPlace = $false; awayGoals = $false } }) 'fixtures'
    $cur = Cup
    Check (Api POST "tournament/tournaments/$($cup.id)/publish" @{ version = $cur.version }) 'publish'
}
$first = ((Api GET $planUrl).Json.stages | Select-Object -First 1).matches | Where-Object { -not $_.isBye } | Select-Object -First 1
$lineupUrl = "tournament/tournaments/$($cup.id)/matches/$($first.id)/lineup"
$lineup = (Api GET $lineupUrl).Json
$sides = @{}
foreach ($side in @(@($first.homeTeamId, 'home'), @($first.awayTeamId, 'away'))) {
    $team = [int]$side[0]
    $roster = @(Items (Api GET "tournament/teams/$team/players"))
    $sides[$side[1]] = @{ team = $team; roster = $roster }
    if (@($lineup.($side[1]).starters).Count -eq 0 -and $roster.Count -ge 13) {
        $starters = @(for ($i = 0; $i -lt 11; $i++) { @{ playerId = $roster[$i].id; captain = ($i -eq 9) } })
        $bench = @(for ($i = 11; $i -lt 13; $i++) { @{ playerId = $roster[$i].id; captain = $false } })
        $subs = @(@{ minute = 60; playerOffId = $roster[8].id; playerOnId = $roster[11].id })
        $r = Api PUT "$lineupUrl/$team" @{ version = $lineup.version; starters = $starters; bench = $bench; substitutions = $subs }
        Check $r "line-up of team $team"; $lineup = $r.Json
    }
}
$first = ((Api GET $planUrl).Json.stages | Select-Object -First 1).matches | Where-Object { $_.id -eq $first.id }
if ($null -eq $first.homeScore) {
    Check (Api PUT "tournament/tournaments/$($cup.id)/matches/$($first.id)/result" @{ version = $first.version; homeScore = 2; awayScore = 1; homePenalties = $null; awayPenalties = $null; extraTime = $false }) 'result'
    $first = ((Api GET $planUrl).Json.stages | Select-Object -First 1).matches | Where-Object { $_.id -eq $first.id }
    $h = $sides.home.roster; $a = $sides.away.roster
    $events = @(
        @{ kind = 'goal'; teamId = $sides.home.team; minute = 23; player = $h[9].nameAr; playerId = $h[9].id; assist = $h[7].nameAr; assistPlayerId = $h[7].id },
        @{ kind = 'yellow'; teamId = $sides.away.team; minute = 40; player = $a[3].nameAr; playerId = $a[3].id },
        @{ kind = 'goal'; teamId = $sides.away.team; minute = 55; player = $a[10].nameAr; playerId = $a[10].id },
        @{ kind = 'goal'; teamId = $sides.home.team; minute = 71; player = $h[11].nameAr; playerId = $h[11].id })
    Check (Api PUT "tournament/tournaments/$($cup.id)/matches/$($first.id)/events" @{ version = $first.version; events = $events }) 'events'
}
'  Tournament: Palms Cup with four fictional teams, rosters and squads; the first match played, with line-ups'
