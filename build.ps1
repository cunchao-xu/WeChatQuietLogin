param([switch]$Test,[switch]$Package)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx = Join-Path $env:windir 'Microsoft.NET\Framework\v4.0.30319'
$compiler = Join-Path $fx 'csc.exe'
$refs = @('/nologo','/optimize+','/platform:anycpu','/warn:4','/warnaserror+','/r:System.Drawing.dll','/r:System.Web.Extensions.dll','/r:Microsoft.CSharp.dll','/r:System.Xaml.dll',
    "/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll",
    '/resource:src\Panel.xaml,Panel.xaml','/resource:src\Night.png,Night.png',
    '/resource:src\Dragon.png,Dragon.png','/resource:src\Dragon.ico,Dragon.ico',
    '/resource:src\Summer.png,Summer.png','/resource:src\Logo.ico,Logo.ico',
    '/resource:src\Recall.jpg,Recall.jpg','/resource:src\Recall.ico,Recall.ico',
    "/r:$fx\WPF\WindowsBase.dll", "/r:$fx\WPF\UIAutomationClient.dll", "/r:$fx\WPF\UIAutomationTypes.dll",
    '/resource:src\login.png,login.png')
$sources = Get-ChildItem -LiteralPath src -Filter '*.cs' | Select-Object -ExpandProperty FullName
& $compiler @refs /target:winexe /win32icon:src\Dragon.ico /out:release\WeChatQuietLogin.exe @sources
if ($LASTEXITCODE) { throw 'Build failed' }
if ($Test) {
    New-Item -ItemType Directory -Force -Path obj | Out-Null
    $testExe = 'obj\Tests.exe'
    & $compiler @refs /target:exe /define:TEST /main:QuietLogin.Tests "/out:$testExe" /r:System.Windows.Forms.dll @sources tests\Tests.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    Write-Output 'Testing WeChatQuietLogin'
    & $testExe
    if ($LASTEXITCODE) { throw 'Tests failed' }
}

if ($Package) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $outputDir = Join-Path $PSScriptRoot 'packages'
    New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
    # Use explicit paths so notes and custom samples stay local.
    $assets = Get-Item -LiteralPath @(
        'release\01-启用自启动.cmd','release\02-停用自启动.cmd',
        'release\03-只检测不点击.cmd','release\04-查看日志.cmd',
        'release\使用说明.txt','release\免责声明.txt','release\LICENSE-WeChatAutoLogin.txt',
        'release\config.json','release\templates\example.png'
    )
    $sourceFiles = Get-Item -LiteralPath @(
        'build.ps1','README.md','tests\Tests.cs','src\Panel.xaml','src\login.png',
        'src\Dragon.ico','src\Dragon.png','src\Logo.ico','src\Summer.png',
        'src\Recall.jpg','src\Recall.ico','src\Night.png',
        'design\Dragon.prompt.txt','design\DragonIcon.png','design\Summer.prompt.txt',
        'design\SummerIcon.png','design\Night.prompt.txt',
        'docs\PanelPreview.png','docs\ThemePreview.png'
    )
    foreach ($name in @('WeChatQuietLogin','WeChatQuietLogin-source')) {
        $target = Join-Path $outputDir ($name+'.zip')
        $root = $PSScriptRoot+'\'
        if ($name -eq 'WeChatQuietLogin') {
            $files = @($assets) + @(Get-Item -LiteralPath 'release\WeChatQuietLogin.exe')
            $root += 'release\'
        } else {
            $files = @($assets) + @($sourceFiles) + @(Get-Item -LiteralPath $sources)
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
        Write-Output $target
    }
}
