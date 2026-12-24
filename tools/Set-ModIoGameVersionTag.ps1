# Replaces the mod.io "Game Version" tag and keeps every other tag.
# -CheckOnly verifies that mod.io offers the tag and changes nothing.
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$GameVersion,
    [switch]$CheckOnly
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'modio-common.ps1')

$cfg = Get-ModIoConfig
$token = Get-ModIoToken
$game = "$($cfg.MODIO_API_PATH.TrimEnd('/'))/games/$($cfg.MODIO_GAME_ID)"
$mod = "$game/mods/$($cfg.MODIO_MOD_ID)"

function Invoke-ModIo([string]$Uri, [string[]]$Form = @()) {
    $curlArgs = @('--fail-with-body', '--silent', '--show-error',
        '-H', "Authorization: Bearer $token", '-H', 'Accept: application/json')
    foreach ($field in $Form) { $curlArgs += @('--form-string', $field) }
    $json = & curl.exe @curlArgs $Uri
    if ($LASTEXITCODE -ne 0) { throw "mod.io request failed (curl exit $LASTEXITCODE): $json" }
    return $json | ConvertFrom-Json
}

$group = @((Invoke-ModIo "$game/tags").data | Where-Object { $_.tags -contains $GameVersion })
if ($group.Count -ne 1) { throw "mod.io does not offer the tag '$GameVersion' for this game." }

$current = @((Invoke-ModIo $mod).tags.name)
# Drop only the versions that belong to the same tag group.
$wanted = @($current | Where-Object { $group[0].tags -notcontains $_ }) + $GameVersion
Write-Output "Current tags: $($current -join ', ')"
Write-Output "Wanted tags : $($wanted -join ', ')"
if ($CheckOnly) { return }

$null = Invoke-ModIo $mod @($wanted | ForEach-Object { "tags[]=$_" })
$after = @((Invoke-ModIo $mod).tags.name)
Write-Output "Tags now    : $($after -join ', ')"
if (Compare-Object ($wanted | Sort-Object) ($after | Sort-Object)) { throw 'mod.io tags differ from the wanted tags.' }
