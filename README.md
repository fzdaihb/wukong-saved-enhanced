# 《黑神话：悟空》存档工具 · 单档增强版

Windows 桌面工具，可以单独备份和还原一个游戏档位，也可以一次处理多个档位。基于 [ZJHCOFI / wukong-saved v1.2](https://github.com/ZJHCOFI/wukong-saved/tree/v1.2) 独立修改，由老戴维护。

**还原时保留其他档位。** 例如，你有第 1、2、3 档，想重打第 2 档的某个首领。打开之前的备份，选第 2 档还原即可。即使备份里有多个档位，也不用手动删除文件。第 1、3 档的当前进度会保留。

[下载 v1.9](https://github.com/fzdaihb/wukong-saved-enhanced/releases/tag/v1.9) · [版本说明](RELEASE.md) · [使用手册](docs/Guide.txt) · [更新记录](CHANGELOG.md) · [版权说明](NOTICE.md)

## 下载与升级

| 文件 | 用途 |
| --- | --- |
| [WukongSingle.exe](https://github.com/fzdaihb/wukong-saved-enhanced/releases/download/v1.9/WukongSingle.exe) | Windows 单文件程序，双击运行 |
| [WukongSingle-1.9.zip](https://github.com/fzdaihb/wukong-saved-enhanced/releases/download/v1.9/WukongSingle-1.9.zip) | 含程序、完整源码、使用说明、测试记录及许可文件 |

运行需要 Windows 和 .NET Framework 4.x。程序未做数字签名，可对照 [SHA-256 校验值](SHA256SUMS.txt) 检查文件。升级时先关闭旧版工具，再运行新版。沿用增强版已有配置、备份目录和快捷键，v1.8 的备份无需转换。

## 第一次使用

1. 等游戏保存结束，先将 `b1\Saved` 文件夹完整复制到游戏目录外，留作独立备份。
2. 运行程序，点击「选择路径」，选择游戏安装目录或 `BlackMythWukong\b1\Saved`，核对当前账号。
3. 按 **Ctrl+F11**，选择一个档位或「全部档位」，填写方便搜索的名称，例如「黄风大圣战前」。
4. 还原时先退回游戏标题界面，等自动保存结束。按 **Ctrl+F12**，找到备份，核对账号、档位和时间，再确认还原。完成后在游戏里选择「载入游戏」检查进度。

还原只处理当前账号下选中的 `ArchiveSaveFile.数字.sav`。选择「全部档位」时，程序按原编号写回这份备份中包含的档位，保留其余档位、共享数据和设置。每个将被覆盖的档位都会先生成一份「还原前」副本。

## v1.9 新增批量清理

按 **Ctrl+F12**，在「备份分类」中选择「还原前（可撤销覆盖）」。

| 想做什么 | 操作 |
| --- | --- |
| 只删几份 | 勾选对应行。仅高亮、未勾选的行会保留 |
| 清理搜索结果 | 先搜索，再点「全选」。列表获得焦点时也可按 Ctrl+A |
| 清理当前账号的全部自动副本 | 清空搜索框，再点「全选」 |
| 取消选择 | 点「取消全选」，或在列表中按 Esc |

点击「批量删除…」后，核对账号、份数、大小、时间和明细，再确认永久删除。按名称或时间排序会保留勾选，修改搜索或切换分类会清空勾选。

> **永久删除不进回收站，无法撤销。** 若仍需要撤销某次覆盖，请保留相应副本。批量删除仅处理勾选的自动副本，不涉及手动备份、游戏当前存档或其他账号。

## 管理与恢复

- 在「手动备份」中可查找原版和增强版创建的备份。输入名称的一部分即可筛选，点击名称或时间表头可反向排序。
- 想撤销一次覆盖，在「还原前」中找到对应时间和档位的自动副本，保持复选框未勾选，选中该行后还原。
- 「移除」将备份移至 `SBR_SingleSlot\Removed`。移除原版备份会移动整份备份文件夹，包括其中的其他账号。找回方式见[使用手册](docs/Guide.txt)。
- 请用增强版还原增强版备份。原版工具会清空目标账号目录，混用可能导致其他档位丢失。出现云存档冲突时，先保留两份副本，再核对进度。

## 编译与验证

在带 .NET Framework 4.x C# 编译器的 Windows 命令提示符中，从仓库根目录运行以下命令。

```bat
Source\BuildAndTest.cmd
```

脚本编译 Windows Forms 程序并运行回归测试，输出位于 `Source\bin\Release\WukongSingle.exe`。也可查看 [C# 工程](Source/WuKongSavedBackupRecover.csproj) 和 [测试源码](Source/Tests/Regression.cs)。

v1.9 已在 Linux / Mono 下使用模拟存档通过 117 项回归测试。另用 v1.8 生成 200 份模拟自动备份，分两批删除并核对保留项。Windows 桌面交互、真实游戏和云同步尚未实测。详见[验证记录](docs/Verification.txt)。

## 来源与许可

原作者 **ZJHCOFI** · 增强版修改者 **老戴**（[fzdaihb@163.com](mailto:fzdaihb@163.com)）

本项目为独立维护的非官方工具，与原作者及游戏权利人没有官方发布或背书关系。沿用 [BSD 3-Clause](LICENSE)，保留原作者版权声明、许可条件与免责声明。详情见[版权与第三方权利说明](NOTICE.md)。
