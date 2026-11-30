# JipperOverlayer 项目上下文（代理每次请求都会读到，压缩不会丢失）

## 项目
ADOFAI 游戏内 overlay 模组（C#，双加载器：Unity Mod Manager + MelonLoader），
显示进度/准度/BPM/连击/判定等。仓库 2228293026/JipperOverlayer，分支 master。

## 当前任务（2026-11-13 会话确认，完成后更新此行）
- 把 overlay 数值彻底拆成 tag 模板系统（可自由拼装）：
  `Overlayer/Tags/` 新增引擎（TagAttribute / TagManager / TemplateEngine）与 3 个 GameTags 分片，
  共 119 个内置 tag（特效：ColorRange atMax 顶格金/EasedValue/MovingMan/MarginCombo/XScoreRatio/判定聚合/时间分量/峰值 BPM；导入内置渲染一键生成等价模板；含动画 tag 的模板逐帧求值）
  + 用户自定义组合 tag（CustomTagDef：设置面板可视化编辑「名称 → 模板片段」，即时注册，防环/防重名）；每个文本项一个独立模板字段（LabelConfig），空模板保持原有渲染；
  设置面板新增独立「文本模板」分区（可用 tag 一览，可点击复制）+ 「自定义文本行」分区
  （可增删的任意行，进栈 / 自由坐标两选一，~10Hz 求值）+ tag 游玩状态门控
  （BlockOnNotPlaying/Paused，非游玩/暂停时冻结上一次好值，参照 Overlayer 的 TagType）。Tr 三语已补文案。
- 状态：代码与 CHANGELOG 已写完；主工程 + UMM/Melon 双加载器 Release 零警告编译通过。
  状态（2026-11-14 晚）：效果工具面板已部署（FF2AAD24，bin/deploy-output/游戏目录三点一致）。
  修复「设置窗整块灰板」根因：DrawTemplatesSection 里孤儿 GUILayout.EndHorizontal()（一展开就抛 NRE，UMM 记一次后 ShowModSettings=-1 + ExitGUI 踢出标签页）——已删除并全文件配对审计；Main.OnGUI 加 try/catch 兜底（限频记全堆栈，不再外抛给 UMM）；MovingMan speed 改可选（默认 250）。
  修复「从菜单进关整关没进度条」：ExitOutsidePlayMode（OnUpdate 先于 Show 翻标志）不恢复 Enter 隐藏的进度条 → Show 恢复块被跳过——Exit 现按 ShowProgressBar 点回（16BC56D8）。
  修复「非游玩文本转场后永久消失」：Hide()（场景卸载/擦黑/编辑器 ResetScene）压灭画布但 _outsidePlayActive 标志不复位 → 永不重走 Enter——UpdateOutsidePlayMode 加自愈（检测被外部熄灭即补恢复）（3F7848EF）。
  修复「编辑器里非游玩行从不显示」：门控 !IsGameReady 在编辑器恒为 true（controller/conductor 齐 + isGameWorld=true）→ 改为 IsScnGame || EditorPlayMode（scnEditor.playMode，口径参照 Overlayer.Module.ADOFAI 的 IsPlaying）（BE70DC7C）。OverlayMono 画布裁决（!IsPaused）加 OutsidePlayActive 豁免（编辑器编辑界面 controller.paused=true 会每帧关画布）。
  修复「打开设置文本位置偏移」：SetupLocation 流式高度依赖游戏态条件（检查点/无失败/StartTile）+ Enter 不重排 → 非游玩模式下固定栈顶起排只排勾选行、Enter 主动 SetupLocation、Settings.OnGUI 入口清 GUI.changed 防 UMM 控件污染（CC4461A3）。deploy-to-game.ps1 已升级为改名式部署（游戏运行中可用）。效果工具面板已升级为三分页专属 UI（渐变/动画/缓动：色块+hex+色板、31 缓动选择器、渐变条预览、实时求值、一键插入；FxNum 稳定帧返回 bug 已修）（331DE2A0）。
  游戏运行中留用户实测；未 commit（等用户指示）。注意：本机安全策略开始拦截内联命令直写 Program Files，游戏目录部署一律走 deploy-to-game.ps1。脚本受版本控制的副本在 tools/deploy-to-game.ps1（deploy-output/ 里那份是运行时副本，已被 gitignore）。
  部署技巧（已验证）：游戏运行中 DLL 被锁——把旧 DLL 改名为 .prev 再放入新 DLL，不用关游戏，下次启动生效。
  状态（2026-11-18）：`dcc210b` 已推送（FpsTracker 窗口采样批次 + 2-X 门控修复），本地与 origin 齐平。
  修复「官方关卡（2-X 等）内 overlay 文本全部消失」：官方关卡不走 scnGame/scnEditor 场景（日志实证 inLevel=False IsScnGame=False editorInst=False），
  BE70DC7C 的场景名门控在关卡内误判非游玩 → 回到 IsGameReady 口径，编辑器例外保留：
  `inLevel = EditorInstance != null ? EditorPlayMode : IsGameReady`。
  新增：自定义行每行独立字体（FontIndex，-1 跟随主区域，设置面板折叠列表点选，切换走材质级重刷）；
  「隐藏标题」开关（显示→行为选项，每帧写 GCS.d_dontShowTitles，scrHUDText 原生隐藏标题，Disable 复位，参照 Overlayer.Module.ADOFAI）。
  新增：Pitch / EditorPitch / SpeedPitch 音高 tag（实际播放 pitch / 地图 pitch 设置 / 速度试炼倍率，TagHelp 三语说明）。
  修复「Tr 三语 HideTitle 错位」：曾把三语文案追加到数组末尾而枚举插在中间 → TemplateExamples~SizeHint 串位（Tr.Get 按下标取值）——文案已移回同位；
  加 Tr.SelfAudit()（Main.Enable 调用：三语长度 = 枚举数 + 哨兵键英文抽查）防再犯。
  注意：deploy-to-game.ps1 的拷贝源是 deploy-output\（旧产物缓存）不是 bin——部署前必须先把 bin 新 DLL 拷进 deploy-output（2026-11-18 差点部署旧 DLL，三点哈希校验拦下）。
  状态（2026-11-18）：`c54437c` 已推送；游戏目录已部署最新 DLL（三点哈希一致），等游戏内实测音高 tag / 字体 / 隐藏标题。
