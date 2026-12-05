param([string]$Destination=(Join-Path $PSScriptRoot 'outputs'))
$ErrorActionPreference='Stop'
$stage=Join-Path $PSScriptRoot ('work/package-'+[Guid]::NewGuid().ToString('N'))
$app=Join-Path $stage 'PetsUtility'
& (Join-Path $PSScriptRoot 'build.ps1') -Destination $app
$catalog=Get-Content (Join-Path $app 'library/catalog.json') -Raw | ConvertFrom-Json
$settings=Get-Content (Join-Path $app 'settings.json') -Raw | ConvertFrom-Json
if($catalog.Pets.Count -ne 9 -or @($catalog.Pets | Where-Object {$_.Id -eq 'shifr' -or $_.IsCustom}).Count -ne 0 -or @($settings.CustomAnimations).Count -ne 0){throw 'Public package must contain only nine stock pets and neutral settings'}
$version=[Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $app 'PetsUtility.exe')).FileVersion -replace '\.0$',''
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
$zip=Join-Path $Destination ('PetsUtility-'+$version+'-Windows.zip')
Compress-Archive -LiteralPath $app -DestinationPath $zip -Force
$digest=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText((Join-Path $Destination 'SHA256SUMS.txt'),($digest+'  '+[IO.Path]::GetFileName($zip)+[Environment]::NewLine),(New-Object Text.UTF8Encoding($false)))
Write-Output $zip
