# FindDLL 缺失运行库助手

FindDLL 自动识别 Windows 系统错误弹窗中的缺失 DLL，并为支持的文件匹配微软 Visual C++ 运行库。

**[下载 FindDll.exe](https://github.com/Kuitous/FindDLL/releases/latest/download/FindDll.exe)** · [查看版本记录](https://github.com/Kuitous/FindDLL/releases)

![FindDLL 主窗口：识别两个 VC++ 运行库文件和一个需手动处理的插件](screenshot.png)

截图中的三条记录来自模拟的系统错误弹窗。

## 使用方法

在 Windows 10/11 双击 `FindDll.exe`。监测本身无需管理员权限，最小化后仍运行。关闭窗口即停止监测并清除记录。

1. 保持助手运行，启动报错的软件。让“系统错误”弹窗停留至少一秒。
2. 选中列表中的 DLL，关闭报错软件。按**出错软件**的位数选择 x86（32 位）或 x64（64 位），不是按 Windows 位数选择。
3. 点击“下载并安装”，确认包名，按 WinGet 和微软安装器的提示操作。已安装时可选择修复。安装完成后重试原程序。

支持常见 Visual C++ 2010、2012、2013 和 2015 及以后 v14 系列运行库文件名。通过 WinGet 的 winget 源按固定包 ID 安装微软运行库，具体文件位置由安装器决定。安装需联网、可用的 Windows 应用安装程序 (WinGet)，并可能需要管理员确认。旧版运行库已停止支持，仅在原软件确实需要时安装。

其他 DLL 只记录，不从第三方网站下载单文件。软件私有 DLL 建议使用原厂安装包修复；Windows 系统文件可参考[微软系统文件检查说明](https://support.microsoft.com/help/929833)。

监测每 650 毫秒检查一次当前桌面中标题以“系统错误”“系統錯誤”或“System Error”结尾的可见窗口，读取标准静态文本。自绘、权限隔离、瞬间关闭的弹窗可能无法识别。同一程序和文件合并记录；清空后，需先关闭弹窗，待下一次扫描后重新触发。列表中的程序名来自标题，不能据此验证程序身份。

## 编译
使用 Windows 自带的 .NET Framework 4.x C# 编译器。关闭正在运行的助手，运行 `build.cmd` 即可编译并执行离线自测。自测不安装运行库。
