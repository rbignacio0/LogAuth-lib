<#
.SYNOPSIS
Builds and deploys the LogAuth sample API in local Docker.

.DESCRIPTION
Publishes the app on 127.0.0.1:8085 without changing the existing nginx
container. The database password is read from the DB_PASSWORD environment
variable or requested securely when the script runs.

.EXAMPLE
.\deploy.ps1

.EXAMPLE
.\deploy.ps1 -DbHost host.docker.internal -DbPort 5433 -AuthServerBaseUrl http://host.docker.internal:3000
#>
[CmdletBinding()]
param(
    [ValidatePattern('^[a-zA-Z0-9][a-zA-Z0-9_.-]*$')]
    [string]$ContainerName = 'logauth-lib',

    [ValidatePattern('^[a-zA-Z0-9][a-zA-Z0-9_.-]*$')]
    [string]$ImageName = 'logauth-lib-sample',

    [ValidateRange(1, 65535)]
    [int]$HostPort = 8085,

    [string]$DbHost = 'host.docker.internal',

    [ValidateRange(1, 65535)]
    [int]$DbPort = 5433,

    [string]$DbName = 'uuid-ossp',

    [string]$DbUser = 'postgres',

    [string]$AuthServerBaseUrl = 'http://host.docker.internal:3000',

    [string]$SupabaseUrl = 'https://cmzaefkowoheteqnnbpe.supabase.co/rest/v1/',

    [ValidateRange(10, 600)]
    [int]$HealthTimeoutSeconds = 120
)

$ErrorActionPreference = 'Stop'

