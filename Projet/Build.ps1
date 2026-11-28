[CmdletBinding(DefaultParameterSetName='Preview')]
param(
    [Parameter(ParameterSetName='Preview')][switch]$Preview,
    [Parameter(Mandatory,ParameterSetName='Store')][string]$PackageName,
    [Parameter(Mandatory,ParameterSetName='Store')][string]$Publisher,
    [Parameter(Mandatory,ParameterSetName='Store')][string]$PublisherDisplayName,
    [Parameter(ParameterSetName='Store')][string]$DisplayName,
    [switch]$StoreListingLive,
    [string]$OutDir = (Join-Path $PSScriptRoot 'release')
)
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'App\DeclicEmoji.csproj'
$programFiles86 = [Environment]::GetFolderPath('ProgramFilesX86')
$vswhere = Join-Path $programFiles86 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = $null
if (Test-Path -LiteralPath $vswhere) {
    $msbuild = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\Current\Bin\MSBuild.exe' | Select-Object -First 1
}
if (!$msbuild) { $msbuild = (Get-Command MSBuild.exe -ErrorAction Stop).Source }
$listingLive = $StoreListingLive.IsPresent.ToString().ToLowerInvariant()
& $msbuild $project /t:Rebuild /p:Configuration=Release "/p:StoreListingLive=$listingLive" /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { throw 'MSBuild failed.' }

$sdkRoot = (Get-ItemProperty -Path 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots' -ErrorAction SilentlyContinue).KitsRoot10
if (!$sdkRoot) { $sdkRoot = Join-Path $programFiles86 'Windows Kits\10' }
$sdkVersions = Get-ChildItem -Directory -LiteralPath (Join-Path $sdkRoot 'bin') | Where-Object { $_.Name -match '^\d+\.\d+\.\d+\.\d+$' } | Sort-Object { [version]$_.Name } -Descending
$pack = $sdkVersions | ForEach-Object { Join-Path $_.FullName 'x64\makeappx.exe' } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (!$pack) { throw 'Install a Windows 10 or 11 SDK with MakeAppx.exe.' }
$outputDir = [IO.Directory]::CreateDirectory($OutDir).FullName
$metadata = [IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'App\obj\Store')).FullName
$manifest = New-Object Xml.XmlDocument
$manifest.Load((Join-Path $PSScriptRoot 'Store\AppxManifest.xml'))
$root = $manifest.DocumentElement
$identity = $root.SelectSingleNode("*[local-name()='Identity']")
$variant = 'Preview'
if ($PSCmdlet.ParameterSetName -eq 'Store') {
    $variant = 'Store'
    $identity.SetAttribute('Name', $PackageName)
    $identity.SetAttribute('Publisher', $Publisher)
    $root.SelectSingleNode("*[local-name()='Properties']/*[local-name()='PublisherDisplayName']").InnerText = $PublisherDisplayName
    if ($DisplayName) {
        $root.SelectSingleNode("*[local-name()='Properties']/*[local-name()='DisplayName']").InnerText = $DisplayName
        $root.SelectSingleNode("//*[local-name()='VisualElements']").SetAttribute('DisplayName', $DisplayName)
    }
}
$manifestPath = Join-Path $metadata 'AppxManifest.xml'
$manifest.Save($manifestPath)
$exe = Join-Path $outputDir 'DeclicEmoji.exe'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'App\bin\Release\DeclicEmoji.exe') -Destination $exe -Force
$map = @('[Files]', ('"{0}" "AppxManifest.xml"' -f $manifestPath), ('"{0}" "DeclicEmoji.exe"' -f $exe))
$map += Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Store\Assets') -File | Sort-Object Name | ForEach-Object { '"{0}" "Assets\{1}"' -f $_.FullName,$_.Name }
$mapPath = Join-Path $metadata 'Files.txt'
[IO.File]::WriteAllLines($mapPath, [string[]]$map, [Text.Encoding]::UTF8)
$version = [version]$identity.GetAttribute('Version')
$msix = Join-Path $outputDir ("DeclicEmoji-{0}-{1}-x64.msix" -f $version.ToString(3),$variant)
& $pack pack /f $mapPath /p $msix /o
if ($LASTEXITCODE -ne 0) { throw 'MSIX packaging failed.' }
Get-Item -LiteralPath $exe,$msix | Select-Object Name,Length
