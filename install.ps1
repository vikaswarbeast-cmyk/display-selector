$ErrorActionPreference='Stop'
$installRoot=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Display Selector'
$exe=Join-Path $PSScriptRoot 'Display Selector.exe'
if(!(Test-Path -LiteralPath $exe)){throw 'Build the app first, or extract the full release ZIP before running install.ps1.'}
$running=@(Get-Process -Name 'Display Selector' -ErrorAction SilentlyContinue)
if($running.Count -gt 0){throw 'Exit Display Selector from its tray menu before installing or updating. Keep any pending display selection first.'}
New-Item -ItemType Directory -Path $installRoot -Force | Out-Null
Copy-Item -LiteralPath $exe,(Join-Path $PSScriptRoot 'README.md'),(Join-Path $PSScriptRoot 'LICENSE') -Destination $installRoot -Force
$shell=New-Object -ComObject WScript.Shell
foreach($folder in @([Environment]::GetFolderPath('DesktopDirectory'),[Environment]::GetFolderPath('Programs'))){
 $shortcut=$shell.CreateShortcut((Join-Path $folder 'Display Selector.lnk'))
 $shortcut.TargetPath=Join-Path $installRoot 'Display Selector.exe'
 $shortcut.WorkingDirectory=$installRoot
 $shortcut.IconLocation=$shortcut.TargetPath+',0'
 $shortcut.Description='Choose exactly which monitors, TV, or virtual display stay active.'
 $shortcut.Save()
}
$rescue=$shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Restore PC Screens.lnk'))
$rescue.TargetPath=Join-Path $installRoot 'Display Selector.exe'
$rescue.Arguments='--pc'
$rescue.WorkingDirectory=$installRoot
$rescue.Save()
Write-Output ('Installed Display Selector and desktop shortcuts: '+$installRoot)
