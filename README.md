# TailBoard

A lightweight Windows dashboard for following multiple remote log files over SSH.

在一个窗口里跟踪多台 Linux 服务器上的日志。默认四格，每格独立连接，可添加或移除窗口。界面为简体中文。

## 快速开始

1. 使用 Windows 10/11 x64，安装系统 OpenSSH 客户端，确保有 .NET Framework 4.8。远端需支持 POSIX shell 和 GNU tail。
2. 在终端运行 `ssh dev-box`，核对主机指纹，确保能通过密钥或 SSH Agent 免交互登录。自定义端口和跳板机可在 `%USERPROFILE%\.ssh\config` 中配置。
3. 双击 `build.cmd` 编译，再运行 `bin\TailBoard.exe`。无需安装第三方包。
4. 左侧输入 SSH 别名或 `user@example.org`，右侧输入绝对路径，例如 `/var/log/service.log`，按回车连接。

每次连接执行 `tail -n 120 -F`，能跟踪日志轮转。SSH 返回 255 时每隔 15 秒重试。暂停滚动时仍接收数据，缓存有上限，长时间暂停可能丢弃较早内容。

## 重启与隐私

程序在 `%LOCALAPPDATA%\TailBoard\panels.xml` 和备份文件中以明文保存服务器、路径和连接开关。它不保存密码或日志正文。退出时仍在监控的窗口会在下次启动时重连。每次从最新 120 行开始，不补读关机期间的全部输出。

仅使用可信的 SSH 配置和服务器。应用启用严格主机密钥校验。遇到连接失败时，可先在终端运行 `ssh -o BatchMode=yes dev-box` 排查认证问题。

## 开发

在 Windows PowerShell 中运行 `.\build.cmd test` 构建并测试 SSH 地址校验和配置序列化。源码位于 `TailBoard.cs`，测试位于 `Tests.cs`。GitHub Actions 在 push 和 pull request 时运行相同命令，并上传 Windows x64 构建产物。

## License

[MIT](LICENSE)
