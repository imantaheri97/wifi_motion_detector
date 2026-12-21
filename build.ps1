# SPDX-License-Identifier: MIT
param([string]$Output='Astra.exe')
$ErrorActionPreference='Stop'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /optimize+ /win32icon:Astra.ico /resource:Astra.png /resource:Vazirmatn-Regular.ttf /resource:Vazirmatn-Bold.ttf /resource:OFL.txt /resource:LICENSE "/out:$Output" /resource:flow.vert /resource:point.frag /resource:screen.vert /resource:light.frag /r:System.Security.dll /r:System.Runtime.Serialization.dll /r:System.Net.Http.dll Astra.cs Waves.cs Aurora.cs WaveTint.cs Guard.cs GuardPanel.cs GuardNetwork.cs GuardController.cs GuardTests.cs
if ($LASTEXITCODE) { throw 'Compile failed' }





