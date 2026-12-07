<#
Applies EF Core migrations to the three Azure SQL databases created by `azd provision`.
Production containers do not migrate on startup, so run this once after `azd provision`
(and again after any new migration). Run from the repository root.
The password never leaves your machine: it is read from the local azd environment.
#>
$ErrorActionPreference = 'Stop'

$rg       = azd env get-value AZURE_RESOURCE_GROUP
$server   = azd env get-value SQL_SERVER_NAME
$fqdn     = azd env get-value SQL_SERVER_FQDN
$password = azd env get-value SQL_ADMIN_PASSWORD
$ip       = (Invoke-RestMethod 'https://api.ipify.org').Trim()
$rule     = 'migrate-temp'

Write-Host "Opening SQL firewall for this machine temporarily..."
az sql server firewall-rule create -g $rg -s $server -n $rule --start-ip-address $ip --end-ip-address $ip | Out-Null

try {
    dotnet tool restore
    # The API hosts validate auth settings while EF builds them; the value is never used.
    $env:Authentication__Authority = 'https://localhost/realms/campusly'
    $env:Authentication__Audience  = 'campusly-api'
    $env:Services__Catalog   = 'http://localhost'
    $env:Services__Listings  = 'http://localhost'

    foreach ($s in @('Catalog', 'Listings', 'Messaging')) {
        $db = $s.ToLower()
        $cs = "Server=tcp:$fqdn,1433;Initial Catalog=$db;User ID=campuslyadmin;Password=$password;Encrypt=True;TrustServerCertificate=False;"
        Write-Host "Migrating $s..."
        dotnet ef database update `
            --project "src/CampusMarketplace.$s.Data" `
            --startup-project "src/CampusMarketplace.$s.Api" `
            --connection $cs
        if ($LASTEXITCODE -ne 0) { throw "Migration failed for $s" }
    }
}
finally {
    Write-Host "Closing the temporary firewall rule..."
    az sql server firewall-rule delete -g $rg -s $server -n $rule | Out-Null
}
Write-Host "Done."
