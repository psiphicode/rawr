[CmdletBinding()]
param(
    [string] $OutputPath,
    [string] $PublishedDirectory
)

$ErrorActionPreference = 'Stop'
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if (!$OutputPath) { $OutputPath = Join-Path $repository 'artifacts/release/Rawr-win-x64.zip' }
$archivePath = [IO.Path]::GetFullPath($OutputPath)
$archiveDirectory = [IO.Path]::GetDirectoryName($archivePath)
[IO.Directory]::CreateDirectory($archiveDirectory) | Out-Null
$package = Join-Path $archiveDirectory ('.rawr-package-' + [Guid]::NewGuid().ToString('N'))
$temporaryZip = $package + '.zip'
$smoke = $package + '.smoke'
try {
    # Windows PowerShell defaults to backslashes in ZIP entries.
    [AppContext]::SetSwitch('Switch.System.IO.Compression.ZipFile.UseBackslash', $false)
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    if ($PublishedDirectory) {
        $published = Get-Item -LiteralPath $PublishedDirectory
        [IO.Directory]::CreateDirectory($package) | Out-Null
        Copy-Item -LiteralPath (Join-Path $published.FullName 'Rawr.exe') -Destination $package
        Copy-Item -LiteralPath (Join-Path $published.FullName 'Resources') -Destination $package -Recurse
    }
    else {
        & dotnet publish (Join-Path $repository 'src/Rawr.Desktop/Rawr.Desktop.csproj') -c Release -r win-x64 --self-contained true -p:PublishProfile=ReleaseZip -p:RawrSkipArchive=true -m:1 -o $package --verbosity quiet
        if ($LASTEXITCODE -ne 0) { throw "Release publish failed with exit code $LASTEXITCODE." }
    }
    # A previously launched publish folder can contain this runtime-generated log.
    $delayFixLog = Join-Path $package 'Resources/dist/MenuInputDelayFix.log'
    if (Test-Path -LiteralPath $delayFixLog) { Remove-Item -LiteralPath $delayFixLog }
    $entries = @(Get-ChildItem -LiteralPath $package -Force)
    if ($entries.Count -ne 2 -or !(Test-Path -LiteralPath (Join-Path $package 'Rawr.exe') -PathType Leaf) -or
        !(Test-Path -LiteralPath (Join-Path $package 'Resources') -PathType Container)) {
        throw ('Release output must contain only Rawr.exe and Resources. Found: ' + ($entries.Name -join ', '))
    }
    # Exercise real preparation in a single-file process without developer DLLs on PATH.
    $profile = Join-Path $repository 'src/Rawr.Desktop/Properties/PublishProfiles/ReleaseZip.pubxml'
    & dotnet publish (Join-Path $repository 'tests/Rawr.Packaging.Smoke/Rawr.Packaging.Smoke.csproj') -c Release -r win-x64 --self-contained true "-p:PublishProfileFullPath=$profile" -p:RawrSkipArchive=true -m:1 -o $smoke --verbosity quiet
    if ($LASTEXITCODE -ne 0) { throw "Release smoke publish failed with exit code $LASTEXITCODE." }
    Copy-Item -LiteralPath (Join-Path $package 'Resources') -Destination $smoke -Recurse -Force
    $originalPath = $env:PATH
    $originalExtraction = $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR
    try {
        $env:PATH = (Join-Path $env:SystemRoot 'System32') + ';' + $env:SystemRoot
        $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = Join-Path $smoke 'native-extraction'
        Push-Location -LiteralPath $smoke
        try {
            & (Join-Path $smoke 'Rawr.Packaging.Smoke.exe')
            if ($LASTEXITCODE -ne 0) { throw "Release preparation smoke test failed with exit code $LASTEXITCODE." }
        }
        finally { Pop-Location }
    }
    finally {
        $env:PATH = $originalPath
        $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = $originalExtraction
    }
    [IO.Compression.ZipFile]::CreateFromDirectory($package, $temporaryZip, [IO.Compression.CompressionLevel]::Optimal, $false)
    $zip = [IO.Compression.ZipFile]::OpenRead($temporaryZip)
    try {
        if (!($zip.Entries.FullName -contains 'Rawr.exe') -or
            @($zip.Entries | Where-Object { $_.FullName -ne 'Rawr.exe' -and !$_.FullName.StartsWith('Resources/') }).Count -ne 0) {
            throw 'The release ZIP contains unexpected entries.'
        }
    }
    finally { $zip.Dispose() }
    Move-Item -LiteralPath $temporaryZip -Destination $archivePath -Force
    Get-Item -LiteralPath $archivePath
}
finally {
    # Only remove the unique staging folder created by this invocation.
    $resolvedPackage = [IO.Path]::GetFullPath($package)
    if ([IO.Path]::GetDirectoryName($resolvedPackage) -ne $archiveDirectory -or
        ![IO.Path]::GetFileName($resolvedPackage).StartsWith('.rawr-package-')) {
        throw 'Refusing to clean a staging path outside the archive directory.'
    }
    if (Test-Path -LiteralPath $resolvedPackage) { Remove-Item -LiteralPath $resolvedPackage -Recurse -Force }
    $resolvedSmoke = [IO.Path]::GetFullPath($smoke)
    if ($resolvedSmoke -ne $resolvedPackage + '.smoke') { throw 'Refusing to clean an unexpected smoke directory.' }
    if (Test-Path -LiteralPath $resolvedSmoke) { Remove-Item -LiteralPath $resolvedSmoke -Recurse -Force }
    if (Test-Path -LiteralPath $temporaryZip) { Remove-Item -LiteralPath $temporaryZip -Force }
}
