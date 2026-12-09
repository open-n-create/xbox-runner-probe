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
  Write-Output 'stage: loading WinRT'
  Add-Type -AssemblyName System.Runtime.WindowsRuntime -ErrorAction Stop
  Write-Output 'stage: resolving broker types'
  $initType = [Type]::GetType('Microsoft.GamePlatform.Services.Identity.XboxAuthInitializationArgs, Microsoft.GamePlatform.Services, ContentType=WindowsRuntime', $true)
  $managerType = [Type]::GetType('Microsoft.GamePlatform.Services.Identity.XboxAuthManager, Microsoft.GamePlatform.Services, ContentType=WindowsRuntime', $true)
  $userType = [Type]::GetType('Microsoft.GamePlatform.Services.Identity.User, Microsoft.GamePlatform.Services, ContentType=WindowsRuntime', $true)
  $asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.IsGenericMethod -and $_.GetGenericArguments().Count -eq 1 -and $_.GetParameters().Count -eq 1 } | Select-Object -First 1
  Write-Output 'stage: creating manager'
  $init = [Activator]::CreateInstance($initType, [object[]]@('000000004424da1f', [uint32]704208617))
  $manager = [Activator]::CreateInstance($managerType, [object[]]@($init))
  Write-Output 'stage: calling TryAddDefaultUserSilentlyAsync'
  $op = $manager.TryAddDefaultUserSilentlyAsync()
  $pending = $asTask.MakeGenericMethod($userType).Invoke($null, @($op))
  Write-Output 'stage: polling for completion (no blocking Wait, avoids STA deadlock)'
  $deadline = (Get-Date).AddSeconds(30)
  while (-not $pending.IsCompleted -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 }
  if (-not $pending.IsCompleted) { throw 'TryAddDefaultUserSilentlyAsync timed out' }
  Write-Output 'stage: user returned'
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
Write-Output 'stage: writing output'
($result | ConvertTo-Json -Compress) | Out-File -FilePath $Output -Encoding utf8
