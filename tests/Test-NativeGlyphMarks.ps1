$ErrorActionPreference = 'Stop'

$source = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '..\Scripts\VietnameseFontFix.cs')
if ($source -notmatch "if \(character == 'đ'\)[\s\S]+?DrawSmallDStroke\(" -or
    $source -notmatch '3 \* scale - \(bounds\[3\] - bowlTop\)' -or
    $source -notmatch 'left, bowlTop \+ 1 \+ scale,') {
    throw "The crossbar in 'đ' no longer keeps an empty unit above the bowl."
}
if ($source -notmatch "if \(character == 'Đ'\)[\s\S]+?int y = \(bounds\[1\] \+ bounds\[3\]\) / 2;[\s\S]+?bounds\[0\] - scale[\s\S]+?3 \* scale") {
    throw "The crossbar in 'Đ' is not a three-pixel stroke at its original height across the left stem."
}
if ($source -notmatch "character == 't'[\s\S]+?counts\[row\] != widestCount[\s\S]+?x - scale") {
    throw "The whole crossbar in 't' is not shifted left by one unit."
}
if ($source -notmatch 'DotOfI\(font, pixels, textureWidth\)') {
    throw "The dot below no longer matches the font's own dot of 'i'."
}
# Marks must come from the font's own accented letters, not from one formula for all fonts.
foreach ($pairs in @('àaèeòoùu', 'áaéeóoúu', 'ãaõoñn', 'âaêeôo')) {
    if (-not $source.Contains("Lift(font, ""$pairs""")) {
        throw "Marks are no longer lifted from the font's native letters ($pairs)."
    }
}
if ($source -notmatch 'top \+ marks\.Gap' -or $source -notmatch 'top \+ gap') {
    throw 'Marks no longer keep a gap from the letter and from each other.'
}
if ($source -notmatch 'int verticalPadding = marks\.VerticalReach;') {
    throw 'The glyph canvas is not sized for stacked marks, so they can be clipped.'
}
if ($source -notmatch 'RemoveDot\(pixels') {
    throw "The dot of 'i' is not removed under marks in 'í/ì/ỉ/ĩ'."
}
if ($source -notmatch 'HarmonyPatch\(typeof\(PrefsManager\), "ReloadLanguage"\)[\s\S]+?InstallForCurrentLanguage\(Manager\.text\)') {
    throw 'Glyphs are not installed when the player switches to Vietnamese, so a second restart is needed.'
}

Write-Output "PASS: marks are lifted from native letters, spaced, and unclipped; 'đ/Đ/t' crossbars are present."
