<div align="center">

<img src="PCL.Launcher/Assets/Images/icon.svg" alt="PCL RUST" width="80" height="80">

# PCL RUST

[rust-mc](https://github.com/zerogzy/rust-mc) 的启动器

[下载](https://github.com/zerogzy/PCL-RUST/releases/latest) · [更新日志](CHANGELOG.md) · [反馈问题](https://github.com/zerogzy/PCL-RUST/issues)

</div>

> [!IMPORTANT]
> PCL RUST 是第三方独立进行的二次创作，不是 PCL 或 PCL CE 的官方版本，和两边的开发者没有从属关系，他们也不为它提供支持。
> 遇到问题请在[本仓库](https://github.com/zerogzy/PCL-RUST/issues)反馈，不要去找 PCL 或 PCL CE。

## 使用

1. 从[发行版页面](https://github.com/zerogzy/PCL-RUST/releases/latest)下载 `PCL-RUST-<版本>-windows-x64.zip`，解压到一个单独的文件夹。
2. 打开 `PCL RUST.exe`，新建一个档案，点「下载游戏」。
3. 点「启动游戏」。第一次会从 GitHub 下载约 190 MB 的游戏本体。

需要 64 位 Windows 10 或 11，不用另外装 .NET。

## 和 PCL CE 不同的地方

- 启动的是 rust-mc，不是 Java 版 Minecraft，所以没有 Java 和加载器的设置。
- 下载页只列出验证过能在 rust-mc 里用的模组、数据包、资源包和光影包。
- 更新和反馈都指向本仓库，没有联机大厅。

## 自己编译

需要 .NET 11 SDK。

```powershell
dotnet run --project PCL.Launcher                      # 调试运行
dotnet test PCL.Test -c CI -p:Platform=AnyCPU          # 测试
pwsh scripts/package-windows.ps1 -Version 0.1.0        # 打发布包，在 dist 里
```

代码结构见 [AGENTS.md](AGENTS.md)。

## 致谢

- [PCL](https://github.com/Meloong-Git/PCL)，作者龙腾猫跃。喜欢的话可以[赞助原作者](https://afdian.com/a/LTCat)。
- [PCL CE](https://github.com/PCL-Community/PCL-CE)，作者 PCL Community 和各位贡献者。本仓库基于它的 2.15.1 版（提交 `deb52016`）修改。

## 许可证

`PCL.Launcher` 和 `PCL.Launcher.Core` 见各自目录里的 [`LICENCE`](PCL.Launcher.Core/LICENCE)，其余目录见 [`LICENSE`](LICENSE)。
