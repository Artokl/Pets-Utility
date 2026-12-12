param([string]$Profile, [switch]$Smoke, [switch]$Preview)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$out=Join-Path $root 'outputs\MiniLab'
if($Preview){$out=Join-Path $root 'outputs\MiniLab-preview'}
if(!$Profile){$Profile=Join-Path $root 'outputs\PetsUtility'}
if(!(Test-Path "$Profile\settings.json")){throw 'Specify a Pets Utility profile with -Profile'}
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs=@('System','System.Core','System.Xaml','System.Web.Extensions','System.Windows.Forms','System.Drawing','System.IO.Compression','System.IO.Compression.FileSystem','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework','WPF\UIAutomationClient','WPF\UIAutomationTypes') | ForEach-Object { "/reference:$framework\$_.dll" }
$sources=Get-ChildItem "$root\app\src\*.cs","$root\app\mini\*.cs","$PSScriptRoot\*.cs" | ForEach-Object {$_.FullName}
New-Item -ItemType Directory -Force -Path $out,"$out\assets" | Out-Null
& "$framework\csc.exe" /nologo /target:winexe /utf8output /optimize+ /define:MINI_LAB /main:MiniLab.Program "/resource:$root\app\mini\Mini.xaml,Mini.xaml" "/out:$out\MiniLab.exe" "/win32manifest:$root\app\mini\mini.manifest" "/win32icon:$root\app\assets\pets-utility-desktop.ico" @refs @sources
if($LASTEXITCODE){throw 'Compilation failed'}
Copy-Item "$PSScriptRoot\MiniLab.exe.config" $out
Copy-Item "$root\app\assets\pets-utility-desktop.ico" "$out\assets"
Copy-Item "$root\app\assets\pets-utility-paw.ico","$root\app\assets\theme.xaml" "$out\assets"
# Snapshot only. Never copy requests, journals, executables or update packages.
$cfg=Get-Content "$Profile\settings.json" -Raw -Encoding UTF8|ConvertFrom-Json
$cfg.AutoCheckUpdates=$false
$cfg.NativeDockEnabled=$false
$cfg.MoveMiniWithPet=$false
$cfg.SourcePath=''
$cfg.Auto=$true
$cfg.FollowActiveChat=$true
if($Preview -or !(Test-Path "$out\settings.json")){
    $cfg|ConvertTo-Json -Depth 20|Set-Content "$out\settings.json" -Encoding UTF8
}
foreach($folder in @('library','animations')){
  $base=(Resolve-Path "$Profile\$folder").Path
  Get-ChildItem -LiteralPath $base -Recurse -File | Where-Object { $_.Extension -in @('.json','.png') -and $_.FullName -notmatch '\\requests\\' } | ForEach-Object {
    $target=Join-Path "$out\$folder" ($_.FullName.Substring($base.Length+1))
    New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null
    if($Preview -or !(Test-Path -LiteralPath $target)){Copy-Item -LiteralPath $_.FullName -Destination $target -Force}
  }
}
Copy-Item "$Profile\assets\spritesheet.png" "$out\assets"
Write-Output "$out\MiniLab.exe"
if($Smoke){
  $p=Start-Process "$out\MiniLab.exe" -ArgumentList '--smoke' -WindowStyle Hidden -PassThru -Wait
  Get-Content "$out\test.txt" -Encoding UTF8
  if($p.ExitCode){throw 'Mini Lab test failed'}
}
