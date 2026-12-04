$ErrorActionPreference = "Stop"

# Repository and packaging paths.
$repoRoot = Split-Path -Parent $PSScriptRoot

$projectPath = Join-Path $repoRoot "Twain.Desktop\Twain.Desktop.csproj"

$publishDir = Join-Path $repoRoot "artifacts\Twain\win-x64"

$outputDir = Join-Path $repoRoot "artifacts\Releases"
$iconPath = Join-Path $repoRoot "Twain.UI\Assets\Twainlogo.ico"

Push-Location $repoRoot

try
   {
    # Verify that the application icon exists.
    if (-not (Test-Path $iconPath -PathType Leaf))
   {
    throw "Twain application icon was not found: $iconPath"
   }
    # Restore repository-local packaging tools.
    Write-Host "Restoring packaging tools..."

    dotnet tool restore

    if ($LASTEXITCODE -ne 0)
    {
        throw "Tool restoration failed with exit code $LASTEXITCODE."
    }

    # Obtain the application version from NBGV.
    Write-Host "Reading Twain version from NBGV..."

    $versionJson = dotnet tool run nbgv -- get-version --format json

    if ($LASTEXITCODE -ne 0)
    {
        throw "NBGV failed with exit code $LASTEXITCODE."
    }

    $versionInfo = $versionJson | ConvertFrom-Json

    $twainVersion = $versionInfo.SimpleVersion

    if ([string]::IsNullOrWhiteSpace($twainVersion))
    {
        throw "Unable to determine the Twain release version."
    }

    Write-Host ""
    Write-Host "Packaging Twain version $twainVersion"
    Write-Host "Build version: $($versionInfo.Version)"
    Write-Host "Runtime: win-x64"
    Write-Host ""

    # Remove previous application publish output.
    if (Test-Path $publishDir)
    {
        Write-Host "Cleaning previous publish output..."

        Remove-Item $publishDir -Recurse -Force
    }

    # Publish the self-contained Windows application.
    Write-Host "Publishing Twain.Desktop..."

    dotnet publish $projectPath `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=false `
        -o $publishDir

    if ($LASTEXITCODE -ne 0)
    {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }

    # Verify that the application executable exists.
    $mainExe = Join-Path $publishDir "Twain.Desktop.exe"

    if (-not (Test-Path $mainExe -PathType Leaf))
    {
        throw "Published Twain executable was not found."
    }

    # Create the package output directory if necessary.
    if (-not (Test-Path $outputDir))
    {
        Write-Host "Creating Velopack output directory..."

        New-Item -ItemType Directory `
            -Force `
            -Path $outputDir | Out-Null
    }

    # Generate the Velopack release packages.
    Write-Host "Creating Velopack package..."

    dotnet tool run vpk -- pack `
     --packId Twain `
     --packVersion $twainVersion `
     --packDir $publishDir `
     --mainExe Twain.Desktop.exe `
     --packTitle Twain `
     --runtime win-x64 `
     --icon $iconPath `
     --outputDir $outputDir

    if ($LASTEXITCODE -ne 0)
    {
        throw "Velopack packaging failed with exit code $LASTEXITCODE."
    }

    Write-Host ""
    Write-Host "Twain $twainVersion packaged successfully."
    Write-Host "Application output: $publishDir"
    Write-Host "Release packages: $outputDir"
}
finally
{
    Pop-Location
}