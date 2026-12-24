# Publishes modio/summary.txt and modio/description.html to the mod.io page.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'modio-common.ps1')
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)

$cfg = Get-ModIoConfig
$token = Get-ModIoToken
$uri = "$($cfg.MODIO_API_PATH.TrimEnd('/'))/games/$($cfg.MODIO_GAME_ID)/mods/$($cfg.MODIO_MOD_ID)"
$headers = @('--fail-with-body', '--silent', '--show-error', '-H', "Authorization: Bearer $token", '-H', 'Accept: application/json')
$dir = Join-Path (Split-Path $PSScriptRoot -Parent) 'modio'
$files = [ordered]@{ summary = (Join-Path $dir 'summary.txt'); description = (Join-Path $dir 'description.html') }

function Get-PlainText([string]$Text) { ([Net.WebUtility]::HtmlDecode(($Text -replace '<[^>]+>', ' ')) -replace '\s+', ' ').Trim() }

# curl sends the bytes of each UTF-8 file, so Vietnamese letters stay intact.
$form = foreach ($name in $files.Keys) { '-F'; "$name=<$($files[$name])" }
$json = & curl.exe @headers @form $uri
if ($LASTEXITCODE -ne 0) { throw "mod.io page update failed (curl exit $LASTEXITCODE): $json" }

$json = & curl.exe @headers $uri
if ($LASTEXITCODE -ne 0) { throw "mod.io page query failed (curl exit $LASTEXITCODE)." }
$page = $json | ConvertFrom-Json
Write-Output "tags: $($page.tags.name -join ', ')"
foreach ($name in $files.Keys) {
    Write-Output "$name now:"
    Write-Output $page.$name
    # mod.io may tidy the HTML, so compare the visible text.
    if ((Get-PlainText $page.$name) -cne (Get-PlainText ([IO.File]::ReadAllText($files[$name])))) { throw "The mod.io $name differs from the repo text." }
}