- 上一任务（分隔符逐项自定义 + coop XScore 差 2 分）已完成并推送：commit `374d30b`。

## 2026-11-21 全仓审阅后续
- 用户已授权继续处理审阅列出的六项问题；现有 JS / 动画 / CJK 未提交工作保留。
- 已写入：连击/Timing/BPM 数据生产与内置显示解耦、FPS 独立取样、普通 tag 周期刷新、判定模板底色随绑定保存、主栈文本求值后仅重排布局、ColorRange 顶格色参数位置、MaxPossibleCombo 按当前连击计算。BPM 同时调整为先发布新缓存再求模板，避免读到上一击。
- `TemplateEngineTest` 直接链接生产补丁注册、命中逻辑、采样、布局和 Combo/FPS tag；保留 Unity/游戏边界桩。当前 Release 主工程/双加载器零警告零错误；模板检查与 Harmony 脚本检查通过。游戏内画面及真实输入链仍待实测，不能把构建/桩测试视为游戏内修复完成。未 commit / push。
- 验证细目：生产模板 62 项、数据/布局 54 项通过；游戏 API 116 项检查、0 缺失。2026-11-21 15:54 已经 `tools/deploy-to-game.ps1` 部署，主 DLL 的 bin / deploy-output / 游戏三点 SHA256 均为 `B2BA5959C54679EF29591F66AE314C7882264D841F8DCF7F974899B271BDCC07`，UMM loader 三点也一致。游戏已启动，日志确认 r150 / 模组 Active / 129 tag，设置面板正常展开；仅属加载冒烟检查，六项场景仍需继续验证。游戏保持运行。
- 同日用户反馈 FPS 更新过快：实际配置 `FPSRefreshRate=1.0`，`FpsTemplate` 使用普通 `{Fps:0.00}`。已用实际 `UpdateFPS` + 模板引擎复现通用 10Hz tick 绕过专用计时器；新增 `refreshOnTick` 绑定标志，FPS 行由自身计时器刷新普通内容，动画仍逐帧。`UpdateFPS` 移至 Performance 分片以便直接链接生产代码测试；当前生产模板 65 项、数据/布局 62 项、脚本测试通过，主工程/双加载器 Release 零警告零错误。16:15 经脚本部署，主 DLL 三点 SHA256 更新为 `515042FEB916AB43240D8772BD8735E835EC04CE1AF96C402B0A64B71864EE5E`；部署前检查游戏进程已退出（代理未关闭游戏），新 DLL 待下次启动做游戏内验证。未 commit / push。
- 后续已启动部署后的游戏（PID 18964），日志确认模组 Active / 129 tag，画面确认已进入编辑器的未保存直线图。界面工具持续返回 `user input was detected in this window`，无法稳定继续播放验证；已停止界面输入并保持游戏运行。实际 FPS 间隔、隐藏内置行后的真实输入采样及多行栈画面仍未验收，不得把加载成功视为六项场景全部通过。
- 同日用户要求防回归审阅：常规检查仍全过，但独立复现发现 3 个未解决边界——伪 BPM 缓存区间内重新开启 BPM 不补画、普通 live 模板令不变 BPM 每击重建、MaxPossibleCombo 的剩余格仍计入不增长连击的转中旋；另从 HEAD 确认分组行禁用仍占位/忽略固定高度为既有问题。证据与复现位于 `.planning/2026-11-21-regression-review/`。本次仅补测试边界输入和审阅记录，未追加生产逻辑修改或部署，不得称当前版本已无问题。
- 随后用户授权继续修正上述四项：BPM 保留数值快照与待补画标志，缓存区间内恢复显示不重新探测；普通 live 模板复用既有周期刷新入口，动画仍保持逐帧/命中触发；MaxPossibleCombo 改为统计实际可增长连击的后续地板，排除 midspin，自动地板跟随 EnableAutoCombo；主栈与分组行共用 CustomTextLayout 可见性/高度规则。生产模板 65 项、数据/布局 62 项、新增审阅回归 24 项及独立复现 6 项均通过；Release 主工程/双加载器 0 警告/0 错误，Harmony 脚本通过、API 116 项/0 缺失。以上是自动化证据，Unity/游戏边界仍有桩。
- 17:53 已经仓库脚本部署本轮产物，主 DLL 的 bin / deploy-output / 游戏三点 SHA256 为 `730EFCEAF290746DE9EDAE81AB90167B8584A935BD9C847FA38DD00FFE928517`，UMM loader 三点为 `072D119B9C624FE420544FE63F4D2754F5489B4879770D2A8FC01E9873B69219`。PID 13368 曾确认实际编辑器播放、失败后 FPS 更新和判定紫色保留；该进程后续已不在运行，不得继续将它当作当前进程。
- 后续重新读取实际状态：游戏当前 PID 9536（18:54:59 启动），日志确认 Active / 129 tag，当前主 DLL 三点哈希仍与上条一致。实际编辑器播放后 FPS 行出现并有数值保持/后续更新；Settings.json 仍为 ShowFPS=true / FPSRefreshRate=1.0，模板仍用普通 `{Fps:0.00}`。连续截图支持未再按通用 10Hz 改写，但不能作为精确一秒间隔的测量。期间其他设置面板被打开，代理已停止界面输入，游戏保持运行。伪 BPM 跨格补画、隐藏内置行后的真实输入采样、分组固定高度/多行栈仍未逐项实机验收；未 commit / push。
- 再次继续时 PID 9536 仍在，面板自行切换且一次输入返回 unknown screenshotId；重新观察后未重试输入。独立增补 10 项回归（周期刷新玩家上下文/底色、停用与非游玩跳过、FPS 隐藏/重显计时），TemplateEngineTest 全部通过：生产模板现为 72、数据/布局 65、审阅回归 24。本段未改生产逻辑或重新部署，三个游戏内组合场景仍待验收。
- 后续确认为其他实机渲染正在占用游戏；已只读等待并由日志确认视频完成。PID 9536 随后退出（非代理关闭），重新启动后当前进程为 PID 30012（2026-11-21 19:18:13）。用户随后用物理 Escape 停止 Computer Use，代理立即停止输入；自动目标续跑不能当作用户恢复界面控制的许可。当前阶段为实机验收受阻，等待用户明确恢复电脑操作；三个场景未完成，不能把目标标成完成。游戏保持运行，不关闭或重启；未 commit / push。

