# Download only the data assets listed here. No executable or third-party DSP code.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$destination = Join-Path $PSScriptRoot '../assets/factory'
New-Item -ItemType Directory -Force (Join-Path $destination Models),(Join-Path $destination IRs),(Join-Path $destination licenses) | Out-Null
$namRevision = '944ca6718581c60cc5365586d2f378d740e181f3'
$irRevision = '6100f85509d9cb4f4e352b0f6551c9857bd09c85'
$namRoot = "https://raw.githubusercontent.com/pelennor2170/NAM_models/$namRevision/"
$irRoot = "https://raw.githubusercontent.com/SeanSnaider/BellyDSP/$irRevision/content/"
$entries = @(
    @{ kind='model'; original='Tim R Fender TwinVerb Norm Bright.nam'; file='Models/Fender Twin clean - Tim R.nam'; name='Fender Twin clean - Tim R'; author='Tim R'; license='GPL-3.0'; source='NAM_models'; notes='Captura comunitária sem sample_rate no arquivo original. Validar em 48000 Hz; não é endosso da marca.' },
    @{ kind='model'; original='Phillipe P VOXAC15-TopBoost.nam'; file='Models/Vox AC15 Top Boost - Phillipe P.nam'; name='Vox AC15 Top Boost - Phillipe P'; author='Phillipe P'; license='GPL-3.0'; source='NAM_models'; notes='Captura comunitária sem sample_rate no arquivo original. Validar em 48000 Hz; não é endosso da marca.' },
    @{ kind='model'; original='Tim R JCM2000 Crunch.nam'; file='Models/Marshall JCM2000 crunch - Tim R.nam'; name='Marshall JCM2000 crunch - Tim R'; author='Tim R'; license='GPL-3.0'; source='NAM_models'; notes='Captura comunitária sem sample_rate no arquivo original. Validar em 48000 Hz; não é endosso da marca.' },
    @{ kind='model'; original='Helga B 5150 BlockLetter - NoBoost.nam'; file='Models/5150 high gain - Helga B.nam'; name='5150 high gain - Helga B'; author='Helga B'; license='GPL-3.0'; source='NAM_models'; notes='Captura comunitária sem sample_rate no arquivo original. Validar em 48000 Hz; não é endosso da marca.' },
    @{ kind='ir'; original='irs/Modern 4x12/Modern 4x12, dynamic, bright 60 W, var. 1.wav'; file='IRs/Jester Brutal 4x12 - Patch 1.wav'; name='Jester Brutal 4x12 - Patch 1'; author='Bastian Karschewski / Jester Dyne Productions'; license='CC0-1.0'; source='https://www.jester-dyne-productions.com/brutal-ir-pack/'; notes='Espelho BellyDSP: IR 48 kHz recortado para 1 s com fade final de 50 ms. Sem alteração adicional de áudio pelo GuitarDSP.' },
    @{ kind='ir'; original='irs/Modern 4x12/Modern 4x12, dynamic, 75 W, var. 1.wav'; file='IRs/Jester Brutal 4x12 - Patch 2.wav'; name='Jester Brutal 4x12 - Patch 2'; author='Bastian Karschewski / Jester Dyne Productions'; license='CC0-1.0'; source='https://www.jester-dyne-productions.com/brutal-ir-pack/'; notes='Espelho BellyDSP: IR 48 kHz recortado para 1 s com fade final de 50 ms. Sem alteração adicional de áudio pelo GuitarDSP.' },
    @{ kind='ir'; original='irs/Modern 4x12/Modern 4x12, blend, 75 W + bright 60 W, 1.wav'; file='IRs/Jester Brutal 4x12 - Blend 6.wav'; name='Jester Brutal 4x12 - Blend 6'; author='Bastian Karschewski / Jester Dyne Productions'; license='CC0-1.0'; source='https://www.jester-dyne-productions.com/brutal-ir-pack/'; notes='Espelho BellyDSP: IR 48 kHz recortado para 1 s com fade final de 50 ms. Sem alteração adicional de áudio pelo GuitarDSP.' },
    @{ kind='ir'; original='irs/Vintage 4x12/Vintage 4x12, dynamic, upper, var. 1.wav'; file='IRs/Jester Emerald 4x12 - Patch 1.wav'; name='Jester Emerald 4x12 - Patch 1'; author='Bastian Karschewski / Jester Dyne Productions'; license='CC0-1.0'; source='https://www.jester-dyne-productions.com/emerald-ir-pack/'; notes='Espelho BellyDSP: IR 48 kHz, mantido conforme espelho; veja registro upstream. Sem alteração adicional de áudio pelo GuitarDSP.' }
)
$manifest = @()
foreach ($entry in $entries) {
    $isNam = $entry.kind -eq 'model'
    $encoded = ($entry.original.Split('/') | ForEach-Object { [Uri]::EscapeDataString($_) }) -join '/'
    $url = $(if ($isNam) { $namRoot } else { $irRoot }) + $encoded
    $path = Join-Path $destination $entry.file
    Invoke-WebRequest -Uri $url -OutFile $path -UseBasicParsing
    $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    $manifest += [ordered]@{ kind=$entry.kind; file=$entry.file; name=$entry.name; author=$entry.author; license=$entry.license; sourceUrl=$(if ($isNam) { 'https://github.com/pelennor2170/NAM_models' } else { $entry.source }); downloadUrl=$url; sha256=$hash; testedSampleRate=48000; trainingSampleRate=$(if ($isNam) { $null } else { 48000 }); notes=$entry.notes }
    Write-Output "Obtido: $($entry.name)"
}
Invoke-WebRequest ($namRoot + 'COPYING') -OutFile (Join-Path $destination 'licenses/NAM-models-GPL-3.0.txt') -UseBasicParsing
Invoke-WebRequest ($namRoot + 'README.md') -OutFile (Join-Path $destination 'licenses/NAM-models-upstream-README.txt') -UseBasicParsing
Invoke-WebRequest ($irRoot + 'licenses/CC0-1.0.txt') -OutFile (Join-Path $destination 'licenses/Jester-CC0-1.0.txt') -UseBasicParsing
@"
Jester Dyne Productions / Bastian Karschewski: cabinet impulse responses under CC0 1.0.
Official packs: https://www.jester-dyne-productions.com/brutal-ir-pack/
https://www.jester-dyne-productions.com/emerald-ir-pack/
Audio mirror and preparation: Sean Snaider, BellyDSP, revision $irRevision.
Per-file provenance and original handbook licensing reference:
https://github.com/SeanSnaider/BellyDSP/blob/$irRevision/content/manifest.json
Only the separately CC0-licensed WAV assets and CC0 license text are used. No BellyDSP program code is used.
GuitarDSP preserves the downloaded WAV bytes; filenames are changed. SHA-256 and URLs are in ../manifest.json.
"@ | Set-Content (Join-Path $destination 'licenses/Jester-origin.txt') -Encoding utf8
$json = ConvertTo-Json -InputObject @($manifest) -Depth 6
[IO.File]::WriteAllText((Join-Path $destination 'manifest.json'), $json, [Text.UTF8Encoding]::new($false))
