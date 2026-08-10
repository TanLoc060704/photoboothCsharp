$ErrorActionPreference = 'Stop'

$projectDirectory = Split-Path -Parent $MyInvocation.MyCommand.Path
$executable = Join-Path $projectDirectory 'artifacts\photoboothC.exe'

Push-Location $projectDirectory
try {
    docker compose run --rm build
    if ($LASTEXITCODE -ne 0) {
        throw "Docker build failed with exit code $LASTEXITCODE."
    }

    if (-not (Test-Path -LiteralPath $executable)) {
        throw "Published executable was not found: $executable"
    }

    & $executable
}
finally {
    Pop-Location
}