## 2026-11-24 全量改动审阅补充
- 本轮继续审阅全部未提交源码、测试、脚本、项目配置和文档；保留工作树原有 JS / 动画 / CJK 改动，未 commit / push、未部署、未启动或操作游戏。
- 补修：EasedValue/MovingMan 按玩家隔离动画状态并在新局重置；MovingMan 首次静止为默认值；模板/特效拒绝非有限数值；自定义行 NaN/Infinity 字段和 JSON null 列表归一化；导入判定时间窗按 XPerfect 有效性惰性生成；动画图编辑器回退位置有界扫描、避免坐标上限死循环；BPM 与 Timing/HitOffset 颜色设置强制重绘；禁用/隐藏过渡复位标签门控和隐藏标题状态。
- 自动化最新结果：TemplateEngineTest 生产模板 90、数据/布局 65、审阅回归 29；独立 Repros 6/0；GameScriptPatchTest 通过；实际 DLL 嵌入式 JavaScript runtime smoke 通过（`2 + 3 = 5`）；r150 Release 主工程/UMM/Melon 0 警告 0 错误，r148 临时基线主工程 0 错误（3 条 NuGet/游戏 DLL 依赖冲突警告）、UMM/Melon loader 0 警告 0 错误；VerifyGameApi r150 116 checked / 0 missing、r148 110 checked / 0 missing；`git diff --check` 仅 LF/CRLF 提示。仍待用户恢复电脑操作完成三个真实游戏组合场景；构建/桩测试不能替代实机验收。

