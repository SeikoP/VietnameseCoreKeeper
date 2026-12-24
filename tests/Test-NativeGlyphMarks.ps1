$ErrorActionPreference = 'Stop'

$source = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '..\Scripts\VietnameseFontFix.cs')
if ($source -notmatch "if \(character == 'đ'\)[\s\S]+?bounds\[3\] - scale[\s\S]+?bounds\[2\] - scale[\s\S]+?3 \* scale") {
    throw "The crossbar in 'đ' is not three pixels wide and one pixel below the stem top."
}
if ($source -notmatch "if \(character == 'Đ'\)[\s\S]+?int y = \(bounds\[1\] \+ bounds\[3\]\) / 2;[\s\S]+?bounds\[0\] - scale[\s\S]+?3 \* scale") {
    throw "The crossbar in 'Đ' is not a three-pixel stroke at its original height across the left stem."
}
if ($source -notmatch "character == 't'[\s\S]+?widestRow[\s\S]+?x - scale") {
    throw "The crossbar in 't' is not shifted left by one pixel."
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

Write-Output "PASS: marks are lifted from native letters, spaced, and unclipped; 'đ/Đ/t' crossbars are present."
