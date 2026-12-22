# 羽·云桥 1.0

羽·云桥让两台 Windows 电脑自动同步一个或多个文件夹。你可以把办公室电脑的论文、图表和实验记录，分别同步到笔记本上的不同位置。

![羽·云桥的双目录同步界面（示例数据）](preview.png)

## 安装与配对

1. 在仓库的 Releases 页面下载 YuYunQiao-Setup.exe，在两台 Windows 10/11 x64 电脑上分别安装。
2. 在第一台电脑拖入文件夹，复制设备码。在第二台电脑输入设备码，回到第一台核对配对请求。
3. 在第二台电脑为每个邀请选择一个空目录。两台电脑同时在线并连接后，修改会自动同步。

**双向同步会传播删除操作。** 建议先用测试文件验证，再添加已独立备份的资料。对方修改或删除文件后，本机最多保留 10 个旧版本。

引擎使用 Syncthing v2.2.0。默认允许跨网络连接，安装时可勾选仅使用局域网。详见[使用指南](Guide.txt)。

## 构建

在 Windows x64 上安装 .NET Framework 4.8、.NET SDK 8 或更高版本，确保能使用 PowerShell、curl.exe 和 dotnet。把源码解压到一个独立目录后，在含 build.ps1 的目录运行以下命令。

~~~powershell
.\build.ps1
~~~

脚本使用 SDK 内的 Roslyn 编译器和系统 Framework 程序集，在项目根目录创建 build 文件夹，生成 YuYunQiao-Setup.exe。用户只需安装该文件。构建时会从 GitHub Releases 下载官方压缩包并核对固定 SHA-256。也可先把对应压缩包放在项目根目录内的 build\engine.zip。程序运行时不需要 SDK 或单独安装 Syncthing。

## 测试

每次运行测试会在 build 下保留单独的测试目录，包含测试引擎的临时身份，不要发布这些目录。以下命令请依次运行。

~~~powershell
.\build.ps1 -Test
.\build.ps1 -Preview
.\build.ps1 -Smoke
~~~

- Test.cs 启动两个隔离的回环 TCP 实例，禁用局域网发现、全局发现和中继。测试真实引擎收发、配对、多个目录、中文路径、历史、离线补传、删除、反向发起共享、暂停、移除和解除配对。
- Preview 生成窗口截图与测试安装目录，列表使用示例数据。带 preview 后缀的程序仅用于界面检查。
- Smoke.cs 使用反射从正式安装包释放文件至临时目录，校验客户端和引擎，使用回环端口运行托盘客户端和状态轮询后退出。跳过桌面快捷方式、注册表、登录启动与卸载的系统集成操作。
- 发布前仍建议在两台真实 Windows 电脑上验证局域网发现、跨网连接、大文件、登录启动及卸载。当前自动化测试不覆盖这些环境。

## 结构与更新

- Setup.cs、Setup.xaml 和 Maintenance.cs 管理当前用户安装、快捷方式、启动项与卸载。
- Common.cs、Theme.xaml 和 Icon.cs 提供样式、资源和程序图标。Main.xaml、Client.cs 实现设备配对、拖放、目录操作、后台轮询和托盘。
- Engine.cs 通过本机回环地址调用 Syncthing REST 接口，使用独立数据目录、随机管理密码与 API 密钥。未配置自动接受共享目录。设备之间需核对设备码，每次接收新共享需选空目录。
- 引擎关闭自动升级。更新版本时须核验新版上游发行资产，更新 build.ps1 内的文件名、版本与压缩包哈希、Smoke.cs 的可执行文件哈希及指南内的来源地址，再重新执行测试。
- 官方发行资产见 [Syncthing v2.2.0](https://github.com/syncthing/syncthing/releases/tag/v2.2.0)，原版引擎按 MPL 2.0 分发。安装程序附带上游许可和作者清单，对应源码获取方式见 Guide.txt。
