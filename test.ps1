<#
.SYNOPSIS
Runs the LogAuth.Client unit tests.

.PARAMETER RegistrationOnly
Runs only RegistrationServiceTests, including verification-email failure cleanup.
#>
[CmdletBinding()]
param(
    [switch]$RegistrationOnly
)

$ErrorActionPreference = 'Stop'
$projectPath = Join-Path $PSScriptRoot 'src\LogAuth.Client.Tests\LogAuth.Client.Tests.csproj'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '.NET SDK was not found. Install the .NET 9 SDK before running tests.'
}

if (-not (Test-Path -LiteralPath $projectPath)) {
    throw "Test project was not found: $projectPath"
}

$testArguments = @('test', $projectPath)
if ($RegistrationOnly) {
    $testArguments += @('--filter', 'FullyQualifiedName~RegistrationServiceTests')
}

& dotnet @testArguments
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}
