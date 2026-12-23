[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $ProjectRoot,

    [ValidateSet('Check', 'Call', 'Status')]
    [string] $Action = 'Check',

    [ValidateSet('dot', 'chatgpt', 'agy')]
    [string] $Voice,

    [ValidatePattern('^[0-9a-fA-F]{32}$')]
    [string] $RequestId,

    [ValidatePattern('^[0-9a-zA-Z-]{1,64}$')]
    [string] $ConversationId
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') {
    throw 'Use the connected RetroPhone Windows PC.'
}

$root = (Get-Item -LiteralPath $ProjectRoot).FullName
$console = Join-Path $root 'tools/PhoneConsole'
$cli = Join-Path $console 'PhoneCall.exe'

if ($Action -eq 'Status') {
    if (-not $RequestId) { throw 'Status requires a request ID returned by Call.' }

    $statusFile = Join-Path $console 'phone-call.status'
    $events = @()
    if (Test-Path -LiteralPath $statusFile -PathType Leaf) {
        $events = @(Get-Content -LiteralPath $statusFile -Encoding UTF8 | ForEach-Object {
            if ($_ -match '^([^ ]+) ([0-9a-f]{32}) ([a-z0-9_]+)$' -and $Matches[2] -eq $RequestId) {
                [ordered]@{ utc = $Matches[1]; status = $Matches[3] }
            }
        })
    }

    $status = 'not_recorded'
    if ($events.Count -gt 0) { $status = $events[-1].status }
    [ordered]@{ requestId = $RequestId; status = $status; events = $events } | ConvertTo-Json -Depth 4
    return
}

if ($Action -eq 'Call' -and -not $Voice) { throw 'Call requires -Voice dot, chatgpt, or agy.' }

$sessionId = (Get-Process -Id $PID).SessionId
$components = [ordered]@{
    PhoneConsole = 'tools/PhoneConsole/PhoneConsole.exe'
    MicroSIP = 'tools/MicroSIP-Lite/MicroSIP.exe'
    KeyOne = 'tools/KeyOne/KeyOne.exe'
}
$missing = @(foreach ($name in $components.Keys) {
    $expectedPath = [IO.Path]::GetFullPath((Join-Path $root $components[$name]))
    $running = Get-Process -Name $name -ErrorAction SilentlyContinue | Where-Object {
        $_.SessionId -eq $sessionId -and $_.Path -eq $expectedPath
    } | Select-Object -First 1
    if (-not $running) { $name }
})
if (-not (Test-Path -LiteralPath $cli -PathType Leaf)) { $missing += 'PhoneCall.exe' }

$markers = @(@(
    'tools/PhoneConsole/call.state'
    'tools/PhoneConsole/phone-call.request'
    'tools/PhoneConsole/phone-call.answer'
    'tools/KeyOne/previous-output.txt'
) | Where-Object { Test-Path -LiteralPath (Join-Path $root $_) })

$ready = ($sessionId -gt 0 -and $missing.Count -eq 0 -and $markers.Count -eq 0)
if ($Action -eq 'Check') {
    [ordered]@{
        ready = $ready
        sessionId = $sessionId
        missing = $missing
        activeMarkers = $markers
    } | ConvertTo-Json
    return
}

if (-not $ready) {
    throw "RetroPhone is unavailable in session $sessionId. Missing: $($missing -join ', '). Active markers: $($markers -join ', ')."
}

$mode = $Voice.ToLowerInvariant()
$cid = $ConversationId
if ($mode -eq 'agy' -and -not $cid -and $env:ANTIGRAVITY_CONVERSATION_ID) {
    $cid = $env:ANTIGRAVITY_CONVERSATION_ID
}
if ($mode -eq 'agy' -and $cid) {
    $receipt = & $cli call $mode $cid
} else {
    $receipt = & $cli call $mode
}
if ($LASTEXITCODE -ne 0) { throw "PhoneCall.exe returned exit code $LASTEXITCODE." }
if ($receipt -isnot [string] -or $receipt -cnotmatch '^([0-9a-f]{32}) submitted$') {
    throw 'PhoneCall.exe returned an unrecognized receipt. Submission is uncertain.'
}
[ordered]@{ requestId = $Matches[1]; status = 'submitted' } | ConvertTo-Json
