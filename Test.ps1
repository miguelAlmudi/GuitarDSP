param([switch]$AudioSmoke, [string]$InputMatch, [string]$OutputMatch, [ValidateRange(3,120)][int]$Seconds = 5)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $testArgs = @($PSScriptRoot, '--devices')
    if ($AudioSmoke) {
        if (-not $InputMatch -or -not $OutputMatch) { throw 'Informe -InputMatch e -OutputMatch com partes dos nomes dos dispositivos.' }
        $env:GUITARDSP_TEST_INPUT = $InputMatch; $env:GUITARDSP_TEST_OUTPUT = $OutputMatch
        $env:GUITARDSP_TEST_SECONDS = "$Seconds"
        $testArgs += '--audio-smoke'
    }
    & dotnet run --project tests/GuitarDsp.Tests -c Release -- @testArgs
    if ($LASTEXITCODE -ne 0) { throw 'Falha nos testes.' }
} finally { Pop-Location }
