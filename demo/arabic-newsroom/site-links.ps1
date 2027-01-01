# Reads the public site's Arabic feed and keeps each published story's real address (/ar/news/yyyy/mm/dd/<id>) in state.json
# as siteStories [{ title, path }]: the site's addresses are not the slugs. Safe to run again. Run by seed-extras.ps1.
. (Join-Path $PSScriptRoot 'common.ps1')
$gw = $env:DEMO_GATEWAY_PORT
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$xml = (& curl.exe -s -H "Host: alfajr.localhost:$gw" "http://localhost:$gw/ar/feed.xml") -join "`n"
$feed = [xml]$xml
$items = @($feed.SelectNodes('//item') | ForEach-Object { [pscustomobject]@{ title = $_.SelectSingleNode('title').InnerText; path = ([uri]$_.SelectSingleNode('link').InnerText).AbsolutePath } })
if (-not $items.Count) { throw 'The public feed has no stories yet.' }
$statePath = Join-Path $PSScriptRoot 'state.json'
$state = Get-Content $statePath -Raw -Encoding UTF8 | ConvertFrom-Json
$state | Add-Member -NotePropertyName siteStories -NotePropertyValue $items -Force
$state | ConvertTo-Json -Depth 6 | Set-Content $statePath -Encoding UTF8
Write-Host "  site: $($items.Count) public story addresses"
