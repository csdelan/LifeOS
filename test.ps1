#!/usr/bin/env pwsh
#Requires -Version 7.0
<#
.SYNOPSIS
    Runs the Life Kernel test suite. Integration tests use Testcontainers, so a
    working Docker daemon must be reachable.

.DESCRIPTION
    The tests are xUnit v3 running on Microsoft.Testing.Platform (MTP). They are
    executed by running the test project directly — xUnit's recommended way to
    run an MTP test application — rather than through `dotnet test`, whose MTP
    orchestrator does not currently discover xUnit v3 tests on this toolchain.

.EXAMPLE
    ./test.ps1
    Runs every test.

.EXAMPLE
    ./test.ps1 --filter-class LifeOs.Tests.SmokeTests
    Passes extra arguments straight through to the test runner. See the runner's
    options with:  ./test.ps1 --help

.EXAMPLE
    ./test.ps1 -Utc --filter-class LifeOs.Tests.SmokeTests
    Runs them on Linux in UTC, as CI does: in the .NET image the Dockerfile builds with, on a
    copy of the working tree. .NET on Windows ignores the TZ variable, so setting it there
    changes nothing.
#>
[CmdletBinding()]
param(
    [switch] $Utc,

    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]] $TestArgs
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$testProject = Join-Path $root 'tests' 'LifeOs.Tests' 'LifeOs.Tests.csproj'

# Quieten first-run telemetry banners in the runner output.
$env:TESTINGPLATFORM_TELEMETRY_OPTOUT = '1'

if ($Utc) {
    # The files as CI checks them out: what git would commit now, with its line endings, taken
    # through an index of its own so nothing gets staged.
    $temp = Join-Path ([IO.Path]::GetTempPath()) "lifeos-utc-$([guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory $temp | Out-Null
    try {
        $env:GIT_INDEX_FILE = Join-Path $temp 'index'
        git -C $root read-tree HEAD
        if ($LASTEXITCODE -eq 0) { git -C $root add --all -- . ':!.claude' 2>$null }
        if ($LASTEXITCODE -eq 0) { $tree = git -C $root write-tree }
        if ($LASTEXITCODE -eq 0) {
            git -C $root -c core.autocrlf=false -c core.eol=lf archive --format=tar --output (Join-Path $temp 'repo.tar') $tree
        }
        if ($LASTEXITCODE -ne 0) { throw "git couldn't copy the working tree (exit code $LASTEXITCODE)." }
        Remove-Item Env:GIT_INDEX_FILE

        # The tests start Postgres beside this container and reach it on localhost, as in CI: LifeOS
        # treats no other host as local. That takes the host's network and the engine's own socket
        # (.raw). Through the usual one, Docker Desktop opens Postgres's port on Windows only, and
        # connections that go round by Windows time out now and then. The volume keeps the NuGet
        # packages between runs.
        $run = 'mkdir /repo && tar -xf /in/repo.tar -C /repo && cd /repo && echo "Time zone: $(date +%Z)" && ' +
            'exec dotnet run --project tests/LifeOs.Tests/LifeOs.Tests.csproj --configuration Release -- "$@"'
        Write-Host 'Testing on Linux in UTC ...' -ForegroundColor Cyan
        docker run --rm --network host --env TESTCONTAINERS_HOST_OVERRIDE=localhost `
            --volume "${temp}:/in:ro" `
            --volume /var/run/docker.sock.raw:/var/run/docker.sock `
            --volume lifeos-test-nuget:/root/.nuget/packages `
            --env TZ=UTC --env TESTINGPLATFORM_TELEMETRY_OPTOUT=1 `
            mcr.microsoft.com/dotnet/sdk:10.0 bash -c $run bash @TestArgs
        if ($LASTEXITCODE -ne 0) { throw "Tests failed with exit code $LASTEXITCODE." }
    }
    finally {
        Remove-Item Env:GIT_INDEX_FILE -ErrorAction SilentlyContinue
        Remove-Item -Recurse -Force $temp
    }

    return
}

Write-Host "Testing $testProject ..." -ForegroundColor Cyan
dotnet run --project $testProject -- @TestArgs
if ($LASTEXITCODE -ne 0) { throw "Tests failed with exit code $LASTEXITCODE." }
