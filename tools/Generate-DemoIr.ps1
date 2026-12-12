# Synthetic cabinet filter impulse, not a hardware capture. MIT, GuitarDSP contributors.
param([string]$OutputPath = (Join-Path $PSScriptRoot '../assets/GuitarDSP-Cab-Demo.wav'))
$ErrorActionPreference = 'Stop'
$rate = 48000
function Filter-Impulse([double[]]$samples, [double]$frequency, [bool]$highpass) {
    $w = 2 * [Math]::PI * $frequency / $rate
    $c = [Math]::Cos($w); $alpha = [Math]::Sin($w) / (2 * .70710678)
    if ($highpass) { $b0 = (1 + $c) / 2; $b1 = -(1 + $c); $b2 = $b0 }
    else { $b0 = (1 - $c) / 2; $b1 = 1 - $c; $b2 = $b0 }
    $a0 = 1 + $alpha; $a1 = -2 * $c; $a2 = 1 - $alpha
    $x1 = 0.; $x2 = 0.; $y1 = 0.; $y2 = 0.
    $result = [double[]]::new($samples.Length)
    for ($n = 0; $n -lt $samples.Length; $n++) {
        $x = $samples[$n]
        $y = ($b0 * $x + $b1 * $x1 + $b2 * $x2 - $a1 * $y1 - $a2 * $y2) / $a0
        $result[$n] = $y; $x2 = $x1; $x1 = $x; $y2 = $y1; $y1 = $y
    }
    return ,$result
}
$signal = [double[]]::new(2048); $signal[0] = 1
$signal = Filter-Impulse (Filter-Impulse $signal 85 $true) 4200 $false
New-Item -ItemType Directory -Force (Split-Path $OutputPath) | Out-Null
$writer = [IO.BinaryWriter]::new([IO.File]::Create($OutputPath))
try {
    $writer.Write([Text.Encoding]::ASCII.GetBytes('RIFF')); $writer.Write([int](36 + 3 * $signal.Length))
    $writer.Write([Text.Encoding]::ASCII.GetBytes('WAVEfmt ')); $writer.Write([int]16)
    $writer.Write([short]1); $writer.Write([short]1); $writer.Write([int]$rate); $writer.Write([int]($rate * 3))
    $writer.Write([short]3); $writer.Write([short]24); $writer.Write([Text.Encoding]::ASCII.GetBytes('data')); $writer.Write([int](3 * $signal.Length))
    foreach ($x in $signal) {
        $v = [int][Math]::Truncate($x * .8 * 8388607)
        $writer.Write([byte]($v -band 255)); $writer.Write([byte](($v -shr 8) -band 255)); $writer.Write([byte](($v -shr 16) -band 255))
    }
} finally { $writer.Dispose() }
Write-Output "IR gerado: $OutputPath"
