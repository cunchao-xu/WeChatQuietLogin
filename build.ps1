param([switch]$Test,[switch]$Package)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx = Join-Path $env:windir 'Microsoft.NET\Framework\v4.0.30319'
$compiler = Join-Path $fx 'csc.exe'
$refs = @('/nologo','/optimize+','/platform:anycpu','/warn:4','/warnaserror+','/r:System.Drawing.dll','/r:System.Web.Extensions.dll','/r:Microsoft.CSharp.dll','/r:System.Xaml.dll',
    "/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll",
    '/resource:src\Panel.xaml,Panel.xaml','/resource:src\Night.png,Night.png',
    "/r:$fx\WPF\WindowsBase.dll", "/r:$fx\WPF\UIAutomationClient.dll", "/r:$fx\WPF\UIAutomationTypes.dll",
    '/resource:src\login.png,login.png')
$sources = Get-ChildItem -LiteralPath src -Filter '*.cs' | Select-Object -ExpandProperty FullName
& $compiler @refs /target:winexe /win32icon:src\Logo.ico /out:release\WeChatQuietLogin.exe @sources
if ($LASTEXITCODE) { throw 'Build failed' }
if ($Test) {
    & $compiler @refs /target:exe /define:TEST /main:QuietLogin.Tests /out:tests\Tests.exe /r:System.Windows.Forms.dll @sources tests\Tests.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & .\tests\Tests.exe
    if ($LASTEXITCODE) { throw 'Tests failed' }
}


if ($Package) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $assets = Get-ChildItem -Path 'release\*.cmd','release\*.txt','release\config.json','release\templates\example.png' -File
    foreach ($name in @('WeChatQuietLogin','WeChatQuietLogin-source')) {
        $target = Join-Path $PSScriptRoot ($name+'.zip')
        $root = $PSScriptRoot+'\'
        if ($name -eq 'WeChatQuietLogin') {
            $files = @($assets) + @(Get-Item -LiteralPath release\WeChatQuietLogin.exe)
            $root += 'release\'
        } else {
            $files = @($assets) + @(Get-ChildItem -Path 'src\*.cs','src\Panel.xaml','src\Logo.ico','src\Night.png','src\login.png','tests\Tests.cs','build.ps1','README.md' -File)
        }
        $temp = $target+'.'+[guid]::NewGuid().ToString('N')
        $archive = [IO.Compression.ZipFile]::Open($temp,[IO.Compression.ZipArchiveMode]::Create,[Text.Encoding]::UTF8)
        try {
            foreach($file in $files) {
                $entry=$file.FullName.Substring($root.Length).Replace('\','/')
                [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.FullName,$entry) | Out-Null
            }
        } finally { $archive.Dispose() }
        Move-Item -LiteralPath $temp -Destination $target -Force
    }
}
