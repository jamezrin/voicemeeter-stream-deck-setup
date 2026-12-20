param(
    [string]$DevicesFile,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist')
)

$ErrorActionPreference = 'Stop'
if (-not $DevicesFile) {
    $DevicesFile = Join-Path $PSScriptRoot 'Devices.local.psd1'
    if (-not (Test-Path -LiteralPath $DevicesFile)) {
        $DevicesFile = Join-Path $PSScriptRoot 'Devices.example.psd1'
    }
}
$devices = Import-PowerShellDataFile -LiteralPath $DevicesFile
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The 64-bit .NET Framework C# compiler is required.'
}
if ($devices.StreamDeckModel -notmatch '^[0-9A-Za-z]+$') {
    throw 'Set StreamDeckModel to the model code from a Stream Deck profile export.'
}

$deviceKeys = @(
    'Microphone', 'VoicemodMicrophone', 'Headset', 'Speakers',
    'MonitorOne', 'MonitorTwo', 'MicrophoneHeadphoneJack', 'OpticalOutput', 'ClockDevice'
)
$required = @('Microphone', 'VoicemodMicrophone', 'Headset', 'Speakers')
if (-not $devices.ContainsKey('ClockDevice')) { $devices['ClockDevice'] = '' }
$deviceConstants = foreach ($key in $deviceKeys) {
    if ($devices[$key] -isnot [string] -or $devices[$key] -match '[\x00-\x1F]') {
        throw "Set $key to a single-line Windows endpoint name. Use an empty string for an optional device."
    }
    if ($key -in $required -and [string]::IsNullOrWhiteSpace($devices[$key])) {
        throw "Set $key to its Windows endpoint name."
    }
    $escaped = $devices[$key].Replace('\', '\\').Replace('"', '\"')
    '    internal const string {0} = "{1}";' -f $key, $escaped
}

$dist = New-Item -ItemType Directory -Path $OutputDirectory -Force
$duckTarget = New-Item -ItemType Directory -Path (Join-Path $dist.FullName 'Voicemeeter Gaming Ducking') -Force
$deckSource = Join-Path $PSScriptRoot 'src/deck'
$duckSource = Join-Path $PSScriptRoot 'src/ducking'
$pushToTalkSource = Join-Path $PSScriptRoot 'src/GamePushToTalk.cs'
$deckTarget = Join-Path $dist.FullName 'io.github.jamezrin.voicemeeterdesk.sdPlugin'
$generated = Join-Path $dist.FullName 'DeviceNames.cs'
[IO.File]::WriteAllLines($generated, @('internal static class DeviceNames', '{') + $deviceConstants + @('}'),
    [Text.UTF8Encoding]::new($false))

& (Join-Path $deckSource 'Build-DeskProfile.ps1') -OutputDirectory $dist.FullName -DeckModel $devices.StreamDeckModel -Compiler $compiler

$deckExe = Join-Path $deckTarget 'DeskAudio.exe'
$deckFiles = @('DeskAudio.cs', 'OutputChoices.cs', 'DeskArt.cs') | ForEach-Object { Join-Path $deckSource $_ }
& $compiler /nologo /target:exe /platform:x64 /codepage:65001 /warnaserror+ /r:System.Web.Extensions.dll /r:System.Drawing.dll "/out:$deckExe" $deckFiles $generated $pushToTalkSource
if ($LASTEXITCODE -ne 0) { throw 'Stream Deck plugin compilation failed.' }

$duckExe = Join-Path $duckTarget.FullName 'GamingDucking.exe'
$duckFiles = @('GamingDucking.cs', 'DuckEnvelope.cs') | ForEach-Object { Join-Path $duckSource $_ }
& $compiler /nologo /target:winexe /platform:x64 /codepage:65001 /warnaserror+ /r:System.Windows.Forms.dll "/out:$duckExe" $duckFiles $generated $pushToTalkSource
if ($LASTEXITCODE -ne 0) { throw 'Ducking helper compilation failed.' }

foreach ($config in 'Ducking.ini', 'BroadcastVolume.txt') {
    $target = Join-Path $duckTarget.FullName $config
    if (-not (Test-Path -LiteralPath $target)) {
        Copy-Item -LiteralPath (Join-Path $duckSource $config) -Destination $target
    }
}
Write-Output "Built the Stream Deck profile, plugin, and ducking helper in $($dist.FullName)."