## 2026-11-25 引用审阅后继续复核
- 用户引用“审查项目全部改动”会话后，继续核对当前全部改动及后续审阅记录；本轮未改生产逻辑、未 commit / push、未部署、未启动或操作游戏。
- 新增未解决 P2：动画图 `TagChange` 监听组合 tag（如 `MyCombo = {Combo}`）时，暂停会从数值字符串变成原始占位符，恢复再变回数值，数据不变也触发两次动画。原因是 `EvaluateTrigger` 只检查内置 tag 门控，组合展开的直接求值没有持续的冻结上下文。
- 独立生产源码复现位于 `.planning/2026-11-21-regression-review/AnimationRepros/`，最初 2 passed / 2 failed，目标续跑后扩展为 3 passed / 3 failed：内置 tag 暂停、组合 tag 真实数值变化、普通文本表面的组合 Pulse 对照通过；组合 tag 暂停/恢复误触发，以及动画直接读取组合 Pulse 时状态每次重建导致漏触发。归入同一 P2。保留现有 TMP/时钟边界桩，需要真实画面实测，不得称新问题已修复。
- 本轮常规检查：生产模板 90、数据/布局 65、审阅回归 30，既有独立 Repros 6/0、GameScriptPatchTest 通过；r150 主工程/UMM/Melon Release 0 警告/0 错误、API 116 checked / 0 missing，diff 检查只有换行提示。三个既有真实游戏组合场景仍待用户恢复电脑操作。
- 本次“检查全部改动”的审阅交付已完成：最终清单 65 个改动文件（56 个 C#，排除 .planning），源码/设置/测试/文档/项目/CI 均已归入 `.planning/2026-11-21-regression-review/review-coverage.md`。主 DLL 的六个脚本依赖与九份许可证/声明资源已核对，CI 两种包均携带主 DLL。保留上述未解决 P2；该完成状态只表示审阅交付完成，既有修复任务与真实游戏验收仍未完成。未改生产逻辑、未 commit / push、未部署或操作游戏。

## 2026-11-25 再次全量独立复核
- 再次收到“检查全部改动”后，覆盖当前 65 个改动文件（56 C#，排除 .planning），未修改生产逻辑。确认新增 P2 两项：组合 tag 展开为字符串，`TemplateNodes.Number` 拒绝数值字符串，导致 `If` / `Pulse` 数值条件原文保留；JS 原生 `Array.join` 在宿主回查前构造完整结果，安全小复现拒绝前仍分配约 8.44MB，超过 1MiB 预算（失败后每玩家 1 秒重试，不是10Hz）。另有 P3：r148 无 XPerfect 时导入时间窗多出空行，属于静态字符串链结论，需用户实测布局。
- 既有组合 tag 动画上下文 P2 仍复现（3 通过 / 3 失败）；新数值条件复现 3 通过 / 2 失败，内存预算复现退出 1。证据和可复跑脚本为 `.planning/2026-11-21-regression-review/review-2026-11-25-repeat.md` / `ReviewRepros.ps1`。未执行大规模分配或 OOM 测试，不声称实机已卡顿/崩溃。
- 常规验证重跑通过：生产模板 90、数据/布局 65、审阅回归 30、独立 Repros 6、GameScriptPatchTest、API r150 116 checked / 0 missing；主工程/UMM/Melon Release 0 警告 / 0 错误，diff 检查仅原有换行提示。当前共 3 项 P2（含既有）与 1 项 P3 未解决；本次审阅交付完成，真实游戏三项组合验收仍待用户恢复电脑操作。未 commit / push、未部署、未启动或操作游戏。

