$ErrorActionPreference = 'Stop'

# Runs the real font code on small drawn fonts and measures the result. The game's small fonts
# leave 10 rows per line while letters such as 'ấ' need 11, so marks ran into the line above.

$work = Join-Path ([IO.Path]::GetTempPath()) ('vck-font-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try {
    # Windows PowerShell reads a source file without a byte order mark as ANSI.
    $sources = foreach ($path in 'FontTestHost.cs', '..\Scripts\VietnameseFontFix.cs') {
        $copy = Join-Path $work (Split-Path $path -Leaf)
        [IO.File]::WriteAllText($copy, [IO.File]::ReadAllText((Join-Path $PSScriptRoot $path)),
            (New-Object Text.UTF8Encoding $true))
        $copy
    }
    Add-Type -Path $sources -IgnoreWarnings -WarningAction SilentlyContinue
}
finally {
    Remove-Item -LiteralPath $work -Recurse -Force
}

function Nfc([int[]]$codes) { (-join ($codes | ForEach-Object { [char]$_ })).Normalize('FormC')[0] }
$grave = 0x300; $acute = 0x301; $circumflex = 0x302; $tilde = 0x303; $breve = 0x306; $hook = 0x309
$lower = '.###./#...#/#...#/#...#/.####'
$upper = '.###./#...#/#...#/#####/#...#/#...#'
$characters = 'aeosAEOig' + (Nfc 97, $circumflex) + (Nfc 97, $acute) + (Nfc 97, $grave) + (Nfc 97, $tilde)
$drawings = $lower, $lower, $lower, $lower, $upper, $upper, $upper, '#/./#/#/#/#/#', "$lower/....#/.###.",
    "..#../.#.#./...../$lower", "...#./..#../...../$lower", ".#.../..#../...../$lower",
    ".#.#./#.#../...../$lower"

$descents = [int[]]@(0, 0, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0)
function Top($ink) { ($ink | ForEach-Object { $_[1] } | Measure-Object -Maximum).Maximum + 1 }
function Bottom($ink) { ($ink | ForEach-Object { $_[1] } | Measure-Object -Minimum).Minimum }

$failures = New-Object Collections.Generic.List[string]
foreach ($scale in 1, 2, 3) {
    foreach ($case in @('tight', 12, -2), @('roomy', 16, 0)) {
        $name, $height, $spacing = $case
        $height *= $scale; $spacing *= $scale
        $glyphs = [FontTestHost]::Run($characters, [string[]]$drawings, $descents, $scale, $height, $spacing)
        $font = [FontTestHost]::Font
        $where = "$name lines at scale $scale"

        $tallest = 0
        foreach ($base in 97, 101, 111) {
            foreach ($tone in $grave, $acute, $hook, $tilde) {
                $tallest = [Math]::Max($tallest, (Top $glyphs[(Nfc $base, $circumflex, $tone)]))
            }
        }
        # One empty row between the marks and a tail above them.
        $needed = $tallest - (Bottom $glyphs[[char]'g']) + 1
        $pitch = $height + $font.lineSpacing
        if ($name -eq 'tight' -and $pitch -ne $needed) {
            $failures.Add("${where}: $pitch rows per line, but the letters need $needed")
        }
        if ($name -eq 'roomy' -and $font.lineSpacing -ne $spacing) {
            $failures.Add("${where}: line spacing changed although the letters fit")
        }

        $vietnamese = $font.lineSpacing
        [FontTestHost]::SetLanguage('c0')
        if ($font.lineSpacing -ne $vietnamese) { $failures.Add("${where}: spacing grows on every reload") }
        [FontTestHost]::SetLanguage('en')
        if ($font.lineSpacing -ne $spacing) { $failures.Add("${where}: other languages do not get the game's spacing back") }
        [FontTestHost]::SetLanguage('c0')
        if ($font.lineSpacing -ne $vietnamese) { $failures.Add("${where}: spacing is lost after switching languages") }
        # The game can show Vietnamese under any added language, but 'cn' is Chinese.
        [FontTestHost]::SetLanguage('cn')
        if ($font.lineSpacing -ne $spacing) { $failures.Add("${where}: 'cn' is treated as Vietnamese") }
        [FontTestHost]::SetLanguage('c5')
        if ($font.lineSpacing -ne $vietnamese) { $failures.Add("${where}: 'c5' does not get the Vietnamese letters") }
    }
}
if ($failures.Count) { throw "Vietnamese lines do not fit:`n  " + ($failures -join "`n  ") }

Write-Output 'PASS: tight lines are widened for Vietnamese only, and the game spacing comes back in other languages.'
