# Builds the Windows player Squench runs (SquenchBuild/Fordyland.exe) with Unity 2019.2.0f1, out of sight.
# Ends with an error code when the build fails, and prints the end of Unity's log then.
$ErrorActionPreference = 'Stop'
$root  = Split-Path -Parent $MyInvocation.MyCommand.Path
$unity = 'C:\Program Files\Unity\Hub\Editor\2019.2.0f1\Editor\Unity.exe'
$log   = Join-Path $root 'Logs\squench-build.log'

if (-not (Test-Path $unity)) { Write-Error "Unity 2019.2.0f1 is not installed at $unity"; exit 1 }
New-Item -ItemType Directory -Force (Join-Path $root 'Logs') | Out-Null

$unityArgs = @('-batchmode', '-nographics', '-quit', '-silent-crashes',
               '-projectPath', "`"$root`"",
               '-executeMethod', 'SquenchBuild.Build',
               '-logFile', "`"$log`"")
if (Test-Path $log) { Remove-Item $log -Force }
$p = Start-Process -FilePath $unity -ArgumentList $unityArgs -PassThru -WindowStyle Hidden
$null = $p.Handle  # keep the handle so the exit code can be read
# Pass Unity's log on as it is written, so it can be seen that the build is still going.
$shown = 0
while (-not $p.HasExited) {
    Start-Sleep -Seconds 15
    if (Test-Path $log) {
        $lines = @(Get-Content $log -ErrorAction SilentlyContinue)
        if ($lines.Count -gt $shown) {
            $lines[$shown..($lines.Count - 1)] | Where-Object { $_.Trim() -ne '' } | Select-Object -Last 3 | ForEach-Object { Write-Host "  unity: $_" }
            $shown = $lines.Count
        } else { Write-Host "  unity: still working..." }
    }
}
$p.WaitForExit()
$code = $p.ExitCode

if ($code -ne 0 -or -not (Test-Path (Join-Path $root 'SquenchBuild\Fordyland.exe'))) {
    Write-Host "Unity build failed (exit code $code). End of $log :"
    if (Test-Path $log) { Get-Content $log -Tail 60 | ForEach-Object { Write-Host $_ } }
    if ($code -eq 0) { $code = 1 }
    exit $code
}
Write-Host "Built SquenchBuild\Fordyland.exe"
exit 0
