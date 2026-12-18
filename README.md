# 三语通 · SanyuTong

输入中文拼音，选对汉字，再按 **F6** 在韩语、日语、英语之间切换。三种语言共用一份本地翻译模型，不需要账号或在线翻译服务。

![三语通免安装版：输入 jintiantianqibucuo，确认中文“今天天气不错”，显示韩语译文](assets/sanyutong.png)

## 1.1.0 更新

安装版新增登录自启动开关，支持由应用显示 Windows 输入法候选。升级时请先用原安装包卸载 1.0.0；若提示重启，重启后再安装新版。详见 [升级步骤](docs/INSTALL.md)。

## 先试哪一版？

在 **Releases → v1.1.0** 选一份即可。适用于 Windows 10 / 11 x64，需 .NET Framework 4.8。每份约 1.2 GB，解压或安装时请另留约 1.2 GB 可用空间。源码不含翻译模型，不能代替下面的离线包。

| 想怎么用 | 下载文件 | 第一次使用 |
| --- | --- | --- |
| 在独立窗口翻译，复制到聊天框 | `SanyuTong-1.1.0-portable-win-x64.zip` | 完整解压，打开 `SanyuTong-1.1.0/Sanyu.exe`，无需管理员权限 |
| 像中文输入法一样直接打出译文 | `SanyuTong-1.1.0-win-x64.exe` | 先添加简体中文，运行安装包，按 **Win + 空格** 选择「三语通 1.1.0」 |

当前安装包未签名。请从可信来源下载，用同版 `SHA256SUMS.txt` 核对文件。安装后请保留安装包，再次运行同一版本可卸载。安装版默认在登录 Windows 时自动启动，可在托盘菜单里关闭。免安装版只用于窗口翻译。

## 用一句话试试

在窗口输入 `jintiantianqibucuo`，确认中文是「今天天气不错」。如果选错字，可以点选其他候选或直接改中文。切换语言时不用再打一遍。

| 韩语 | 日语 | 英语 |
| --- | --- | --- |
| 오늘 날씨가 좋네요. | 今日はいい天気ですね。 | It's nice out today. |

- **窗口**：按 F6 换语言，按 Ctrl + Enter 复制译文。也可以直接粘贴中文。
- **输入法**：有拼音候选时按 F6 换语言，确认译文出现后按空格上屏。按 Enter 则输入原拼音。应用内候选和直接输入的[测试方法](docs/USAGE.md#在全屏应用或游戏里输入)。
- **语气**：每种语言分别记住上次的选择。韩语的游戏术语规则只在相应模式生效。

常用句可直接匹配，其他句子在本机翻译，首次加载可能需要几秒。请核对人名、数字和语气。应用不保存翻译历史，但复制的内容可能留在系统剪贴板中。

[安装与卸载](docs/INSTALL.md) · [全拼、改字和快捷键](docs/USAGE.md) · [第三方声明](THIRD_PARTY_NOTICES.md)

## 工程与构建

- `src/Decoder*.cs`、`Pinyin.cs`：Rime 与全拼词频索引。`src/Daily.txt` 按「分音拼音|中文|韩语三列|日语三列|英语三列」维护。每组为日常、朋友、正式，空字段走本机模型。`Rift.cs` 仅用于韩语的韩服队聊。普通构建直接使用随附的 `Rime/`，不用重新生成索引。
- `src/Agent.cs`、`Preferences.xaml`：翻译窗口及托盘。`Broker.cs`、`Translator.cs`：候选与翻译服务。`Tip.cpp`、`Panel.h`、`Edit.h`、`Com.cpp`：两种位宽的 Windows 输入组件。`Setup.cs` 和 `pack.py`：安装及校验。
- 构建环境：Windows x64、PowerShell 7、.NET Framework 4.8（含 Framework64 的 csc）、Python 3.10+、LLVM-MinGW UCRT 20260908（含 x86_64、i686）。
- 源码压缩包不重复打包模型和第三方二进制。`-Runtime` 指向同版免安装文件夹或同版安装包。无需执行安装程序，`pack.py` 会校验 `Runtime.sha256` 列出的全部文件。第三方许可详见 [声明](THIRD_PARTY_NOTICES.md)。

```powershell
.\Build.ps1 -Toolchain 'D:\tools\llvm-mingw-20260908-ucrt-x86_64' -Runtime 'D:\SanyuTong-1.1.0-win-x64.exe' -Python python -Tests
```

先退出同版系统输入法的托盘引擎。构建脚本创建 `out/build-*/`，运行词句、歧义、离线翻译及 64 / 32 位 TSF 宿主测试，再生成 `Release/` 下的单文件安装程序、免安装压缩包和两份文件的 SHA-256。测试宿主用独立文本存储和键盘事件测试输入服务，不更改系统注册，不等同于真实应用兼容性或安装卸载测试。生成的安装程序使用 `--verify` 仅校验内容，不会安装。`stage` 包含测试文件，不能整目录分发。免安装版仅取 `Runtime.sha256` 和 `PackageFiles.txt` 列出的文件以及 `Sanyu.exe`，保持目录层次。
