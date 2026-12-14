[CmdletBinding()]
param([string]$CacheDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$pack=Join-Path $root 'assets/factory'
$config=Get-Content (Join-Path $PSScriptRoot 'factory-expansion-v2.json') -Raw | ConvertFrom-Json
$manifestPath=Join-Path $pack 'manifest.json'
$byFile=[ordered]@{}
foreach($asset in (Get-Content $manifestPath -Raw | ConvertFrom-Json)){$byFile[$asset.file]=$asset}
foreach($asset in $config.assets) {
    $target=[IO.Path]::GetFullPath((Join-Path $pack $asset.file))
    if(-not $target.StartsWith([IO.Path]::GetFullPath($pack)+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Unsafe asset path'}
    $valid=(Test-Path -LiteralPath $target) -and (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -eq $asset.sha256
    if(-not $valid) {
        New-Item -ItemType Directory -Path (Split-Path $target -Parent) -Force | Out-Null
        $cached=if($CacheDirectory){Join-Path $CacheDirectory ([IO.Path]::GetFileName($asset.file))}else{$null}
        $temporary=Join-Path $pack ([Guid]::NewGuid().ToString()+'.download')
        try {
            if($cached -and (Test-Path -LiteralPath $cached)){Copy-Item -LiteralPath $cached -Destination $temporary}
            else{Invoke-WebRequest -Uri $asset.downloadUrl -OutFile $temporary}
            if((Get-FileHash -LiteralPath $temporary -Algorithm SHA256).Hash -ne $asset.sha256){throw "Asset hash mismatch: $($asset.file)"}
            Copy-Item -LiteralPath $temporary -Destination $target -Force
        } finally {if(Test-Path -LiteralPath $temporary){Remove-Item -LiteralPath $temporary}}
    }
    $byFile[$asset.file]=$asset
}
foreach($asset in $byFile.Values) {
    $category=$config.categories.PSObject.Properties[$asset.file].Value
    if($null -eq $category){throw "Missing curated use: $($asset.file)"}
    $asset | Add-Member -NotePropertyName suggestedUse -NotePropertyValue $category.suggestedUse -Force
    $asset | Add-Member -NotePropertyName usageNotes -NotePropertyValue $category.usageNotes -Force
}
$byFile.Values | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $manifestPath -Encoding utf8
[ordered]@{Id=$config.id;Presets=$config.presets} | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $pack 'presets-vol2.json') -Encoding utf8
Write-Output "Library ready: $(@($byFile.Values | Where-Object kind -EQ model).Count) NAMs, $(@($byFile.Values | Where-Object kind -EQ ir).Count) IRs; ten additional presets. Old preset collection is unchanged."
