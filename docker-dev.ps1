# Shared helpers for test.ps1 and run.ps1.
# Windows Smart App Control blocks unsigned programs built on this PC, so the
# project is built and run inside Microsoft's .NET 10 SDK Linux container instead.
# The repo is mounted read-only and copied inside the container without bin/obj,
# so Windows and Linux build outputs never mix. NuGet packages are cached in a
# Docker volume to keep later runs fast.

$ErrorActionPreference = 'Stop'
$Image = 'mcr.microsoft.com/dotnet/sdk:10.0'
$Root = $PSScriptRoot

function Assert-DockerRunning {
    docker info --format '{{.ServerVersion}}' *> $null
    if ($LASTEXITCODE -ne 0) {
        throw 'Docker engine is not running. Open Docker Desktop, wait for "Engine running", then try again.'
    }
}

function Get-CopySourceCommand {
    'mkdir -p /src && tar -C /repo --exclude=bin --exclude=obj --exclude=.git -cf - . | tar -C /src -xf - && cd /src'
}
