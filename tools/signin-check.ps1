# Runs INSIDE the Xbox app package (via Invoke-CommandInDesktopPackage).
# Checks whether the Xbox app's broker sees a signed-in account (the
# default user) after the relay sign-in. Mirrors SaveGarage's
# native_storage_broker.ps1 init + TryAddDefaultUserSilentlyAsync.
# Writes JSON to -Output. Never writes tokens or signatures.
param([Parameter(Mandatory=$true)][string]$Output)
$ErrorActionPreference = 'Continue'
$result = [ordered]@{
  userFound = $false
  xuid = $null
  gamertag = $null
  error = $null
  timestamp = (Get-Date).ToString('o')
}
try {
  Add-Type -AssemblyName System.Runtime.WindowsRuntime -ErrorAction Stop
  $initType = [Type]::GetType('Microsoft.GamePlatform.Services.Identity.XboxAuthInitializationArgs, Microsoft.GamePlatform.Services, ContentType=WindowsRuntime', $true)
  $managerType = [Type]::GetType('Microsoft.GamePlatform.Services.Identity.XboxAuthManager, Microsoft.GamePlatform.Services, ContentType=WindowsRuntime', $true)
  $userType = [Type]::GetType('Microsoft.GamePlatform.Services.Identity.User, Microsoft.GamePlatform.Services, ContentType=WindowsRuntime', $true)
  $asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.IsGenericMethod -and $_.GetGenericArguments().Count -eq 1 -and $_.GetParameters().Count -eq 1 } | Select-Object -First 1
  $init = [Activator]::CreateInstance($initType, [object[]]@('000000004424da1f', [uint32]704208617))
  $manager = [Activator]::CreateInstance($managerType, [object[]]@($init))
  $op = $manager.TryAddDefaultUserSilentlyAsync()
  $pending = $asTask.MakeGenericMethod($userType).Invoke($null, @($op))
  if (-not $pending.Wait(30000)) { throw 'TryAddDefaultUserSilentlyAsync timed out' }
  $user = $pending.Result
  if ($null -ne $user -and [string]$user.XuidStr) {
    $result.userFound = $true
    $result.xuid = [string]$user.XuidStr
    $result.gamertag = [string]$user.Gamertag
  } else {
    $result.error = 'No Xbox app account is signed in'
  }
} catch {
  $result.error = $_.Exception.GetType().Name + ': ' + $_.Exception.Message
}
($result | ConvertTo-Json -Compress) | Out-File -FilePath $Output -Encoding utf8
