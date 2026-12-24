[CmdletBinding()]
param(
    [switch]$SkipNative,
    [string]$ToolchainDir,
    [switch]$SelfContained
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Instale o .NET SDK 10 ou superior.' }
    if (-not $SkipNative) {
        if ($ToolchainDir) {
            $toolbin = Join-Path (Resolve-Path $ToolchainDir).Path 'bin'
            $env:Path = $toolbin + ';' + $env:Path
            $cmake = Join-Path $toolbin 'cmake.exe'
            & $cmake -S native -B native/build-portable -G Ninja -DCMAKE_BUILD_TYPE=Release
        } else {
            $cmakeCommand = Get-Command cmake -ErrorAction SilentlyContinue
            $cmake = if ($cmakeCommand) { $cmakeCommand.Source } else { $null }
            if (-not $cmake) {
                $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
                if (Test-Path $vswhere) {
                    $vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
                    if ($vs) { $cmake = Join-Path $vs 'Common7/IDE/CommonExtensions/Microsoft/CMake/CMake/bin/cmake.exe' }
                }
            }
            if (-not $cmake -or -not (Test-Path $cmake)) { throw 'Instale Desenvolvimento para desktop com C++ + CMake + Windows SDK no Visual Studio, ou use -ToolchainDir com w64devkit.' }
            & $cmake -S native -B native/build-msvc -A x64
        }
        if ($LASTEXITCODE -ne 0) { throw 'Falha ao configurar o motor nativo.' }
        $nativeBuild = if ($ToolchainDir) { 'native/build-portable' } else { 'native/build-msvc' }
        & $cmake --build $nativeBuild --config Release --parallel 2
        if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar o motor nativo.' }
    }
    if (-not (Test-Path native/bin/x64/Release/GuitarDsp.Native.dll) -or -not (Test-Path native/bin/x64/Release/GuitarDsp.Pitch.dll)) { throw 'DLL NAM ou Pitch ausente. Compile sem -SkipNative.' }
    & dotnet restore GuitarDSP.sln --locked-mode
    if ($LASTEXITCODE -ne 0) { throw 'Falha no restore.' }
    & dotnet build GuitarDSP.sln -c Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Falha na compilação .NET.' }
    & dotnet run --project tests/GuitarDsp.Tests -c Release --no-build -- $PSScriptRoot
    if ($LASTEXITCODE -ne 0) { throw 'Os testes falharam.' }
    $contained = if ($SelfContained) { 'true' } else { 'false' }
    & dotnet publish src/GuitarDsp.App -c Release -r win-x64 --self-contained $contained -o artifacts/GuitarDSP-win-x64
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao publicar.' }
    Copy-Item README.md,CONTROLES-E-BANDLAB.md,RECORDER.md,GuitarDSP-recorder.png,GuitarDSP-interface.png,GuitarDSP-library.png,PRESETS.md,BAND-PRESETS.md,LAYOUT.md,WAH.md,TUNING-DROP.md,USB-LIVE.md,LIBRARY.md,AUDIO-PERFORMANCE.md,PEDALS.md,AUDIO-GATE.md,TUNER.md,AMP-CONTROLS.md,TONES.md,VALIDATION.md,LICENSE,THIRD-PARTY-NOTICES.md artifacts/GuitarDSP-win-x64
    Write-Output "Aplicativo pronto: $PSScriptRoot\artifacts\GuitarDSP-win-x64\GuitarDSP.exe"
} finally { Pop-Location }
