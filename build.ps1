param([string]$Destination=(Join-Path $PSScriptRoot 'outputs/PetsUtility'))
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
$framework=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$references=@('System.dll','System.Core.dll','System.Xaml.dll','System.Web.Extensions.dll','System.Windows.Forms.dll','System.Drawing.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll') | ForEach-Object {'/reference:'+(Join-Path $framework $_)}
$references+=@('WindowsBase.dll','PresentationCore.dll','PresentationFramework.dll') | ForEach-Object {'/reference:'+(Join-Path $framework ('WPF/'+$_))}
$sources=Get-ChildItem (Join-Path $PSScriptRoot 'app/src') -Filter '*.cs' | ForEach-Object {$_.FullName}
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /utf8output /optimize+ ('/out:'+(Join-Path $Destination 'PetsUtility.exe')) ('/win32icon:'+(Join-Path $PSScriptRoot 'app/assets/pets-utility-paw.ico')) @references @sources
if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
Copy-Item (Join-Path $PSScriptRoot 'app/assets') $Destination -Recurse -Force
foreach($folder in @('library','animations')){if(!(Test-Path (Join-Path $Destination $folder))){Copy-Item (Join-Path $PSScriptRoot ('app/'+$folder)) $Destination -Recurse}}
if(!(Test-Path (Join-Path $Destination 'settings.json'))){Copy-Item (Join-Path $PSScriptRoot 'app/settings.default.json') (Join-Path $Destination 'settings.json')}
if(Test-Path (Join-Path $PSScriptRoot 'README.md')){Copy-Item (Join-Path $PSScriptRoot 'README.md') $Destination -Force}
Write-Output ('Built '+(Join-Path $Destination 'PetsUtility.exe'))