function Invoke-Docker {
    param([string[]]$DockerArgs)

    & docker @DockerArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Docker command failed with exit code $LASTEXITCODE`: docker $($DockerArgs -join ' ')"
    }
}

function Test-ContainerExists {
    param([string]$Name)

    $names = @(Invoke-Docker -DockerArgs @(
            'ps', '-a', '--filter', "name=^/$Name$", '--format', '{{.Names}}'
        ))
    return $names -contains $Name
}

if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
    throw 'Docker CLI was not found. Install Docker Desktop and ensure its engine is running.'
}

$dockerfile = Join-Path $PSScriptRoot 'Dockerfile'
if (-not (Test-Path -LiteralPath $dockerfile)) {
    throw "Dockerfile was not found: $dockerfile"
}

$backupContainerName = "$ContainerName-previous"
if (Test-ContainerExists -Name $backupContainerName) {
    throw "Container '$backupContainerName' already exists. Inspect it and remove or rename it before deploying."
}

$originalDbPassword = $env:DB_PASSWORD
$smtpEnvironmentNames = @(
    'SMTP_HOST',
    'SMTP_PORT',
    'SMTP_USERNAME',
    'SMTP_PASSWORD',
    'SMTP_FROM_ADDRESS',
    'SMTP_FROM_NAME',
    'SMTPBOX_API_KEY',
    'SMTPBOX_INBOX_ID',
    'SMTP_ENCRYPTION'
)
$originalSmtpEnvironment = @{}
foreach ($name in $smtpEnvironmentNames) {
    $originalSmtpEnvironment[$name] = [Environment]::GetEnvironmentVariable($name)
}
$containerEnvironmentNames = @(
    'Email__SmtpHost',
    'Email__SmtpPort',
    'Email__EnableSsl',
    'Email__Username',
    'Email__Password',
    'Email__FromAddress',
    'Email__FromName',
    'Email__SmtpBoxApiKey',
    'Email__SmtpBoxInboxId',
    'Email__VerificationBaseUrl',
    'Supabase__AnonKey',
    'Supabase__CallbackUrl',
    'DatabaseLogging__AuditEnabled',
    'DatabaseLogging__ErrorEnabled',
    'DatabaseLogging__RetentionDays'
)
$originalContainerEnvironment = @{}
foreach ($name in $containerEnvironmentNames) {
    $originalContainerEnvironment[$name] = [Environment]::GetEnvironmentVariable($name)
}
$securePassword = $null
$passwordText = $originalDbPassword
if ([string]::IsNullOrWhiteSpace($passwordText)) {
    $securePassword = Read-Host 'PostgreSQL password' -AsSecureString
    $passwordText = [System.Net.NetworkCredential]::new('', $securePassword).Password
}

if ([string]::IsNullOrEmpty($passwordText)) {
    throw 'A non-empty PostgreSQL password is required.'
}

$renamedPreviousContainer = $false
try {
    Write-Host "Building image '$ImageName'..."
    Invoke-Docker -DockerArgs @(
        'build', '--tag', $ImageName, '--file', $dockerfile, $PSScriptRoot
    )

    $smtpMappings = @(
        @{ Source = 'SMTP_HOST'; Target = 'Email__SmtpHost' },
        @{ Source = 'SMTP_PORT'; Target = 'Email__SmtpPort' },
        @{ Source = 'SMTP_USERNAME'; Target = 'Email__Username' },
        @{ Source = 'SMTP_PASSWORD'; Target = 'Email__Password' },
        @{ Source = 'SMTP_FROM_ADDRESS'; Target = 'Email__FromAddress' },
        @{ Source = 'SMTP_FROM_NAME'; Target = 'Email__FromName' },
        @{ Source = 'SMTPBOX_API_KEY'; Target = 'Email__SmtpBoxApiKey' },
        @{ Source = 'SMTPBOX_INBOX_ID'; Target = 'Email__SmtpBoxInboxId' }
    )
    $localSmtpSettingsPath = Join-Path $PSScriptRoot '.env.local'
    if (Test-Path -LiteralPath $localSmtpSettingsPath) {
        $allowedLocalSettings = @($smtpMappings.Source) + @(
            'SMTP_ENCRYPTION',
            'SUPABASE_ANON_KEY',
            'SUPABASE_CALLBACK_URL',
            'SUPABASE_PROVIDER_CALLBACK_URL'
        )
        foreach ($line in Get-Content -LiteralPath $localSmtpSettingsPath) {
            $setting = $line.Trim()
            if ([string]::IsNullOrWhiteSpace($setting) -or $setting.StartsWith('#')) {
                continue
            }

            $separatorIndex = $setting.IndexOf('=')
            if ($separatorIndex -lt 1) {
                throw "Invalid setting in '$localSmtpSettingsPath'. Expected NAME=VALUE."
            }

            $name = $setting.Substring(0, $separatorIndex).Trim()
            $value = $setting.Substring($separatorIndex + 1).Trim()
            if ($name -notin $allowedLocalSettings) {
                throw "Unsupported setting '$name' in '$localSmtpSettingsPath'."
            }

            if ($value.Length -ge 2 -and
                (($value.StartsWith('"') -and $value.EndsWith('"')) -or
                ($value.StartsWith("'") -and $value.EndsWith("'")))) {
                $value = $value.Substring(1, $value.Length - 2)
            }

            if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($name))) {
                [Environment]::SetEnvironmentVariable($name, $value)
            }
        }
    }

    foreach ($mapping in $smtpMappings) {
        $sourceValue = [Environment]::GetEnvironmentVariable($mapping.Source)
        $targetValue = [Environment]::GetEnvironmentVariable($mapping.Target)
        if ([string]::IsNullOrWhiteSpace($targetValue) -and
            -not [string]::IsNullOrWhiteSpace($sourceValue)) {
            [Environment]::SetEnvironmentVariable($mapping.Target, $sourceValue)
        }
    }

    $smtpEncryption = [Environment]::GetEnvironmentVariable('SMTP_ENCRYPTION')
    if (-not [string]::IsNullOrWhiteSpace($smtpEncryption) -and
        [string]::IsNullOrWhiteSpace($env:Email__EnableSsl)) {
        switch ($smtpEncryption.Trim().ToLowerInvariant()) {
            { $_ -in 'tls', 'ssl' } { $env:Email__EnableSsl = 'true'; break }
            { $_ -in 'none', 'off' } { $env:Email__EnableSsl = 'false'; break }
            default { throw 'SMTP_ENCRYPTION must be tls, ssl, none, or off.' }
        }
    }

    $verificationBaseUrl = $env:Email__VerificationBaseUrl
    if ([string]::IsNullOrWhiteSpace($verificationBaseUrl)) {
        $verificationBaseUrl = "http://logauth-lib.localhost:${HostPort}/verify-email"
    }

    if ([string]::IsNullOrWhiteSpace($env:Supabase__AnonKey) -and
        -not [string]::IsNullOrWhiteSpace($env:SUPABASE_ANON_KEY)) {
        $env:Supabase__AnonKey = $env:SUPABASE_ANON_KEY
    }

    if ([string]::IsNullOrWhiteSpace($env:Supabase__CallbackUrl) -and
        -not [string]::IsNullOrWhiteSpace($env:SUPABASE_CALLBACK_URL)) {
        $env:Supabase__CallbackUrl = $env:SUPABASE_CALLBACK_URL
    }

    if ([string]::IsNullOrWhiteSpace($env:Supabase__AnonKey)) {
        throw 'Supabase:AnonKey is not configured. Set SUPABASE_ANON_KEY in the process environment or .env.local before deploying.'
    }

    $supabaseCallbackUrl = $env:Supabase__CallbackUrl
    if ([string]::IsNullOrWhiteSpace($supabaseCallbackUrl)) {
        $supabaseCallbackUrl = "http://logauth-lib.localhost:${HostPort}/auth/callback"
    }

    if ([string]::IsNullOrWhiteSpace($env:DatabaseLogging__AuditEnabled)) {
        $env:DatabaseLogging__AuditEnabled = 'true'
    }
    if ([string]::IsNullOrWhiteSpace($env:DatabaseLogging__ErrorEnabled)) {
        $env:DatabaseLogging__ErrorEnabled = 'true'
    }
    if ([string]::IsNullOrWhiteSpace($env:DatabaseLogging__RetentionDays)) {
        $env:DatabaseLogging__RetentionDays = '30'
    }

    $env:DB_PASSWORD = $passwordText
    $passwordText = $null

    if (Test-ContainerExists -Name $ContainerName) {
        Write-Host "Preserving the current '$ContainerName' container for rollback..."
        Invoke-Docker -DockerArgs @('rename', $ContainerName, $backupContainerName)
        $renamedPreviousContainer = $true
        Invoke-Docker -DockerArgs @('stop', $backupContainerName)
    }

    Write-Host "Starting '$ContainerName' on port $HostPort..."
    Invoke-Docker -DockerArgs @(
        'run', '--detach',
        '--name', $ContainerName,
        '--restart', 'unless-stopped',
        '--publish', "127.0.0.1:${HostPort}:8080",
        '--env', 'ASPNETCORE_URLS=http://+:8080',
        '--env', 'ASPNETCORE_ENVIRONMENT=Development',
        '--env', "AuthServer__BaseUrl=$AuthServerBaseUrl",
        '--env', "Supabase__Url=$SupabaseUrl",
        '--env', 'Supabase__AnonKey',
        '--env', "Supabase__CallbackUrl=$supabaseCallbackUrl",
        '--env', 'Email__SmtpHost',
        '--env', 'Email__SmtpPort',
        '--env', 'Email__EnableSsl',
        '--env', 'Email__Username',
        '--env', 'Email__Password',
        '--env', 'Email__FromAddress',
        '--env', 'Email__FromName',
        '--env', 'Email__SmtpBoxApiKey',
        '--env', 'Email__SmtpBoxInboxId',
        '--env', "Email__VerificationBaseUrl=$verificationBaseUrl",
        '--env', 'DatabaseLogging__AuditEnabled',
        '--env', 'DatabaseLogging__ErrorEnabled',
        '--env', 'DatabaseLogging__RetentionDays',
        '--env', "DB_HOST=$DbHost",
        '--env', "DB_PORT=$DbPort",
        '--env', "DB_NAME=$DbName",
        '--env', "DB_USER=$DbUser",
        '--env', 'DB_PASSWORD',
        $ImageName
    )

    $healthUri = "http://127.0.0.1:$HostPort/swagger/v1/swagger.json"
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($HealthTimeoutSeconds)
    $healthy = $false
    do {
        try {
            $null = Invoke-WebRequest -Uri $healthUri -UseBasicParsing -TimeoutSec 5
            $healthy = $true
            break
        }
        catch {
            Start-Sleep -Seconds 2
        }
    } while ([DateTimeOffset]::UtcNow -lt $deadline)

    if (-not $healthy) {
        throw "The app did not become ready at $healthUri within $HealthTimeoutSeconds seconds."
    }

    foreach ($assetPath in @(
            '/assets/company-logo.png',
            '/assets/favicon.ico',
            '/assets/favicon.png',
            '/assets/apple-touch-icon.png'
        )) {
        $assetUri = "http://127.0.0.1:${HostPort}${assetPath}"
        $assetResponse = Invoke-WebRequest -Uri $assetUri -UseBasicParsing -TimeoutSec 5
        if ($assetResponse.StatusCode -ne 200 -or $assetResponse.RawContentLength -le 0) {
            throw "Static asset '$assetPath' is missing or empty at $assetUri."
        }
    }

    if ($renamedPreviousContainer) {
        Invoke-Docker -DockerArgs @('rm', $backupContainerName)
        $renamedPreviousContainer = $false
    }

    Write-Host ''
    Write-Host 'Deployment is ready:'
    Write-Host "  OAuth callback: $supabaseCallbackUrl"
    Write-Host "  Swagger: http://logauth-lib.localhost:$HostPort/swagger"
    Write-Host "  API:     http://logauth-lib.localhost:$HostPort/api/v1"
    Write-Host "  Logs:    docker logs --follow $ContainerName"
    Write-Host 'The existing nginx container was left unchanged.'
}
catch {
    $deploymentError = $_
    if (Test-ContainerExists -Name $ContainerName) {
        & docker rm --force $ContainerName | Out-Null
    }
    if ($renamedPreviousContainer -and (Test-ContainerExists -Name $backupContainerName)) {
        Invoke-Docker -DockerArgs @('rename', $backupContainerName, $ContainerName)
        Invoke-Docker -DockerArgs @('start', $ContainerName)
        Write-Warning "Deployment failed; the previous '$ContainerName' container was restored."
    }
    throw $deploymentError
}
finally {
    if ($null -eq $originalDbPassword) {
        Remove-Item Env:\DB_PASSWORD -ErrorAction SilentlyContinue
    }
    else {
        $env:DB_PASSWORD = $originalDbPassword
    }
    foreach ($name in $containerEnvironmentNames) {
        [Environment]::SetEnvironmentVariable($name, $originalContainerEnvironment[$name])
    }
    foreach ($name in $smtpEnvironmentNames) {
        [Environment]::SetEnvironmentVariable($name, $originalSmtpEnvironment[$name])
    }
    if ($null -ne $securePassword) {
        $securePassword.Dispose()
    }
    $passwordText = $null
}
