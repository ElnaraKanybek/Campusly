<#
.SYNOPSIS
    Signs in to the local Keycloak in your browser and prints an access token for the Campusly API.
.DESCRIPTION
    Runs the OAuth 2.0 authorization-code flow with PKCE as the public client 'campusly-dev-cli'.
    Your password is typed into Keycloak's own login page, never into this script or the API.
    Development only: the token is short-lived (5 minutes) and printed to the console.
.EXAMPLE
    ./scripts/get-dev-token.ps1
    ./scripts/get-dev-token.ps1 -Scopes "catalog.admin"
#>
param(
    [string] $Scopes = 'users.read users.write listings.write inventory.write messages.read messages.write',
    [string] $Authority = 'http://localhost:8080/realms/campusly',
    [int] $Port = 5555,
    [switch] $NoBrowser
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Web   # [Web.HttpUtility] is only preloaded in PowerShell 7

function ConvertTo-Base64Url([byte[]] $bytes) {
    [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

# Instance APIs, because the static GetBytes/HashData only exist in PowerShell 7; this also runs on Windows PowerShell 5.1.
function Get-RandomBytes([int] $count) {
    $bytes = New-Object byte[] $count
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    $bytes
}

$clientId = 'campusly-dev-cli'
$redirectUri = "http://localhost:$Port/callback"
$verifier = ConvertTo-Base64Url (Get-RandomBytes 32)
$challenge = ConvertTo-Base64Url ([Security.Cryptography.SHA256]::Create().ComputeHash([Text.Encoding]::ASCII.GetBytes($verifier)))
$state = ConvertTo-Base64Url (Get-RandomBytes 16)

$query = @{
    client_id             = $clientId
    response_type         = 'code'
    redirect_uri          = $redirectUri
    scope                 = "openid $Scopes"
    code_challenge        = $challenge
    code_challenge_method = 'S256'
    state                 = $state
}.GetEnumerator() | ForEach-Object { "$($_.Key)=$([Uri]::EscapeDataString($_.Value))" }
$authorizeUrl = "$Authority/protocol/openid-connect/auth?" + ($query -join '&')

$listener = [Net.HttpListener]::new()
$listener.Prefixes.Add("http://localhost:$Port/")
$listener.Start()
try {
    if ($NoBrowser) {
        Write-Host "Open this URL to sign in:`n$authorizeUrl"
    }
    else {
        Write-Host 'Opening the Keycloak sign-in page in your browser...'
        Start-Process $authorizeUrl
    }

    $context = $listener.GetContext()
    $parameters = [Web.HttpUtility]::ParseQueryString($context.Request.Url.Query)
    $page = [Text.Encoding]::UTF8.GetBytes('<html><body>Signed in. You can close this tab.</body></html>')
    $context.Response.ContentType = 'text/html'
    $context.Response.OutputStream.Write($page, 0, $page.Length)
    $context.Response.Close()
}
finally {
    $listener.Stop()
}

if ($parameters['error']) {
    throw "Sign-in failed: $($parameters['error']) $($parameters['error_description'])"
}

if ($parameters['state'] -ne $state) {
    throw 'Sign-in failed: state mismatch.'
}

$token = Invoke-RestMethod -Method Post -Uri "$Authority/protocol/openid-connect/token" -Body @{
    grant_type    = 'authorization_code'
    client_id     = $clientId
    code          = $parameters['code']
    redirect_uri  = $redirectUri
    code_verifier = $verifier
}

Write-Host "Scopes granted: $($token.scope)" -ForegroundColor Cyan
$token.access_token
