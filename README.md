# WeChatQuietLogin

面向 Windows 10 / 11 的无界面微信登录辅助工具。使用与卸载说明见 [使用说明](release/使用说明.txt)。

## 构建与测试

在此目录的 PowerShell 运行 `.\build.ps1 -Test`，用系统 .NET Framework 4.x 的 csc.exe 生成 release\WeChatQuietLogin.exe 和 tests\Tests.exe。省略 -Test 可仅构建交付程序。加 -Package 生成程序包和源码包，均排除运行日志。无需 NuGet、Python 或外部网络服务。

测试使用独立的编译符号 TEST，将启停逻辑重定向到临时目录和随机的 HKCU\Software\QuietLoginTest-* 子项，测试后清理。只向测试进程自己的模拟窗口发送点击。需要交互式 Windows 桌面。Windows 自启动项、真实账号点击和需要手机确认的流程没有在测试中执行。

## 结构

- App.cs 管理单实例、超时、两次识别确认、原地启停和 logs 目录的状态日志。
- Settings.cs 读取 EXE 所在目录的 config.json 并验证参数。
- Client.cs 读取同一会话的微信进程，检查本地 Authenticode 签名与发布者，按需启动一次。
- Desktop.cs 负责 DPI、顶层窗口筛选、UI Automation、PrintWindow 以及定向消息。
- Vision.cs 提取绿色连通区域，按归一化文字特征匹配并排除相似按钮。
- login.png 使用原项目的登录按钮样本。授权及出处见 release 目录。

## 命令行

- 无参数或 --startup 执行一次自动登录辅助。
- --dry-run 只检测，输出到本地日志。
- --enable 直接将当前 EXE 注册为用户登录时的启动项。
- --disable 停用并通知运行中的助手停止。

退出码 0 代表操作完成或已有实例，1 为异常，2 为等待超时或主动停止，3 为无法安全发送消息，4 为参数错误，5 为启动项冲突或写入验证失败，6 为日志不可写，7 为配置有误，8 为检测时已有实例。退出码不能作为已登录的凭据。
