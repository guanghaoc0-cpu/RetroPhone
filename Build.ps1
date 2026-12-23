param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist\runtime'),
    [string]$NAudioDll = (Join-Path $PSScriptRoot 'tools\PhoneConsole\NAudio.dll')
)
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'The 64-bit .NET Framework C# compiler is required.' }
$outputRoot = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $outputRoot) { throw "Choose a new output directory: $outputRoot" }
$consolePath = (New-Item -ItemType Directory -Path (Join-Path $outputRoot 'tools\PhoneConsole') -Force).FullName
$keyPath = (New-Item -ItemType Directory -Path (Join-Path $outputRoot 'tools\KeyOne') -Force).FullName
New-Item -ItemType Directory -Path (Join-Path $outputRoot 'tools\MicroSIP-Lite') -Force | Out-Null
if (!(Test-Path -LiteralPath $NAudioDll)) {
    $package = Join-Path $outputRoot 'NAudio.1.10.0.zip'
    Invoke-WebRequest -UseBasicParsing -Uri 'https://api.nuget.org/v3-flatcontainer/naudio/1.10.0/naudio.1.10.0.nupkg' -OutFile $package
    $vendorPath = Join-Path $outputRoot 'NAudio.1.10.0'
    Expand-Archive -Path $package -DestinationPath $vendorPath
    $NAudioDll = Join-Path $vendorPath 'lib\net35\NAudio.dll'
}
Copy-Item -LiteralPath $NAudioDll -Destination (Join-Path $consolePath 'NAudio.dll')
Copy-Item -LiteralPath $NAudioDll -Destination (Join-Path $keyPath 'NAudio.dll')
Add-Type -Path (Join-Path $consolePath 'NAudio.dll')
$devices = [NAudio.CoreAudioApi.MMDeviceEnumerator]::new()
function Get-EndpointId($flow, $name) {
    $matches = @($devices.EnumerateAudioEndPoints($flow, [NAudio.CoreAudioApi.DeviceState]::All) |
        Where-Object { $_.FriendlyName -match $name -and $_.State -in @('Active', 'Disabled') })
    if ($matches.Count -ne 1) { throw "Expected exactly one $flow endpoint matching $name" }
    return $matches[0].ID
}
try {
    $cableCapture = Get-EndpointId Capture '^CABLE Output \(VB-Audio'
    $steamRender = Get-EndpointId Render 'Steam Streaming Microphone'
    $steamCapture = Get-EndpointId Capture 'Steam Streaming Microphone'
    $defaultRender = $devices.GetDefaultAudioEndpoint(0, 1).ID
} finally {
    $devices.Dispose()
}
$endpointMap = @{
    '{0.0.1.00000000}.{1a8468ec-1c30-4e08-bd15-287de1413bd3}' = $cableCapture
    '{0.0.0.00000000}.{5085845a-7339-4b38-8ebd-be779d54d65a}' = $defaultRender
    '{0.0.0.00000000}.{039468be-3527-45cd-9db9-71e5f089a947}' = $steamRender
    '{0.0.1.00000000}.{2d04a627-d95e-444c-a6ac-1f07c365c584}' = $steamCapture
}
function Copy-Source($subdirectory, $destination, $files) {
    foreach ($name in $files) {
        $source = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $PSScriptRoot "tools\$subdirectory\$name")
        foreach ($id in $endpointMap.Keys) { $source = $source.Replace($id, $endpointMap[$id]) }
        [IO.File]::WriteAllText((Join-Path $destination $name), $source, [Text.UTF8Encoding]::new($true))
    }
}
$consoleSources = @('PhoneConsole.cs','Recorder.cs','Dial.cs','RingTest.cs','PhoneCallRequest.cs')
$keySources = @('KeyOne.cs','Route.cs','Pins.cs','LiveVoice.cs','IncomingVoiceCall.cs','AgyVoice.cs')
Copy-Source PhoneConsole $consolePath ($consoleSources + @('CallAudio.cs','PhoneCallCli.cs','RetroPhoneBoot.cs'))
Copy-Source PhoneConsole $keyPath @('PhoneCallRequest.cs')
Copy-Source KeyOne $keyPath ($keySources + @('Switch.cs','Match.cs','Tone.cs'))
function Compile($directory, $output, $sources, $options = @()) {
    Push-Location $directory
    try {
        & $compiler /nologo /reference:NAudio.dll "/out:$output" @options @sources
        if ($LASTEXITCODE -ne 0) { throw "Compilation failed: $output" }
    } finally { Pop-Location }
}
Compile $consolePath PhoneConsole.exe $consoleSources @('/target:winexe')
Compile $consolePath CallStart.exe ($consoleSources + 'CallAudio.cs') @('/target:winexe','/main:CallAudio')
Copy-Item -LiteralPath (Join-Path $consolePath 'CallStart.exe') -Destination (Join-Path $consolePath 'CallEnd.exe')
$uia = @('UIAutomationClient','UIAutomationTypes','WindowsBase') | ForEach-Object { '/reference:' + (Join-Path $framework "WPF\$_.dll") }
Compile $keyPath KeyOne.exe ($keySources + 'PhoneCallRequest.cs') (@('/target:winexe') + $uia)
Compile $consolePath PhoneCall.exe @('PhoneCallCli.cs','PhoneCallRequest.cs')
Compile $consolePath RetroPhoneBoot.exe @('RetroPhoneBoot.cs','PhoneCallRequest.cs') @('/target:winexe')
foreach ($name in @('Switch','Match','Tone')) { Compile $keyPath "$name.exe" @("$name.cs") }
New-Item -ItemType Directory -Path (Join-Path $keyPath 'before-return') -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.md') -Destination $outputRoot
Write-Output $outputRoot
