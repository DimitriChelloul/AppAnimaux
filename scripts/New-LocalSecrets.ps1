param([string]$OutputPath = (Join-Path $PSScriptRoot '..\.env.local.txt'))

$ErrorActionPreference = 'Stop'

function New-Secret([int]$Bytes = 32) {
    $buffer = [byte[]]::new($Bytes)
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($buffer) } finally { $rng.Dispose() }
    [Convert]::ToBase64String($buffer)
}

$resolved = [System.IO.Path]::GetFullPath($OutputPath)
$root = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if (-not $resolved.StartsWith($root, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The local secrets file must remain inside this checkout.'
}

$postgresPassword = New-Secret
$rabbitPassword = New-Secret
$lines = @(
    '# Local only. Ignored by Git. Never embed this file in MAUI.'
    "APPANIMAUX_POSTGRES_PASSWORD=$postgresPassword"
    "APPANIMAUX_RABBITMQ_PASSWORD=$rabbitPassword"
    "RabbitMq__Password=$rabbitPassword"
    "Jwt__SigningKey=$(New-Secret 48)"
    "APPANIMAUX_E2E_PASSWORD=$(New-Secret)"
)
[System.IO.File]::WriteAllLines($resolved, $lines, [System.Text.UTF8Encoding]::new($false))

Write-Output "Local secrets created at $resolved (values not displayed)."
