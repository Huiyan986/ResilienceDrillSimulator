<#
.SYNOPSIS
	Writes a Kusto bearer token to the location the ResilienceDrillSimulator service reads.

.DESCRIPTION
	Under Service Fabric the service runs as a machine account, so it cannot reuse
	your 'az login' session or open a browser. This script acquires a token as YOU,
	then writes it to a file under ProgramData that the service account can read.

	The service re-reads the file on every request, so you do NOT need to restart or
	redeploy after refreshing. Tokens last roughly one hour; re-run this when the
	catalog starts returning an authentication error.

.EXAMPLE
	.\Refresh-KustoToken.ps1
#>
[CmdletBinding()]
param(
	[string] $ClusterUri = 'https://sflogsfollower.westus.kusto.windows.net',

	[string] $TokenPath = (Join-Path $env:ProgramData 'ResilienceDrillSimulator\kusto-token.txt')
)

$ErrorActionPreference = 'Stop'

if (-not (Get-Command az -ErrorAction SilentlyContinue)) {
	throw "Azure CLI ('az') was not found. Install it from https://aka.ms/installazurecli, then re-run."
}

# Confirm there is a signed-in account before asking for a resource token, so the
# failure message is about sign-in rather than an opaque token error.
try {
	$account = az account show --query "user.name" -o tsv 2>$null
} catch {
	$account = $null
}

if ([string]::IsNullOrWhiteSpace($account)) {
	Write-Host "No Azure session found. Launching 'az login'..." -ForegroundColor Yellow
	az login | Out-Null
	$account = az account show --query "user.name" -o tsv
}

Write-Host "Signed in as $account" -ForegroundColor Green
Write-Host "Requesting a token for $ClusterUri ..."

$token = az account get-access-token --resource $ClusterUri --query accessToken -o tsv
if ([string]::IsNullOrWhiteSpace($token)) {
	throw "Failed to acquire a token for $ClusterUri. Confirm your account has read access."
}

$directory = Split-Path -Parent $TokenPath
New-Item -ItemType Directory -Force -Path $directory | Out-Null

# -NoNewline matters: a trailing newline would be trimmed anyway, but keeping the
# file byte-exact avoids any ambiguity when inspecting it.
Set-Content -Path $TokenPath -Value $token -NoNewline -Encoding ascii

# Let the service account (LocalSystem / NetworkService) read the file.
$acl = Get-Acl $TokenPath
foreach ($identity in @('NT AUTHORITY\SYSTEM', 'NT AUTHORITY\NETWORK SERVICE')) {
	try {
		$rule = New-Object System.Security.AccessControl.FileSystemAccessRule(
			$identity, 'Read', 'Allow')
		$acl.AddAccessRule($rule)
	} catch {
		Write-Warning "Could not grant read access to ${identity}: $($_.Exception.Message)"
	}
}
Set-Acl -Path $TokenPath -AclObject $acl

$expiry = az account get-access-token --resource $ClusterUri --query expiresOn -o tsv

Write-Host ""
Write-Host "Token written to $TokenPath" -ForegroundColor Green
Write-Host "Expires: $expiry"
Write-Host "No restart needed - the service re-reads this file on each request."
