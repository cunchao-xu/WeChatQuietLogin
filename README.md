# WeChatQuietLogin

面向 Windows 10 / 11 的微信登录辅助工具。手动打开使用图形面板，登录 Windows 时静默运行。使用与卸载说明见 [使用说明](release/使用说明.txt)。

## 快速使用

构建后双击 `release/WeChatQuietLogin.exe`，在微信登录页点击「一键测试」。测试只识别当前窗口，「立即登录」才会发送点击。开机自启动可独立控制，安装后可从开始菜单打开。卸载会移除应用登记和快捷方式，保留程序目录及日志。

## 面板外观

标准版默认使用「海风来信」，洛天依版默认使用「洛天依 · 再声 Recall」。两个版本均可在「换肤」中选择这两款主题、「窗边月色」「薄荷绿」或本地图片。切换洛天依主题时，面板头像和窗口图标也会更新。文件管理器里的 EXE 图标由版本决定。

选择保存在 EXE 同目录的 `appearance.local`，优先于版本默认值，不进入 Git 或发布包。两个版本应分别解压，任选一个启用自启动。静默登录进程不会加载主题图。

### 素材说明

- 「海风来信」横幅由图像生成工具根据文字描述生成，Q 版图标仅参考该横幅生成。生成记录见 [Summer.prompt.txt](design/Summer.prompt.txt)。
- 「洛天依 · 再声 Recall」使用《再声 Recall》横版主视觉（`src/Recall.jpg`），Q 版图标（`src/Recall.ico`）由 AI 参考同系列插画生成。角色和原画权益归相应权利人所有。本项目未核实这些素材的再分发授权。
- [随附的 MIT 许可](release/LICENSE-WeChatAutoLogin.txt)涉及来自 WeChatAutoLogin 的登录按钮样本，不涵盖洛天依角色、插画及其衍生图标。两个版本均内嵌上述主题素材。

## 构建与测试

在项目目录中使用 PowerShell 运行 `.\build.ps1 -Test -Package`。脚本使用系统 .NET Framework 4.x 的 csc.exe，分别在 `obj/Standard` 和 `obj/Tianyi` 运行测试并生成以下压缩包。无需 NuGet、Python 或外部网络服务。

- `WeChatQuietLogin.zip` 为标准版。
- `WeChatQuietLogin-Tianyi.zip` 为洛天依版，使用专属 EXE 图标。
- `WeChatQuietLogin-source.zip` 包含两个版本共用的源码与构建素材。

只运行 `.\build.ps1` 会生成标准版 `release/WeChatQuietLogin.exe`。所有压缩包均排除运行日志与个人外观设置。

测试使用独立的编译符号 TEST，将启停逻辑重定向到临时目录和随机的 HKCU\Software\QuietLoginTest-* 子项，测试后清理。只向测试进程自己的模拟窗口发送点击。需要交互式 Windows 桌面。Windows 自启动项、真实账号点击和需要手机确认的流程没有在测试中执行。

## 结构

- Dashboard.cs 和 Panel.xaml 提供 WPF 控制面板、独立任务进程和日志查看器。
- Integration.cs 管理当前用户的开始菜单、应用卸载条目与启动状态。
- App.cs 管理单实例、超时、两次识别确认、原地启停和 logs 目录的状态日志。
- Settings.cs 读取 EXE 所在目录的 config.json 并验证参数。
- Client.cs 读取同一会话的微信进程，检查本地 Authenticode 签名与发布者，按需启动一次。
- Desktop.cs 负责 DPI、顶层窗口筛选、UI Automation、PrintWindow 以及定向消息。
- Vision.cs 提取绿色连通区域，按归一化文字特征匹配并排除相似按钮。
- login.png 使用原项目的登录按钮样本。授权及出处见 release 目录。

## 命令行

- 无参数或 --panel 打开控制面板。
- --startup 无界面执行一次自动登录辅助。
- --uninstall 询问确认后卸载当前目录的系统登记。
- --dry-run 只检测，输出到本地日志。
- --enable 直接将当前 EXE 注册为用户登录时的启动项。
- --disable 停用并通知运行中的助手停止。

退出码 0 代表操作完成或已有实例，1 为异常，2 为等待超时或主动停止，3 为无法安全发送消息，4 为参数错误，5 为启动项冲突或写入验证失败，6 为日志不可写，7 为配置有误，8 为检测时已有实例。退出码不能作为已登录的凭据。