## 2026-11-25 JS tag 原生扩张专项续修
- 接续用户明确请求“修复自定义 JS tag 的扩张型原生操作在分配前缺少内存限制的问题，并补充回归测试”，只处理这项实现与验证，保留此前未提交工作。
- 现有原生防护之外补上：延迟字符串物化、JSON 首次/逐项属性枚举与数量相关快照预留、String.match/search/matchAll 隐式构造预检；共享真实原生构造器在私有闭包中保留。显式构造也先预留编译空间。
- 独立复审指出 RegExp(r) 复制导致身份/lastIndex 丢失、Symbol.match getter 被跳过，以及 JSON 断言可假绿。已取得构造差分先红后绿证据；保留原生既有正则内部槽及 getter/转换次序。JSON 改为逐次消费预留，分别删除三处保护的隔离副本均被测试捕获（3/3），未对生产文件应用反向变更。
- 最新源码验证：原生顺序3、隐式构造/捕获4、正则分派/构造原生差分45、JSON枚举2、兼容检查51；生产模板142、数据/布局65、既有回归30及动画/CJK检查全过。最新 Release 主工程/UMM/Melon 0警告/0错误；补丁套件通过，导入10/0，API r150 116/0，diff检查仅原有换行提示。
- 新增 tools/TemplateEngineTest/VerifyBuiltScriptRuntime.ps1，直接加载实际 net481 主DLL/嵌入依赖，Windows CI已接入。最新 .NET10 PowerShell 实测：12扩张拒绝、1首次增长拒绝、9正常对照全过；join 180056B，最大456792B，均低于1048576B。主DLL SHA256为824771C744B44BBC1408B5731D683B4D04F7EFE0EF0E4C976318145EFD14E1DB（非游戏部署哈希）。
- README明确正则仍为保守子集（pattern128/input127/1capture/2quantifiers等）；不是所有JS操作的OS级硬内存隔离。具体证据见 .planning/2026-11-21-regression-review/fix-2026-11-25.md 和 NativeBudgetMutants/。
- 当前专项实现、自动化与独立定点复核已完成：此前 RegExp 身份/lastIndex、Symbol.match getter 两项构造问题及 JSON 测试缺口，本轮未再复现；45项差分与预留检查通过，复核另做5条小输入与原生Jint一致，未发现新的具体普通语义遗漏。复核未独立重跑扩张或mutation用例，不是所有原生操作/硬内存隔离认证。Unity/Mono与三个既有真实游戏组合场景未验收。未commit/push，未部署，未启动或操作游戏。

## 事实锚点（2026-09-18 核实）
- `CHANGELOG.md` 共 324 行，顶部为 `## Unreleased`。以实际 read 结果为准。

## 行为规则
1. **文件为准**：行号/内容对不上时相信工具读取结果，不要判定为"乱码"后反复重读。
2. 会话被压缩或换模型后：先重读本文件定位任务再继续；不要重新验证已确认的事实（如已 push 的提交）。
3. **用中文回复用户**（用户是中文使用者，即使上下文多为英文）。

## 硬性规则（违反过，2026-09-19 追加）
1. **禁止未经用户明确指示就 commit / push**。尝试性修复尤其不允许——一次失败就意味着历史里多一个垃圾提交。
2. **修复必须先验证再宣布成功**：先完整追踪调用链（谁调用、条件、默认值、配置读写），说得出"为什么这次会生效"才动手；无法运行游戏验证时，明确说"静态分析结论，需要用户实测"，不许说"已修复"。
3. **同一问题第二次失败必须换方法**：重新通读完整代码路径，禁止在同一个函数里再猜一个条件继续试。
4. 构建（Build）通过 ≠ 修复完成。
5. **为验证启动游戏后必须保持游戏运行**（2026-11-14 用户明确指出）：读日志确认加载成功后禁止 Stop-Process，游戏留给用户实测；只有用户要求关闭时才关。
