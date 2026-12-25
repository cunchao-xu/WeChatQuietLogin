param([switch]$Test,[switch]$Package)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx = Join-Path $env:windir 'Microsoft.NET\Framework\v4.0.30319'
$compiler = Join-Path $fx 'csc.exe'
$refs = @('/nologo','/optimize+','/platform:anycpu','/warn:4','/warnaserror+','/r:System.Drawing.dll','/r:System.Web.Extensions.dll','/r:Microsoft.CSharp.dll','/r:System.Xaml.dll',
    "/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll",
    '/resource:src\Panel.xaml,Panel.xaml','/resource:src\Night.png,Night.png',
    '/resource:src\Summer.png,Summer.png','/resource:src\Logo.ico,Logo.ico',
    '/resource:src\Recall.jpg,Recall.jpg','/resource:src\Recall.ico,Recall.ico',
    "/r:$fx\WPF\WindowsBase.dll", "/r:$fx\WPF\UIAutomationClient.dll", "/r:$fx\WPF\UIAutomationTypes.dll",
    '/resource:src\login.png,login.png')
$sources = Get-ChildItem -LiteralPath src -Filter '*.cs' | Select-Object -ExpandProperty FullName
& $compiler @refs /target:winexe /win32icon:src\Logo.ico /out:release\WeChatQuietLogin.exe @sources
if ($LASTEXITCODE) { throw 'Build failed' }
if ($Test -or $Package) {
    New-Item -ItemType Directory -Force -Path obj\Tianyi | Out-Null
}
if ($Test) {
    foreach ($edition in @('Standard','Tianyi')) {
        $directory = Join-Path 'obj' $edition
        New-Item -ItemType Directory -Force -Path $directory | Out-Null
        $testExe = Join-Path $directory 'Tests.exe'
        $symbols = if ($edition -eq 'Tianyi') {'TEST,TIANYI'} else {'TEST'}
        & $compiler @refs /target:exe "/define:$symbols" /main:QuietLogin.Tests "/out:$testExe" /r:System.Windows.Forms.dll @sources tests\Tests.cs
        if ($LASTEXITCODE) { throw "$edition test build failed" }
        Write-Output "Testing $edition"
        & $testExe
        if ($LASTEXITCODE) { throw "$edition tests failed" }
    }
}


if ($Package) {
    & $compiler @refs /target:winexe /define:TIANYI /win32icon:src\Recall.ico /out:obj\Tianyi\WeChatQuietLogin.exe @sources
    if ($LASTEXITCODE) { throw 'Tianyi build failed' }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $assets = Get-ChildItem -Path 'release\*.cmd','release\*.txt','release\config.json','release\templates\example.png' -File
    foreach ($name in @('WeChatQuietLogin','WeChatQuietLogin-Tianyi','WeChatQuietLogin-source')) {
        $target = Join-Path $PSScriptRoot ($name+'.zip')
        $root = $PSScriptRoot+'\'
        if ($name -ne 'WeChatQuietLogin-source') {
            $exe = if ($name -eq 'WeChatQuietLogin-Tianyi') {'obj\Tianyi\WeChatQuietLogin.exe'} else {'release\WeChatQuietLogin.exe'}
            $files = @($assets) + @(Get-Item -LiteralPath $exe)
            $root += 'release\'
        } else {
            $files = @($assets) + @(Get-ChildItem -Path 'src\*.cs','src\Panel.xaml','src\Logo.ico','src\Summer.png','src\Recall.jpg','src\Recall.ico','design\Summer.prompt.txt','src\Night.png','src\login.png','tests\Tests.cs','build.ps1','README.md' -File)
        }
        $temp = $target+'.'+[guid]::NewGuid().ToString('N')
        $archive = [IO.Compression.ZipFile]::Open($temp,[IO.Compression.ZipArchiveMode]::Create,[Text.Encoding]::UTF8)
        try {
            foreach($file in $files) {
                $entry=if ($file.Extension -eq '.exe') { $file.Name } else { $file.FullName.Substring($root.Length).Replace('\','/') }
                [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.FullName,$entry) | Out-Null
            }
        } finally { $archive.Dispose() }
        Move-Item -LiteralPath $temp -Destination $target -Force
    }
}
