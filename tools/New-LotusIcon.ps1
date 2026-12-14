param([string]$Out = (Join-Path $PSScriptRoot "..\src\Lotus.App\Assets\Lotus.ico"), [string]$Readme = (Join-Path $PSScriptRoot "..\docs\images\logo.png"))
# Builds the app icon (.ico: window, taskbar, Start, tray, installer) and the README logo from the master Lotus mark
# (tools\LotusMark.ps1, the same drawing as Controls\LotusMark.cs). Every size is drawn on its own, not scaled from one.
. (Join-Path $PSScriptRoot "LotusMark.ps1")
$sizes = 16, 20, 24, 32, 40, 48, 64, 96, 128, 256
$images = foreach ($z in $sizes) { $b = New-LotusMarkBitmap $z -Tile; , (ConvertTo-LotusPng $b); $b.Dispose() }
New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null
$fs = [System.IO.File]::Create($Out); $w = New-Object System.IO.BinaryWriter $fs
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($k = 0; $k -lt $sizes.Count; $k++) {
    $z = $sizes[$k]; $len = $images[$k].Length
    $w.Write([byte]($(if ($z -ge 256) { 0 } else { $z }))); $w.Write([byte]($(if ($z -ge 256) { 0 } else { $z })))
    $w.Write([byte]0); $w.Write([byte]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$len); $w.Write([uint32]$offset); $offset += $len
}
foreach ($img in $images) { $w.Write($img) }
$w.Dispose(); $fs.Dispose()
[IO.File]::WriteAllBytes($Readme, $images[-1])
"Icon: $Out ($($sizes -join ', ') px); README logo: $Readme"