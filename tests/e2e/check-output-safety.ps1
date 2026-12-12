$ErrorActionPreference = 'Stop'
$scriptPath = Join-Path $PSScriptRoot 'core-journey.ps1'
$source = Get-Content -Raw -LiteralPath $scriptPath

if ($source -match '(?im)^\s*function\s+H\s*\(') {
    throw 'Unsafe short helper name H can collide with PowerShell aliases/history.'
}
if ($source -match '(?im)^\s*(Write-(Host|Output|Information|Verbose|Debug)|Out-Host).*?(accessToken|refreshToken|password|authorization)') {
    throw 'Potential sensitive value written by the end-to-end script.'
}

$resultBlock = [regex]::Match($source, '(?s)\[PSCustomObject\]@\{(?<body>.*?)\}\s*$')
if (-not $resultBlock.Success) { throw 'The end-to-end script must end with a bounded summary object.' }
if ($resultBlock.Groups['body'].Value -match '(?i)(accessToken|refreshToken|password|authorization)') {
    throw 'Sensitive field present in the end-to-end summary.'
}

[PSCustomObject]@{ Script = 'core-journey.ps1'; SensitiveOutputGuard = $true; ShortAliasCollisionGuard = $true }
