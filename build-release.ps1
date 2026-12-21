# SPDX-License-Identifier: MIT
param()
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force -Path 'work' | Out-Null
    .\build.ps1 'work\Astra.exe'
    Push-Location 'work'
    try {
        .\Astra.exe --test | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Application test failed ($LASTEXITCODE)" }
    } finally { Pop-Location }
    $compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $compiler /nologo /target:winexe /optimize+ /codepage:65001 /win32icon:Astra.ico /out:work\Uninstall.exe Remove.cs
    if ($LASTEXITCODE) {throw 'Uninstaller build failed'}
    python package.py
    if ($LASTEXITCODE -ne 0) { throw 'MSI build failed' }
    New-Item -ItemType Directory -Force -Path dist | Out-Null
    & $compiler /nologo /target:winexe /optimize+ /codepage:65001 /win32icon:Astra.ico /resource:work\Astra.msi,Astra.msi /out:dist\Astra-Setup-1.2.0.exe Setup.cs
    if ($LASTEXITCODE) {throw 'Setup build failed'}
    Get-FileHash dist\Astra-Setup-1.2.0.exe
} finally { Pop-Location }
