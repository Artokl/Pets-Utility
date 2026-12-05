param([Parameter(Mandatory=$true)][string]$WorkDirectory)
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Path $WorkDirectory -Force | Out-Null
$framework=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$compiler=Join-Path $framework 'csc.exe'
$references=@('System.dll','System.Xaml.dll') | ForEach-Object {'/reference:'+(Join-Path $framework $_)}
$references+=@('WindowsBase.dll','PresentationCore.dll','PresentationFramework.dll') | ForEach-Object {'/reference:'+(Join-Path $framework ('WPF/'+$_))}
$generator=Join-Path $WorkDirectory 'BuildIcon.exe'
& $compiler /nologo /target:exe ('/out:'+$generator) @references (Join-Path $PSScriptRoot 'tools/BuildIcon.cs')
if($LASTEXITCODE -ne 0){throw 'Icon generator compilation failed'}
& $generator (Join-Path $PSScriptRoot 'assets/pets-utility-paw.xaml') (Join-Path $PSScriptRoot 'assets/pets-utility-paw.ico') (Join-Path $WorkDirectory 'paw-preview.png')
if($LASTEXITCODE -ne 0){throw 'Icon rendering failed'}
& $generator (Join-Path $PSScriptRoot 'assets/pets-utility-paw.xaml') (Join-Path $PSScriptRoot 'assets/pets-utility-desktop.ico') (Join-Path $WorkDirectory 'desktop-paw-preview.png') '#8E6BC9'
if($LASTEXITCODE -ne 0){throw 'Desktop icon rendering failed'}
