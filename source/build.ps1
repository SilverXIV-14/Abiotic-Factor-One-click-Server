param([string]$FontArchive)

$ErrorActionPreference = 'Stop'
$sourceRoot = $PSScriptRoot
$frameworkRoot = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$outputRoot = Join-Path $sourceRoot '..\build'
New-Item -ItemType Directory -Force -Path $outputRoot | Out-Null
$references = @('System.dll','System.Core.dll','System.Xml.dll','System.Security.dll','System.Windows.Forms.dll','System.Drawing.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','System.Management.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll','System.Xaml.dll')
$compilerArgs = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001',('/out:' + (Join-Path $outputRoot 'GateControl.exe')),('/win32manifest:' + (Join-Path $sourceRoot 'app.manifest')),('/resource:' + (Join-Path $sourceRoot 'MainWindow.xaml') + ',MainWindow.xaml'),('/resource:' + (Join-Path $sourceRoot 'sandbox.tsv') + ',sandbox.tsv'))
$fontKey = 'fonts/alimamaagilevf-thin.ttf'
$licenseKey = 'fonts/license.txt'
function Read-AllBytes([System.IO.Stream]$stream) {
    $buffer = New-Object System.IO.MemoryStream
    try { $stream.CopyTo($buffer); return ,$buffer.ToArray() }
    finally { $buffer.Dispose(); $stream.Dispose() }
}
if ($FontArchive) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $FontArchive).Path)
    try {
        $fontEntry = $archive.GetEntry('AlimamaAgileVF-Thin.ttf')
        $licenseEntry = $archive.GetEntry('LICENSE.txt')
        if (!$fontEntry -or !$licenseEntry) { throw 'The font ZIP must contain AlimamaAgileVF-Thin.ttf and LICENSE.txt.' }
        $fontBytes = Read-AllBytes ($fontEntry.Open())
        $licenseBytes = Read-AllBytes ($licenseEntry.Open())
    } finally { $archive.Dispose() }
} else {
    $releaseExe = Join-Path $sourceRoot '..\GateControl.exe'
    if (!(Test-Path -LiteralPath $releaseExe)) { throw 'Pass -FontArchive with the original Alimama Agile ZIP, or build from the full release package.' }
    $assembly = [System.Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $releaseExe).Path))
    $stream = $assembly.GetManifestResourceStream('GateControl.g.resources')
    if (!$stream) { throw 'The adjacent GateControl.exe lacks font resources. Pass -FontArchive.' }
    $reader = [System.Resources.ResourceReader]::new($stream)
    try {
        $entries = $reader.GetEnumerator()
        while ($entries.MoveNext()) {
            if ($entries.Key -eq $fontKey) { $fontBytes = Read-AllBytes $entries.Value }
            if ($entries.Key -eq $licenseKey) { $licenseBytes = Read-AllBytes $entries.Value }
        }
    } finally { $reader.Dispose() }
}
if (!$fontBytes -or !$licenseBytes) { throw 'Font or license resources are missing.' }
$resourceFile = Join-Path $outputRoot 'GateControl.g.resources'
$writer = [System.Resources.ResourceWriter]::new($resourceFile)
try {
    $writer.AddResource($fontKey, [System.IO.MemoryStream]::new([byte[]]$fontBytes), $true)
    $writer.AddResource($licenseKey, [System.IO.MemoryStream]::new([byte[]]$licenseBytes), $true)
} finally { $writer.Dispose() }
$compilerArgs += '/resource:' + $resourceFile + ',GateControl.g.resources'
if (Test-Path (Join-Path $sourceRoot 'app.ico')) { $compilerArgs += '/win32icon:' + (Join-Path $sourceRoot 'app.ico') }
foreach ($reference in $references) { $compilerArgs += '/reference:' + (Join-Path $frameworkRoot $reference) }
$compilerArgs += Get-ChildItem -LiteralPath $sourceRoot -Filter '*.cs' | ForEach-Object FullName
& (Join-Path $frameworkRoot 'csc.exe') @compilerArgs
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
Write-Output (Join-Path $outputRoot 'GateControl.exe')
