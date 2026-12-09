# Runs INSIDE the Xbox app package (via Invoke-CommandInDesktopPackage).
# Proves the process has package identity and whether the broker type
# resolves from inside the package. Writes a JSON result to -Output.
param([Parameter(Mandatory=$true)][string]$Output)
$ErrorActionPreference = 'Continue'
$result = [ordered]@{
  username = [System.Environment]::UserName
  packageFullName = $null
  packageError = $null
  brokerTypeFound = $false
  brokerTypeError = $null
  timestamp = (Get-Date).ToString('o')
}
try {
  $pkg = [Windows.ApplicationModel.Package]::Current
  $result.packageFullName = $pkg.Id.FullName
} catch {
  $result.packageError = $_.Exception.GetType().Name + ': ' + $_.Exception.Message
}
try {
  $t = [Type]::GetType('Microsoft.GamePlatform.Services.Identity.XboxAuthManager, Microsoft.GamePlatform.Services, ContentType=WindowsRuntime', $false)
  $result.brokerTypeFound = ($null -ne $t)
} catch {
  $result.brokerTypeError = $_.Exception.GetType().Name + ': ' + $_.Exception.Message
}
($result | ConvertTo-Json -Compress) | Out-File -FilePath $Output -Encoding utf8
