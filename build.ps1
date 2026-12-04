$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$compiler='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /warn:4 /warnaserror /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll /reference:System.Web.Extensions.dll ('/win32manifest:'+(Join-Path $root 'app.manifest')) ('/out:'+(Join-Path $root 'Display Selector.exe')) (Join-Path $root 'NativeDisplays.cs') (Join-Path $root 'Program.cs') (Join-Path $root 'Presets.cs') (Join-Path $root 'DisplayModes.cs') (Join-Path $root 'AssemblyInfo.cs')
if($LASTEXITCODE -ne 0){throw 'Display Selector compilation failed.'}
