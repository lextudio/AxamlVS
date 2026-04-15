# Build script for generating release package (MSBuild from Visual Studio 2022 required)

Write-Output "Cleaning output folders..."

if (Test-Path -Path "output\")
{
  Remove-Item output\* -Recurse -Force
}

# Clean solution using dotnet (only for 'clean'; builds use VS2022 MSBuild)
dotnet clean AvaloniaVSExt.slnx --configuration Release

# Locate vswhere
$vswhere = Join-Path $env:ProgramFiles(x86) "Microsoft Visual Studio\Installer\vswhere.exe"
if (-not (Test-Path $vswhere))
{
  Write-Error "vswhere.exe not found at $vswhere. Install Visual Studio Installer or add vswhere to PATH."
  exit 1
}

# Find Visual Studio 2022 with MSBuild component; do NOT fall back to dotnet/msbuild
$vsInstallPath = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -version "[17.0,18.0)" -property installationPath
if ([string]::IsNullOrWhiteSpace($vsInstallPath))
{
  Write-Error "Visual Studio 2022 with MSBuild component not found. Install Visual Studio 2022 (include MSBuild component)."
  exit 1
}

$msBuildPath = Join-Path $vsInstallPath "MSBuild\Current\Bin\MSBuild.exe"
if (-not (Test-Path $msBuildPath))
{
  Write-Error "MSBuild.exe not found at expected path: $msBuildPath. Ensure Visual Studio 2022 is installed correctly."
  exit 1
}

Write-Host "Using MSBuild: $msBuildPath"

Write-Host "Cleaning..."
& $msBuildPath -t:Clean AvaloniaVSExt.slnx

Write-Host "Building..."
& $msBuildPath /restore AvaloniaVSExt.slnx /p:Configuration=Release

# Publish
Write-Output "Cleaning Publish folder.."

if (Test-Path -Path "publish\")
{
  Remove-Item publish\* -Recurse -Force
}
else
{
  New-Item -Path '.\publish' -ItemType Directory
}

$vsixSource = '.\output\Release\AvaloniaVS.VisualEditor.vsix'
if (-not (Test-Path $vsixSource))
{
  Write-Error "VSIX not found at $vsixSource. Build may have failed."
  exit 1
}

Move-Item -Path $vsixSource -Destination .\publish\AvaloniaVS.VisualEditor.vsix -Force
