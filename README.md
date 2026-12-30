<p align="center"><img src="src/Mark.png" alt="" width="64"></p>
<h1 align="center">mibattery</h1>
<p align="center">为 Xiaomi Book Pro 14 设计的 Windows 11 续航助手</p>
<p align="center"><a href="https://github.com/Lucky-bees/mibattery/releases/latest">下载 Windows x64 版</a> · <a href="LICENSE">MIT License</a></p>

日常充到 **80%**，出门前右键托盘选「临时充满至 100%」，拔电后自动恢复。还可管理插电和电池供电时的刷新率、电源模式、熄屏时间和睡眠时间。

<p align="center">
  <img src="docs/dark.png" alt="深色面板" width="46%">
  <img src="docs/light.png" alt="浅色面板" width="46%">
</p>

## 快速开始

1. 从 [Releases](https://github.com/Lucky-bees/mibattery/releases) 下载名称含 `win-x64` 的 ZIP，把两个 EXE 解压到同一固定目录。升级前请取消旧版自启并退出托盘。新版会迁移 v1.0 电源设置，升级后可重新开启自启。
2. 运行 `mibattery.exe`。设置变更会自动保存。首次运行默认开启刷新率切换、亮度调节和提前节能。
3. 关闭面板后托盘仍会运行。左键点击图标打开面板，右键可设置开机自启、打开系统设置或退出。登录时只启动托盘。

工具面向 Windows 11 x64，适配 Xiaomi Book Pro 14 的 3120 × 2080 内屏。其他机型的显示模式、亮度接口和电源选项可能不同。程序没有数字签名。使用时无需联网。

## 养护充电

仅支持 **Xiaomi Book Pro 14（TM2424）**。首次点击「养护充电」并同意 Windows 管理员提示，等待面板显示「80% · 自动恢复」。其他功能无需安装充电组件。设置上限不会主动把已有的 100% 放电到 80%。

- 启动托盘、唤醒和供电切换时核对固件读数，偏离设定才写入。无需定时轮询电量。
- 接通电源并开启养护时，右键托盘选择「临时充满至 100%」。可手动取消，检测到拔电即恢复 80%。退出时会尝试结束临时充满。关机或托盘未运行时无法响应插拔事件。
- 关闭「养护充电」会将上限设为 100% 并停止接管。「恢复原设置」只影响其余电源选项。避免同时使用其他工具改写上限。若看到「未生效」，请检查机型、权限、任务计划程序和小米电脑管家。

组件通过原厂 WMI 接口工作。识别机型和成功读取上限后，才会把 Charge.exe 安装到 Program Files 下的 mibattery 目录，创建当前用户按需运行的高权限计划任务。该任务只读取上限或设置为 80% / 100%，核对后退出。请使用同一 Windows 管理员账户确认 UAC。主程序和应用清理无需管理员权限。

协议资料来自 [XiControl 的接口说明](https://github.com/Oksion/XiControl/blob/main/docs/01-wmi-protocol.md)和[充电档位记录](https://github.com/Oksion/XiControl/blob/main/docs/12-charge-levels.md)。本项目独立实现，仅使用 TM2424 的充电命令。

## 其他电池优化

| 选项 | 行为 |
| --- | --- |
| 自动刷新率 | 仅在单块受支持的内屏上启用。插电 120 Hz，电池 60 Hz。切换时可能短暂黑屏，可单独关闭。 |
| 降低亮度 | 拔电时仅降低高于 40% 的亮度。插电时若仍为 40%，尝试恢复原值。 |
| 提前节能 | 将电池节能阈值提高至至少 60%。 |
| 处理器节能 | 将电池模式下的处理器能效偏好提高至至少 75，默认关闭。计算密集型任务可能变慢。 |

## 应用清理

点击「清理应用」先预览候选名单。工具会检查当前用户会话的应用、可识别的自启项及部分关联进程。识别结果可能不完整，请逐项核对。

**点击「确认强制结束」会直接终止勾选的进程，未保存的工作会丢失。** 可取消勾选，也可按 Esc 放弃。清理只会手动触发。受权限限制、已退出或身份发生变化的进程可能被跳过。

<details>
<summary>查看确认弹窗</summary>
<p><img src="docs/confirm.png" alt="模拟应用名单及取消按钮" width="440"></p>
</details>

## 配置与退出

- 用户配置保存在 `HKCU\Software\mibattery`，备用配置位于 `%LOCALAPPDATA%\mibattery\profile.txt`。应用还会读取旧版 BookPower 的设置进行迁移。
- 电源参数写入当前 Windows 电源计划。单独退出托盘会保留电源设置并停止自动切换。若要撤销更改，先点击「恢复原设置」。
- 卸载前先关闭养护、取消自启、退出托盘。如果安装过组件，在解压目录的管理员终端运行 `.\Charge.exe /remove` 卸载充电任务及组件，再删除解压目录。如需清除偏好，可再移除上述配置和旧版配置。

## 从源码构建

在安装了 .NET Framework 4.x 编译器和 WPF 组件的 Windows x64 电脑上，从项目根目录运行以下命令。请先退出该目录下正在运行的程序。

```powershell
.\src\Build.cmd
```

输出为根目录下的 `mibattery.exe` 和 `Charge.exe`。可在 PowerShell 运行 `tests\Charge.Tests.ps1` 验证充电策略和报文，测试不会访问硬件。构建使用系统的 C# 编译器，图标和 XAML 一并嵌入。

## 许可

[MIT](LICENSE) · 独立社区项目，与小米公司无隶属关系。
