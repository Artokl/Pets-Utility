param([string]$Destination=(Join-Path $PSScriptRoot 'outputs'))
$ErrorActionPreference='Stop'
$stage=Join-Path $PSScriptRoot ('work/package-'+[Guid]::NewGuid().ToString('N'))
$app=Join-Path $stage 'PetsUtility'
& (Join-Path $PSScriptRoot 'build.ps1') -Destination $app
$version=[Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $app 'PetsUtility.exe')).FileVersion -replace '\.0$',''
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
$zip=Join-Path $Destination ('PetsUtility-'+$version+'-Windows.zip')
Compress-Archive -LiteralPath $app -DestinationPath $zip -Force
$digest=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText((Join-Path $Destination 'SHA256SUMS.txt'),($digest+'  '+[IO.Path]::GetFileName($zip)+[Environment]::NewLine),(New-Object Text.UTF8Encoding($false)))
Write-Output $zip
