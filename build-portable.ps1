$ErrorActionPreference = 'Stop'

$projectRoot = (Resolve-Path $PSScriptRoot).Path
$engineDirectory = Join-Path $projectRoot 'engine'
$pythonDirectory = Join-Path $engineDirectory 'python'
$embeddedPython = Join-Path $pythonDirectory 'python.exe'
$runtimeVersion = '3.13.17'

if (-not (Test-Path -LiteralPath $embeddedPython)) {
    $runtimeArchive = Join-Path $env:TEMP "python-$runtimeVersion-embed-amd64.zip"
    $runtimeUrl = "https://www.python.org/ftp/python/$runtimeVersion/python-$runtimeVersion-embed-amd64.zip"
    Invoke-WebRequest -Uri $runtimeUrl -OutFile $runtimeArchive
    New-Item -ItemType Directory -Path $pythonDirectory -Force | Out-Null
    Expand-Archive -LiteralPath $runtimeArchive -DestinationPath $pythonDirectory -Force
}

$sitePackages = Join-Path $pythonDirectory 'Lib\site-packages'
New-Item -ItemType Directory -Path $sitePackages -Force | Out-Null
$pthFile = Join-Path $pythonDirectory 'python313._pth'
$pthLines = @(Get-Content -LiteralPath $pthFile)
$pthLines = @($pthLines | ForEach-Object {
    if ($_ -match '^\s*#?\s*import site\s*$') { 'import site' } else { $_ }
})
if ($pthLines -notcontains 'Lib\site-packages') { $pthLines += 'Lib\site-packages' }
$pthLines | Set-Content -Encoding ascii -LiteralPath $pthFile

$dependencyMarker = Join-Path $sitePackages '.musicdl-dependencies-ready'
if (-not (Test-Path -LiteralPath $dependencyMarker)) {
    py -3.13 -m pip install --disable-pip-version-check --no-compile --no-warn-script-location --target $sitePackages -r (Join-Path $engineDirectory 'vendor\requirements.txt') -r (Join-Path $engineDirectory 'requirements-portable.txt')
    New-Item -ItemType File -Path $dependencyMarker -Force | Out-Null
}
dotnet publish (Join-Path $projectRoot 'MusicDL.Portable.csproj') -c Release -r win-x64 --self-contained -o (Join-Path $projectRoot 'dist\MusicDL.Portable')
Copy-Item (Join-Path $projectRoot 'README.md') (Join-Path $projectRoot 'dist\MusicDL.Portable\README.md') -Force
Copy-Item (Join-Path $projectRoot 'LICENSE') (Join-Path $projectRoot 'dist\MusicDL.Portable\LICENSE') -Force
Copy-Item (Join-Path $projectRoot 'THIRD-PARTY-NOTICES.md') (Join-Path $projectRoot 'dist\MusicDL.Portable\THIRD-PARTY-NOTICES.md') -Force
