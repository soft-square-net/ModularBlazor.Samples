# Where each module lives and what it is made of: its server entry and its client parts (API client first, then the UIs).
function Get-ModuleInfo([string] $name) {
    if ($name -eq 'Ads') {
        $p = 'ModularBlazor.Modules.Ads.Server'
        return @{ Folder = 'Modules.Ads.Server'; Server = "$p.Web"; Clients = @("$p.Client", "$p.Admin", "$p.Designer") }
    }
    $server = if ($name -eq 'Elsa') { 'WebApi.Modules.Elsa.Infrastructure' } else { "WebApi.Modules.$name.Web" }
    $clients = switch ($name) {
        'Elsa' { @('Module.Elsa') }
        'Site' { @() }
        'ContentDesigner' { @('WebApi.Modules.ContentDesigner.Client', 'Module.ContentDesigner', 'Module.ContentDesigner.WidgetsDesigner') }
        'GeoIP' { @('WebApi.Modules.GeoIP.Client') }
        'Audience' { @('WebApi.Modules.Audience.Client', 'WebApi.Modules.Audience.Admin') }
        'Storage' { @('WebApi.Modules.Storage.Client', 'Module.Storage', 'Module.Storage.Shares') }
        default { @("WebApi.Modules.$name.Client", "Module.$name") }
    }
    return @{ Folder = "Module.$name"; Server = $server; Clients = $clients }
}
# The Ads Server is named ModularBlazor.Modules.Ads.* all the way down; the others carry the soft.square.net prefix.
function Get-AssemblyFile([string] $project) {
    if ($project -like 'ModularBlazor.*') { "$project.dll" } else { "soft.square.net.$project.dll" }
}
