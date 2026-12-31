# Shiny Pilot · 第三至第七世代源码

## 历史版本

点击版本号查看当时的完整代码目录，或下载对应版本的源码 ZIP。每个公开版本都有独立的发布页和校验文件。

| 版本 | 发布日期 | 主要内容 | 发布说明 | 源码下载 |
| --- | --- | --- | --- | --- |
| [v1.0.15.5](https://github.com/ssc12386/ShinyPilot/tree/v1.0.15.5) 测试版 | 2026-12-31 | 原生 Azahar 窗口、统一设置、闪光记录、七代自动刷号 | [查看说明](https://github.com/ssc12386/ShinyPilot/releases/tag/v1.0.15.5) | [ZIP](https://github.com/ssc12386/ShinyPilot/releases/download/v1.0.15.5/ShinyPilot-1.0.15.5-source.zip) · [校验文件](https://github.com/ssc12386/ShinyPilot/releases/download/v1.0.15.5/ShinyPilot-1.0.15.5-source.zip.sha256) |
| [v1.0.14.36](https://github.com/ssc12386/ShinyPilot/tree/v1.0.14.36)  | 2026-12-30 | 三至七代整合工具首次公开的源码快照 | [查看说明](https://github.com/ssc12386/ShinyPilot/releases/tag/v1.0.14.36) | [ZIP](https://github.com/ssc12386/ShinyPilot/releases/download/v1.0.14.36/ShinyPilot-1.0.14.36-source.zip) · [校验文件](https://github.com/ssc12386/ShinyPilot/releases/download/v1.0.14.36/ShinyPilot-1.0.14.36-source.zip.sha256) |

[全部发布版本](https://github.com/ssc12386/ShinyPilot/releases) · [查看两个版本的代码差异](https://github.com/ssc12386/ShinyPilot/compare/v1.0.14.36...v1.0.15.5) · [1.0.15.5 实测结果与已知问题](https://github.com/ssc12386/ShinyPilot/blob/v1.0.15.5/CHANGELOG.md)

以上源码面向 Windows x64，不含游戏 ROM、玩家存档、模拟器程序或免安装成品。

## 从 1.0.14.36 升级，有哪些新功能？

| 功能 | 变化 |
| --- | --- |
| 六、七代模拟器 | 接入 Azahar 原生独立窗口，可选择自动、OpenGL 或 Vulkan，并记住窗口位置与大小。 |
| 跨世代操作 | 集中设置低占用、标准、高性能三档，增加手动与自动倍速、声音、快捷键及资源监控设置。调整筛选弹窗和常用按钮布局。 |
| 闪光记录 | 增加命中记录、截图和备份管理。已接入的正式命中备份按游戏保留最近 50 份。 |
| 一键捕捉 | 增加投球前回档和切换出手时机的处理。四、五代会检查可用球种，在判定重复时停手，避免一直重投。 |
| 四、五代 | 通过「聒噪鸟」勾选推进方式，可调节下次启动的模拟器日期和时间。修正美版愤怒之湖特殊处理及七宝博物馆化石领取说明。 |
| 七代刷号 | 究极日月增加主角形象和自动开局刷号。固定表 ID 或里 ID 后，可按 TSV 反算另一项的 16 组候选。 |
| 七代野生与定点 | 增加 F8 试遇、测量推进速度、回到原读点和自动生成预测表。毒贝比可自动推进至领取确认框。 |
| 原版太阳、月亮 | 支持启动游戏和查看存档，暂未开放自动化刷闪。 |

**使用前请留意**　七代走草刷指定个体、御三家自动推进和四代红色暴鲤龙部分远目标，仍有实测失败的案例。七代首次自动保存、扩展钓点、领蛋及孵化仍待验证。请保留原始存档，刷号后亲自确认游戏内保存结果。

## 代码位置

- `src/Host` 包含主程序、ROM 登记、统一工作台和各代入口。
- `src/Gen3` 至 `src/Gen7` 包含各代逻辑、脚本及配套文本。七代组件在成品中嵌入主程序。
- `shared` 包含设置、闪光记录、筛选和原生模拟器通信代码。
- `azahar` 仅包括本项目修改的 Azahar 文件、构建辅助脚本及随附许可。完整上游项目见 [Azahar](https://github.com/azahar-emu/azahar)。

## 核对源码

在装有 .NET Framework 4.x 和 PowerShell 的 Windows x64 电脑上，将源码解压到可写目录，在根目录执行以下命令。

```powershell
.\Check-Source.ps1
```

脚本会校验 `SHA256SUMS`，再使用各模块的 `sources.rsp` 分别编译三至七代和主程序，输出写入临时目录。此检查不启动游戏，不验证 Python、Lua、原生模拟器或实际命中。

## 构建范围和许可

完整打包还依赖原生模拟器构建树、运行时、组件索引、图标、图册及其他外部资源。各目录的 `external-resources.txt` 列出编译检查时省略的资源名。构建脚本保留供有相应依赖的开发者参考，默认在仓库的 `external` 下查找依赖，也可设置 `SHINYPILOT_EXTERNAL`。仅下载此仓库无法直接生成完整免安装版。

公开版已将开发机路径改为相对路径，移除打包脚本中清理本机测试目录的步骤，并同步本次构建生成的组件摘要和编译清单。

[三代许可](src/Gen3/content/LICENSE) 和 [Azahar 随附许可](azahar/LICENSE.txt) 各自适用于相应组件。其他第三方声明随相关文件保留。仓库未为整套项目另行指定统一许可。
