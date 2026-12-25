# TailBoard

[中文](README.md) | **English**

A lightweight Windows dashboard for monitoring remote logs and GPU usage over SSH. One window can show several Linux servers at once. The default layout is four panes; each pane connects independently, and you can add or remove panes. The app UI is Simplified Chinese.

![TailBoard example: remote logs and GPU usage in one window](docs/screenshot.png)

## Quick start

1. Use Windows 10/11 x64 with the built-in OpenSSH client and .NET Framework 4.8. Remote hosts need a POSIX shell and GNU tail.
2. Run `ssh dev-box` in a terminal, verify the host fingerprint, and make sure key or SSH Agent login works without a prompt. Custom ports and jump hosts can be set in `%USERPROFILE%\.ssh\config`.
3. Double-click `build.cmd` to compile, then run `bin\TailBoard.exe`. No third-party packages are required.
4. Choose 「日志」, enter an SSH alias or `user@example.org`, enter an absolute path such as `/var/log/service.log` on the right, and press Enter to connect.

Each connection runs `tail -n 120 -F`, so log rotation is followed. If SSH returns 255, TailBoard retries every 15 seconds. Pausing scroll still receives data; the buffer has a size limit, so a long pause may drop older lines.

## GPU monitoring

Each pane can independently choose 「日志」 or 「nvitop」. nvitop mode only needs a server name. Switching modes keeps the log path; a pane that is already monitoring reconnects automatically when the fields are complete. Older configs default to log mode.

GPU mode loops [nvitop](https://github.com/XuehaiPan/nvitop) `--once --no-unicode` snapshots on the same SSH connection, waits 3 seconds after each snapshot, and keeps only the latest frame. Pausing refresh freezes the display; capture stops only when the connection is stopped. Horizontal scrolling is supported. Interactive terminal controls are not.

The overview shows memory and GPU utilization per card. Values below 30% are green, 30% and above are yellow, and 80% and above are red. Choose 「查看进程与原文」 to inspect the full output. If parsing fails, the raw text is shown.

Remote hosts need an NVIDIA driver and nvitop. On connect, TailBoard locates Conda base with `conda info --base`, and also reads the absolute path of the Conda init script from ~/.bashrc without executing the file. It prefers that environment's `bin/nvitop`. If SSH did not load Conda, it also checks miniconda3, anaconda3, miniforge3, and mambaforge under the user home, plus conda, miniconda3, anaconda3, and miniforge3 under /opt. Finally it falls back to the SSH PATH and ~/.local/bin.

You do not need to activate base by hand. For a custom install, add Conda's condabin directory to the non-interactive SSH PATH. TailBoard adjusts PATH only inside the current SSH session.

## Restart and privacy

The app stores servers, paths, modes, and connection switches in plaintext in `%LOCALAPPDATA%\TailBoard\panels.xml` and a backup file. It does not store passwords or log text. Panes that were still monitoring on exit reconnect on the next launch. Each start reads the latest 120 lines and does not backfill output produced while the app was closed.

Use only trusted SSH configs and servers. The app enables strict host key checking. If a connection fails, first run `ssh -o BatchMode=yes dev-box` in a terminal to debug authentication.

## Development

In Windows PowerShell, run `.\build.cmd test` to build and test SSH destination checks, config restore, GPU snapshot parsing, and Conda discovery. Source is in `TailBoard.cs`; tests are in `Tests.cs`. GitHub Actions runs the same command on push and pull request, and uploads a Windows x64 build artifact.

## License

[MIT](LICENSE)
