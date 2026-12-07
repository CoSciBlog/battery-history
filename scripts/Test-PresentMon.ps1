#Requires -Version 7.0

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PresentMon,
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug'
)

. "$PSScriptRoot/Development.ps1"
$presentMonPath = (Get-Item -LiteralPath $PresentMon).FullName
if ((Get-FileHash -LiteralPath $presentMonPath).Hash -ine '809c339627136cb618b1c702a330045614d90bed42a9a4c74f0d817d8142845a') {
    throw 'The verification expects the official PresentMon 2.6.1 x64 console executable.'
}
$desktop = Join-Path $script:ProjectRoot "src/BatteryHistory.Desktop/bin/x64/$Configuration/net10.0-windows10.0.19041.0/win-x64/BatteryHistory.Desktop.exe"
$root = Join-Path $script:ProjectRoot ('artifacts/presentmon-tests/' + [Guid]::NewGuid().ToString('N').Substring(0, 10))
[IO.Directory]::CreateDirectory($root) | Out-Null
$renderer = Join-Path $root 'Animate.ps1'
@'
Add-Type -AssemblyName PresentationFramework
$window = [Windows.Window]::new()
$window.Title = 'Battery History rendering test'
$window.Width = 380
$window.Height = 200
$window.ShowInTaskbar = $false
$rectangle = [Windows.Shapes.Rectangle]::new()
$rectangle.Width = 220
$rectangle.Height = 90
$rectangle.Fill = [Windows.Media.Brushes]::SeaGreen
$transform = [Windows.Media.RotateTransform]::new(0, 110, 45)
$rectangle.RenderTransform = $transform
$window.Content = $rectangle
$animation = [Windows.Media.Animation.DoubleAnimation]::new(0, 360, [Windows.Duration]::new([timespan]::FromSeconds(1)))
$animation.RepeatBehavior = [Windows.Media.Animation.RepeatBehavior]::Forever
$transform.BeginAnimation([Windows.Media.RotateTransform]::AngleProperty, $animation)
$duration = [Windows.Threading.DispatcherTimer]::new()
$duration.Interval = [timespan]::FromSeconds(40)
$duration.Add_Tick({ $duration.Stop(); $window.Close() })
$duration.Start()
$null = $window.ShowDialog()
'@ | Set-Content -LiteralPath $renderer
$workload = $null
$window = $null
try {
    $workload = Start-Process -FilePath 'powershell.exe' -WindowStyle Hidden -PassThru -ArgumentList @('-NoProfile','-Sta','-File',('"{0}"' -f $renderer))
    Start-Sleep -Seconds 2
    $window = Start-Process -FilePath $desktop -PassThru -ArgumentList @('--smoke-test','--verify-presentmon',
        ('"{0}"' -f $presentMonPath),'--storage-root',('"{0}"' -f $root))
    if (-not $window.WaitForExit(55000) -or $window.ExitCode -ne 0) { throw "Desktop FPS verification failed. Evidence: $root" }
    $log = Get-ChildItem (Join-Path $root 'logs') -Filter 'desktop-*.jsonl' | Select-Object -First 1
    $verified = Get-Content -LiteralPath $log.FullName | ForEach-Object { $_ | ConvertFrom-Json } |
        Where-Object MessageTemplate -Like 'PresentMon integration verification passed*' | Select-Object -First 1
    if (-not $verified) { throw "Desktop did not confirm captured frames. Evidence: $root" }
    [pscustomobject]@{ Architecture = 'x64'; PresentMon = '2.6.1'; Frames = $verified.Properties.Frames; Evidence = $root } | ConvertTo-Json
} finally {
    foreach ($process in @($window, $workload)) {
        if ($process) {
            if (-not $process.HasExited) { $process.Kill(); $null = $process.WaitForExit(5000) }
            $process.Dispose()
        }
    }
}
