# 考研专注管家 Kaoyan Guardian

一个 Windows 桌面端学习监督工具，核心目标是：开始专注后减少刷网页、玩游戏和乱开软件的概率，同时记录每天的学习与分心情况。

## 功能

- 番茄钟：支持倒计时和正向计时。
- Todo：像块编辑器一样编辑任务，`Enter` 在当前任务下方新增，空任务再按 `Delete/Backspace` 删除。
- 时间轴：合并连续活动，过滤短记录，最新记录显示在最上方。
- 网站封锁：通过 Chrome/Edge 扩展上报网址并执行专注期/全天封锁。
- 软件监督：记录前台软件使用时长，专注期可关闭黑名单进程。
- 日历打卡：记录起床、到达工位、睡觉时间。
- AI 复盘：可配置 OpenAI API Key，用当天聚合数据生成复盘和建议。

## 快速使用发布包

1. 下载并解压 `KaoyanGuardian-Demo-win-x64.zip`。
2. 双击 `Install-KaoyanGuardian.cmd`，或直接双击 `KaoyanGuardian.App.exe`。
3. 程序会创建桌面快捷方式：`Kaoyan Guardian.lnk`。
4. 首次启动会打开浏览器扩展目录和 Edge 扩展页。
5. 在 Edge/Chrome 扩展页开启“开发人员模式”，点击“加载解压缩的扩展”，选择发布包里的 `browser-extension` 文件夹。

> 浏览器安全限制不允许普通 exe 静默安装扩展，所以扩展需要用户手动确认加载。

## 从源码构建

```powershell
cd D:\01-study\kaoyan-guardian
.\.dotnet\dotnet.exe build .\KaoyanGuardian.sln -c Release
```

生成 Demo 包：

```powershell
.\tools\build-demo-package.ps1
```

输出位置：

- `publish\`：桌面程序发布目录。
- `dist\KaoyanGuardian-Demo\`：可直接分发的目录。
- `dist\KaoyanGuardian-Demo-win-x64.zip`：可上传到 GitHub Release 的压缩包。

## 浏览器扩展

扩展目录：`browser-extension`

加载步骤：

1. 打开 `edge://extensions` 或 `chrome://extensions`。
2. 开启“开发人员模式”。
3. 点击“加载解压缩的扩展”。
4. 选择 `browser-extension` 文件夹。
5. 保持桌面程序运行，扩展会访问 `http://127.0.0.1:43157` 上报当前标签页。

## 权限说明

- 普通权限可使用：番茄钟、Todo、时间轴、软件统计、扩展封锁、AI 复盘。
- 修改 hosts 文件需要管理员权限；这是域名级兜底封锁，不是默认必需。
- 浏览器扩展需要用户在浏览器中手动加载。
- OpenAI API Key 只保存在本地设置中；AI 复盘只发送聚合摘要，不上传完整浏览历史。

## 自定义

- 主界面 UI：`src/KaoyanGuardian.App/MainWindow.xaml`
- 全局颜色和字体：`src/KaoyanGuardian.App/App.xaml`
- 本地数据和统计逻辑：`src/KaoyanGuardian.App/Services/GuardianStore.cs`
- 浏览器扩展：`browser-extension`
- 默认封锁规则：在 `GuardianStore.SeedDefaultRules()` 中调整。

## 常见问题

### 双击后没有网页封锁效果

确认桌面程序正在运行，并且浏览器扩展已经加载。扩展页里可以重新加载 `browser-extension`。

### 为什么不能自动安装浏览器扩展？

Chrome/Edge 不允许普通第三方 exe 静默安装扩展。为了安全和兼容，Demo 包采用“打开扩展页 + 用户加载解压缩扩展”的方式。

### AI 复盘报错

在“设置”页填写 OpenAI API Key，并确认模型名可用。没有 API Key 不影响番茄钟、封锁和记录功能。

### hosts 封锁失败

hosts 文件属于系统文件，需要以管理员身份运行程序后再使用 hosts 兜底功能。
