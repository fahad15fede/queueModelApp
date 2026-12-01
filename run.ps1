# Starts the app inside the .NET 10 container at http://localhost:5100
# Usage:  .\run.ps1          (press Ctrl+C to stop)
#         .\run.ps1 -Detach  (runs in the background; stop with: docker stop queuelab)
param([switch]$Detach)
. "$PSScriptRoot\docker-dev.ps1"
Assert-DockerRunning

docker rm -f queuelab *> $null
$mode = if ($Detach) { '-d' } else { '--init' }

docker run --rm $mode --name queuelab `
    -p 5100:5100 `
    -e ASPNETCORE_ENVIRONMENT=Development `
    -v "${Root}:/repo:ro" `
    -v queuelab-nuget:/root/.nuget/packages `
    $Image bash -c "$(Get-CopySourceCommand) && dotnet run --project QueueSimulator.Api -c Release --no-launch-profile -- --urls http://0.0.0.0:5100"

if ($Detach) { Write-Host 'Starting at http://localhost:5100 (first start takes about a minute). Stop with: docker stop queuelab' }
exit $LASTEXITCODE
