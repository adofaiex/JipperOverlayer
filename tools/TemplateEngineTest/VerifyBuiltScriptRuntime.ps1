param([string]$AssemblyPath)

$ErrorActionPreference = 'Stop'
if (-not $AssemblyPath) {
    $AssemblyPath = Join-Path $PSScriptRoot '../../JipperOverlayer/bin/Release/JipperOverlayer.dll'
}
$AssemblyPath = (Resolve-Path -LiteralPath $AssemblyPath).Path
$assembly = [Reflection.Assembly]::LoadFrom($AssemblyPath)
$type = $assembly.GetType('JipperOverlayer.Overlayer.Tags.ScriptTagRuntime', $true)
$flags = [Reflection.BindingFlags]'Public,NonPublic,Instance'
$constructor = $type.GetConstructor($flags, $null, [type[]]@([string]), $null)
$evaluate = $type.GetMethod('TryEvaluate', $flags)

# Exercise the actual net481 DLL and its embedded dependencies from a fresh pwsh
# process. These are .NET-host measurements, not Unity/Mono acceptance evidence.
function Invoke-Script([object]$Runtime) {
    $arguments = [object[]]@($null, $null, $null)
    $accepted = $evaluate.Invoke($Runtime, $arguments)
    [pscustomobject]@{ Accepted = $accepted; Value = $arguments[1]; Error = $arguments[2] }
}
$control = $constructor.Invoke([object[]]@('2+3'))
foreach ($round in 1..3) {
    $result = Invoke-Script $control
    if (-not $result.Accepted -or $result.Value -ne 5) { throw "Control failed: $($result.Error)" }
}

# This must precede any large regular-expression input, so pooled work buffers
# cannot hide first growth. Nested captures are rejected during preparation.
$first = $constructor.Invoke([object[]]@("let s='x'.repeat(8192);s.replace(/((((((((((((((((x))))))))))))))))+/g,'y').length"))
$argsFirst = [object[]]@($null, $null, $null)
$before = [GC]::GetAllocatedBytesForCurrentThread()
$accepted = $evaluate.Invoke($first, $argsFirst)
$allocated = [GC]::GetAllocatedBytesForCurrentThread() - $before
if ($accepted -or $allocated -gt 1048576 -or $argsFirst[2] -notlike '*outside the bounded subset*') {
    throw "First regex growth not rejected safely: accepted=$accepted, allocated=$allocated, error=$($argsFirst[2])"
}
Write-Output "Built DLL regex first growth: rejected; allocated=$allocated bytes"

$cases = @(
    @('array join', "Array(1024).fill('x'.repeat(4096)).join('').length"),
    @('regex replace', "'x'.repeat(127).replace(/x/g,()=> 'y'.repeat(4096)).length"),
    @('string replaceAll', "'x'.repeat(4096).replaceAll('x','y'.repeat(4096)).length"),
    @('direct Symbol.replace', "RegExp.prototype[Symbol.replace].call(/x/g,'x'.repeat(127),'y'.repeat(4096)).length"),
    @('replacement tokens', "'x'.repeat(127).replace(/x/g,'$&'.repeat(512)).length"),
    @('padStart', "'x'.padStart(4194304,'y').length"),
    @('padEnd', "'x'.padEnd(4194304,'y').length"),
    @('JSON.stringify', "JSON.stringify(Array(1024).fill('x'.repeat(4096))).length"),
    @('JSON escaping', "JSON.stringify(Array(256).fill('\u0000'.repeat(4096))).length"),
    @('String.raw', "String.raw({raw:Array(1024).fill('x'.repeat(4096))}).length"),
    @('string concat', "'x'.concat(...Array(1024).fill('y'.repeat(4096))).length"),
    @('array toLocaleString', "Array(1024).fill('x'.repeat(4096)).toLocaleString().length")
)
foreach ($case in $cases) {
    $runtime = $constructor.Invoke([object[]]@($case[1]))
    $null = Invoke-Script $runtime
    $arguments = [object[]]@($null, $null, $null)
    $before = [GC]::GetAllocatedBytesForCurrentThread()
    $accepted = $evaluate.Invoke($runtime, $arguments)
    $allocated = [GC]::GetAllocatedBytesForCurrentThread() - $before
    if ($accepted -or $allocated -gt 1048576 -or [string]::IsNullOrEmpty($arguments[2])) {
        throw "$($case[0]) not rejected within 1 MiB: accepted=$accepted, allocated=$allocated, error=$($arguments[2])"
    }
    Write-Output "Built DLL $($case[0]): rejected; allocated=$allocated bytes; $($arguments[2])"
}

$controls = @(
    @("[1,null,3].join('|')", '1||3'),
    @("'x'.match('x')[0]", 'x'),
    @("RegExp=()=>{throw 1;}; 'x'.search('x')", 0),
    @("Array.from('xx'.matchAll('x')).length", 2),
    @("'x'.replace(/(?<a>x)/,'$<a>')", 'x'),
    @("JSON.stringify({a:1,b:[2,3]})", '{"a":1,"b":[2,3]}'),
    @("let r=/x/g;r.lastIndex=1;RegExp(r)===r", $true),
    @("let r=/x/g;r.lastIndex=1;RegExp(r).exec('xx').index", 1),
    @("let n=0,r=/x/;Object.defineProperty(r,Symbol.match,{get(){n++;return true;}});new RegExp(r);n", 1)
)
foreach ($case in $controls) {
    $runtime = $constructor.Invoke([object[]]@($case[0]))
    $result = Invoke-Script $runtime
    if (-not $result.Accepted -or $result.Value -cne $case[1]) {
        throw "Built DLL compatibility failed: $($case[0]); actual=$($result.Value); error=$($result.Error)"
    }
}
Write-Output "Built DLL checks: $($cases.Count) expansion rejections, 1 first-growth rejection, $($controls.Count) controls passed"
Write-Output "Assembly SHA256: $((Get-FileHash -LiteralPath $AssemblyPath -Algorithm SHA256).Hash)"
