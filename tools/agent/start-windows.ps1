# Starts a ticket agent on the Windows PC and keeps the PC awake while it waits and works: tools\agent\start-windows.ps1 decoders
param([Parameter(Mandatory)][string]$Agent, [int]$Only)
Add-Type -Namespace Trovolve -Name Power -MemberDefinition '[DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint flags);'
# ES_CONTINUOUS with ES_SYSTEM_REQUIRED: awake until it is taken back, the screen free to turn off.
[void][Trovolve.Power]::SetThreadExecutionState([uint32]2147483649)
try { node (Join-Path $PSScriptRoot 'agent.mjs') start $Agent @($Only ? @('--only', $Only) : @()) }
finally { [void][Trovolve.Power]::SetThreadExecutionState([uint32]2147483648) }
exit $LASTEXITCODE
