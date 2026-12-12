param([string]$Destination=(Join-Path $PSScriptRoot 'outputs/PetsUtility'))
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
$framework=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$references=@('System.dll','System.Core.dll','System.Xaml.dll','System.Web.Extensions.dll','System.Windows.Forms.dll','System.Drawing.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll') | ForEach-Object {'/reference:'+(Join-Path $framework $_)}
$references+=@('WindowsBase.dll','PresentationCore.dll','PresentationFramework.dll') | ForEach-Object {'/reference:'+(Join-Path $framework ('WPF/'+$_))}
$references+=@('UIAutomationClient.dll','UIAutomationTypes.dll') | ForEach-Object {'/reference:'+(Join-Path $framework ('WPF/'+$_))}
$mini=Join-Path $PSScriptRoot 'app/mini'
$sources=Get-ChildItem "$PSScriptRoot/app/src/*.cs","$mini/*.cs" | ForEach-Object {$_.FullName}
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /utf8output /optimize+ /main:ShifrDesk.Program "/resource:$mini/Mini.xaml,Mini.xaml" "/win32manifest:$mini/mini.manifest" ('/out:'+(Join-Path $Destination 'PetsUtility.exe')) ('/win32icon:'+(Join-Path $PSScriptRoot 'app/assets/pets-utility-paw.ico')) @references @sources
if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
Copy-Item (Join-Path $PSScriptRoot 'app/assets') $Destination -Recurse -Force
if(!(Test-Path (Join-Path $Destination 'library'))){
  $library=Join-Path $Destination 'library'
  New-Item -ItemType Directory -Path $library -Force | Out-Null
  foreach($name in @('catalog.json','BRIDGE.md')){Copy-Item (Join-Path $PSScriptRoot ('app/library/'+$name)) $library}
  foreach($id in @('codex','dewey','fireball','hoots','rocky','seedy','stacky','bsod','null-signal')){
    $target=Join-Path $library ('pets/'+$id)
    New-Item -ItemType Directory -Path $target -Force | Out-Null
    Copy-Item (Join-Path $PSScriptRoot ('app/library/pets/'+$id+'/spritesheet.png')) $target
  }
}
New-Item -ItemType Directory -Path (Join-Path $Destination 'animations') -Force | Out-Null
if(!(Test-Path (Join-Path $Destination 'settings.json'))){Copy-Item (Join-Path $PSScriptRoot 'app/settings.default.json') (Join-Path $Destination 'settings.json')}
if(Test-Path (Join-Path $PSScriptRoot 'README.md')){Copy-Item (Join-Path $PSScriptRoot 'README.md') $Destination -Force}
Write-Output ('Built '+(Join-Path $Destination 'PetsUtility.exe'))
