# LOL 开机自启管理（英雄联盟国服）

一个带图形界面的小工具，用于管理英雄联盟国服（腾讯 TCLS 启动器）的 `Client_26` 开机自启项。

## 背景

英雄联盟国服登录程序 `TCLS\client.exe` 每次启动都会以管理员权限写入开机自启项：

```
HKLM\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run
  Client_26 = ...\League of Legends\Launcher\startup_runner.exe
```

手动删除后，下次启动 `client.exe` 又会被重新写入，客户端里没有提供关闭开关。

本工具的处理方式：

1. 删除现有的 `Client_26` 值；
2. 给上述 32 位 Run 注册表键添加当前用户的 **拒绝 SetValue** 权限，使启动器之后无法再写入；
3. 在 `StartupApproved\Run32` 中写入 `Client_26` 禁用记录，作为第二道保险。

## 功能

- **屏蔽开机自启**：一键完成上述操作（需要管理员权限）
- **恢复默认（撤销屏蔽）**：移除拒绝权限和禁用记录，下次启动 LOL 时会重新写入自启项
- **显示路径**：
  - 直接从注册表读取 `Client_26` 当前指向的路径
  - 值不存在时，自动从已保存设置、注册表安装记录或常见游戏目录探测 LOL 游戏目录
- **选择游戏目录**：手动指定游戏根目录并记住
- **内置说明**：说明文本已嵌入 exe，无需随附外部文件

## 使用

1. 从 [Releases](https://github.com/gyynmd/lol-autostart-manager/releases) 下载 `LOL-Autostart-Manager.exe`（发布页显示名称为“LOL开机自启管理.exe”）
2. 双击运行，在 UAC 提示中点击“是”
3. 点击“屏蔽开机自启”
4. 之后正常启动游戏即可；需要撤销时点击“恢复默认（撤销屏蔽）”

## 副作用

拒绝权限加在整个 32 位 Run 注册表键上，而不只是 `Client_26` 这一个值。因此当前用户下，其他 32 位程序或安装器尝试为“所有用户”添加开机自启项时可能失败。在工具内点击“恢复默认”即可完整撤销。

## 构建

环境要求：Windows 10/11，.NET Framework 4.x（使用系统自带的 `csc.exe`）。

```powershell
Set-ExecutionPolicy Bypass -Scope Process
.\build.ps1
```

输出：`bin\LolAutostartManager.exe`

## 项目结构

| 文件 | 说明 |
| --- | --- |
| `Program.cs` | 主程序源码（WinForms） |
| `app.manifest` | 管理员权限清单 |
| `help.txt` | 内嵌说明文本（通过 exe 资源内嵌） |
| `build.ps1` | 编译脚本 |
| `README.md` | 本文件 |

## 说明

- 仅用于本机自启动管理。
- 本项目与腾讯、拳头游戏（Riot Games）无关。
- 运行时会修改 `HKLM` 下的注册表项，所以需要管理员权限。
