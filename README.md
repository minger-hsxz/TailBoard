# TailBoard

**中文** | [English](README.en.md)

轻量 Windows 看板，通过 SSH 同时查看多台 Linux 服务器的日志和 GPU 状态。默认四格，每格独立连接，可添加或移除窗口。界面为简体中文。

![TailBoard 示例：同时查看远程日志和 GPU 占用](docs/screenshot.png)

## 快速开始

1. 使用 Windows 10/11 x64，安装系统 OpenSSH 客户端，确保有 .NET Framework 4.8。远端需支持 POSIX shell 和 GNU tail。
2. 在终端运行 `ssh dev-box`，核对主机指纹，确保能通过密钥或 SSH Agent 免交互登录。自定义端口和跳板机可在 `%USERPROFILE%\.ssh\config` 中配置。
3. 双击 `build.cmd` 编译，再运行 `bin\TailBoard.exe`。无需安装第三方包。
4. 选择「日志」，输入 SSH 别名或 `user@example.org`，右侧输入绝对路径，例如 `/var/log/service.log`，按回车连接。

每次连接执行 `tail -n 120 -F`，能跟踪日志轮转。SSH 返回 255 时每隔 15 秒重试。暂停滚动时仍接收数据，缓存有上限，长时间暂停可能丢弃较早内容。

## GPU 监控

每个窗口可独立选择「日志」或「nvitop」。选择 nvitop 后只需填写服务器并连接。切换模式会保留日志路径，正在监控的窗口在参数完整时自动重连。旧配置默认使用日志模式。

GPU 模式在同一条 SSH 连接中循环执行 [nvitop](https://github.com/XuehaiPan/nvitop) 的 `--once --no-unicode` 快照，每次完成后等待 3 秒，画面只保留最新一帧。暂停刷新只冻结显示，停止连接才会结束采集。支持横向滚动，不提供交互式终端操作。

概览按卡显示显存和 GPU 利用率。低于 30% 显示绿色，30% 起显示黄色，80% 起显示红色。选择「查看进程与原文」可检查完整输出。无法解析时显示原文。

远端需要 NVIDIA 驱动和 nvitop。连接时先通过 `conda info --base` 定位 base，也会从 ~/.bashrc 中读取 Conda 初始化脚本的绝对路径（不执行配置文件），优先使用该环境的 `bin/nvitop`。如果 SSH 没有加载 Conda，还会检查用户目录下的 miniconda3、anaconda3、miniforge3、mambaforge，以及 /opt 下的 conda、miniconda3、anaconda3 和 miniforge3。最后回退到 SSH 的 PATH 和 ~/.local/bin。

无需手动激活 base。自定义安装位置可将 Conda 的 condabin 目录加入非交互 SSH 的 PATH。程序只在当前 SSH 会话中调整 PATH。

## 重启与隐私

程序在 `%LOCALAPPDATA%\TailBoard\panels.xml` 和备份文件中以明文保存服务器、路径、模式和连接开关。它不保存密码或日志正文。退出时仍在监控的窗口会在下次启动时重连。每次从最新 120 行开始，不补读关机期间的全部输出。

仅使用可信的 SSH 配置和服务器。应用启用严格主机密钥校验。遇到连接失败时，可先在终端运行 `ssh -o BatchMode=yes dev-box` 排查认证问题。

## 开发

在 Windows PowerShell 中运行 `.\build.cmd test` 构建并测试 SSH 地址校验、配置恢复、GPU 快照解析和 Conda 探测命令。源码位于 `TailBoard.cs`，测试位于 `Tests.cs`。GitHub Actions 在 push 和 pull request 时运行相同命令，并上传 Windows x64 构建产物。

## License

[MIT](LICENSE)
