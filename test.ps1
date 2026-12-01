# Builds the solution and runs all tests inside the .NET 10 container.
# Usage:  .\test.ps1
. "$PSScriptRoot\docker-dev.ps1"
Assert-DockerRunning

docker run --rm `
    -v "${Root}:/repo:ro" `
    -v queuelab-nuget:/root/.nuget/packages `
    $Image bash -c "$(Get-CopySourceCommand) && dotnet test QueueSimulator.Tests -c Release"
exit $LASTEXITCODE
