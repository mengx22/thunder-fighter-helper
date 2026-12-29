$ErrorActionPreference='Stop'
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $common=@('后台版源码\Version.cs','后台版源码\App.cs','后台版源码\Launcher.cs','后台版源码\Window.cs','后台版源码\Runner.cs','后台版源码\Modes.cs','后台版源码\Flow.cs','后台版源码\Quota.cs','后台版源码\Automatic.cs')
    $tests=$common+@('后台版源码\Tests.cs','后台版源码\FlowTests.cs','后台版源码\AutoTests.cs')
    & $csc /nologo /codepage:65001 /optimize+ /target:exe /main:Test /r:System.Web.Extensions.dll /out:后台版源码\后台自测.exe @tests
    if ($LASTEXITCODE -ne 0) { throw '测试程序编译失败' }
    & .\后台版源码\后台自测.exe
    if ($LASTEXITCODE -ne 0) { throw '测试未通过' }
    & $csc /nologo /codepage:65001 /optimize+ /target:winexe /r:System.Web.Extensions.dll '/out:雷霆战鸡-后台自动版 v2.3.exe' @common
    if ($LASTEXITCODE -ne 0) { throw '主程序编译失败' }
} finally {
    Pop-Location
}
