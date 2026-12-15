param( [int]$Port = 5064 )

$ErrorActionPreference = 'Stop'

$net = Get-NetIPConfiguration |
	Where-Object { $_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq 'Up' } |
	Sort-Object { $_.InterfaceAlias -notmatch 'Wi-?Fi' } |
	Select-Object -First 1

if ( -not $net ) {
	Write-Warning 'No network found, so there is no phone URL. Join the Wi-Fi and start again.'
	return
}

$ruleName = "RTC phone preview ($Port)"
if ( -not ( Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue ) ) {
	Write-Host "Adding firewall rule '$ruleName' (accept the admin prompt)..."
	$cmd = "New-NetFirewallRule -DisplayName '$ruleName' -Direction Inbound -Protocol TCP -LocalPort $Port -Action Allow -Profile Private,Domain"
	Start-Process pwsh -Verb RunAs -Wait -ArgumentList '-NoProfile', '-Command', $cmd
}

if ( ( Get-NetConnectionProfile -InterfaceIndex $net.InterfaceIndex ).NetworkCategory -eq 'Public' ) {
	Write-Warning "Windows has '$($net.InterfaceAlias)' as a Public network, so the phone is blocked. Set it to Private in Windows Settings > Network & internet."
}

$url = "http://$($net.IPv4Address.IPAddress | Select-Object -First 1):$Port"
Write-Host ''
Write-Host 'PHONE URL (phone on the same Wi-Fi as this laptop):' -ForegroundColor Green
Write-Host "Drop In: $url/?date=2026-12-20" -ForegroundColor Green
Write-Host "Add XMas Photo: $url/?date=2026-12-18" -ForegroundColor Green
Write-Host ''
