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
$stagingRoot = Join-Path $projectRoot ('.artifacts\publish-' + [Guid]::NewGuid().ToString('N'))
$staging = Join-Path $stagingRoot 'MusicDL.Portable'
New-Item -ItemType Directory -Path $staging -Force | Out-Null
dotnet publish (Join-Path $projectRoot 'MusicDL.Portable.csproj') -c Release -r win-x64 --self-contained -o $staging "-p:PathMap=$projectRoot=/_/" -p:DebugType=None -p:DebugSymbols=false
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }
foreach ($name in @('README.md', 'LICENSE', 'THIRD-PARTY-NOTICES.md')) {
    Copy-Item -LiteralPath (Join-Path $projectRoot $name) -Destination (Join-Path $staging $name) -Force
}

# Remove generated Python caches and machine-specific entry-point launchers from the staging copy.
$stagedEngine = Join-Path $staging 'engine'
Get-ChildItem -LiteralPath $stagedEngine -Recurse -File -Include '*.pyc', '*.pyo' | Remove-Item -Force
$sitePackages = Join-Path $staging 'engine\python\Lib\site-packages'
if (Test-Path -LiteralPath $sitePackages) {
    $launcherDirectory = Join-Path $sitePackages 'bin'
    if (Test-Path -LiteralPath $launcherDirectory) {
        Get-ChildItem -LiteralPath $launcherDirectory -File -Filter '*.exe' | Remove-Item -Force
    }
}
$zip = Join-Path $stagingRoot 'MusicDL.Portable.zip'
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($staging, $zip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
$dist = Join-Path $projectRoot 'dist'
New-Item -ItemType Directory -Path $dist -Force | Out-Null
$backup = Join-Path $stagingRoot 'previous'
New-Item -ItemType Directory -Path $backup -Force | Out-Null
foreach ($name in @('MusicDL.Portable', 'MusicDL.Portable.zip')) {
    $destination = Join-Path $dist $name
    if (Test-Path -LiteralPath $destination) {
        Move-Item -LiteralPath $destination -Destination (Join-Path $backup $name)
    }
    Move-Item -LiteralPath (Join-Path $stagingRoot $name) -Destination $destination
}
