# Replaces the mod.io "Game Version" tag, keeps every other tag, and updates the
# game version written in the mod page's summary and description.
# -CheckOnly verifies that mod.io offers the tag and changes nothing.
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$GameVersion,
    [switch]$CheckOnly
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
. (Join-Path $PSScriptRoot 'modio-common.ps1')

$cfg = Get-ModIoConfig
$token = Get-ModIoToken
$game = "$($cfg.MODIO_API_PATH.TrimEnd('/'))/games/$($cfg.MODIO_GAME_ID)"
$mod = "$game/mods/$($cfg.MODIO_MOD_ID)"

function Invoke-ModIo([string]$Uri, [string[]]$Form = @()) {
    $curlArgs = @('--fail-with-body', '--silent', '--show-error',
        '-H', "Authorization: Bearer $token", '-H', 'Accept: application/json')
    foreach ($field in $Form) { $curlArgs += @('-F', $field) }
    $json = & curl.exe @curlArgs $Uri
    if ($LASTEXITCODE -ne 0) { throw "mod.io request failed (curl exit $LASTEXITCODE): $json" }
    return $json | ConvertFrom-Json
}

$group = @((Invoke-ModIo "$game/tags").data | Where-Object { $_.tags -contains $GameVersion })
if ($group.Count -ne 1) { throw "mod.io does not offer the tag '$GameVersion' for this game." }

$page = Invoke-ModIo $mod
$current = @($page.tags.name)
# Drop only the versions that belong to the same tag group.
$wanted = @($current | Where-Object { $group[0].tags -notcontains $_ }) + $GameVersion
Write-Output "Current tags: $($current -join ', ')"
Write-Output "Wanted tags : $($wanted -join ', ')"

# Other versions of the same tag group, matched whole: 1.3.0 but not 1.3.0.1.
$old = @($group[0].tags | Where-Object { $_ -match '^\d+\.\d+\.\d+$' -and $_ -ne $GameVersion } | ForEach-Object { [regex]::Escape($_) })
$texts = @{}
foreach ($name in 'summary', 'description') {
    $text = [string]$page.$name
    $new = if ($old) { $text -replace "(?<![\d.])(?:$($old -join '|'))(?!\.?\d)", $GameVersion } else { $text }
    if ($new -cne $text) { $texts[$name] = $new; Write-Output "Old $name : $text"; Write-Output "New $name : $new" }
}
if ($CheckOnly) { return }

$form = @($wanted | ForEach-Object { "tags[]=$_" })
$temp = @()
try {
    foreach ($name in $texts.Keys) {
        # Send the text from a UTF-8 file so that Vietnamese letters stay intact.
        $path = [IO.Path]::GetTempFileName()
        $temp += $path
        [IO.File]::WriteAllText($path, $texts[$name], [Text.UTF8Encoding]::new($false))
        $form += "$name=<$path"
    }
    $null = Invoke-ModIo $mod $form
}
finally { $temp | Remove-Item -ErrorAction SilentlyContinue }

$page = Invoke-ModIo $mod
foreach ($name in $texts.Keys) {
    Write-Output "$name now: $($page.$name)"
    if (([string]$page.$name).Trim() -cne $texts[$name].Trim()) { throw "The mod.io $name differs from the text that was sent." }
}
$after = @($page.tags.name)
Write-Output "Tags now    : $($after -join ', ')"
if (Compare-Object ($wanted | Sort-Object) ($after | Sort-Object)) { throw 'mod.io tags differ from the wanted tags.' }
