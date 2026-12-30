# 策划表参数与逻辑对接方案调研

调研日期：2026-12-29。按本轮要求重新评估并替换上一版：**不比较策划值与资产值，不把数值相同视为完成，也不把调参数列为逻辑缺口。** 检查对象是字段含义、字段之间的关系、规则执行方式，以及现有代码应如何承接。

本报告属于调研记录，维护要求仍见 [系统边界](../standards/system-boundaries.md) 和 [资产维护标准](../standards/asset-maintenance.md)。本次没有实施代码或资产修改。

## 一、重新判断后的首批三张表

**按现有参数与逻辑的承接程度，首批顺序调整为：职业表 → 燃烧穿深表 → 医疗选择表。** 原来的医疗物品表移入后续规则修正批次，同时处理它对医疗选择的影响。

| 顺序 | 表 | 参数与逻辑承接现状 | 推荐调整性质 | 验收边界 |
| --- | --- | --- | --- | --- |
| 1 | **职业 ClassRule** | 工作台已按表显示职业、筛选装备、限制预设位；保存时按职业限制校验 | 完成已有读表流程，消除关联配置仍被写死的地方；提供明确的预设选用结果 | 先在局外临时工作台验收。应用到真实角色是后续接入项，不能冒充已经完成 |
| 2 | **燃烧穿深 BurnPenetration** | 已有按燃烧强度分档、按穿深结算和跨档计算；区间参数尚未成为输入 | 保留算法职责，将区间和穿深变为同一份配置 | 验收现有 Health 计算，不依赖整套异常系统全部重做 |
| 3 | **医疗选择 MedicalPriority** | 已有状态判断、类别比较、库存查找和快捷栏更新；分支与顺序仍固定在程序中 | 保留选择过程，接入判断类型、物品序列与缺货处理 | 验收真实选择结果；物品是否可用仍由其效果规则决定 |

这个顺序表示当前工作对表的参数与规则的承接程度，不表示开发量、玩法重要性或正式对局的完成比例。职业表排第一，是因为其配置流程已经读表并执行校验；它并不因此成为已完成的局内出战系统。若只比较需要修改的代码范围，燃烧穿深反而更小。

沿用你允许的交付边界：局外系统可以先用临时演示场景验收，不要求先接总线。因此，不能仅因职业工作台尚未安装到正式对局就排除它。医疗物品暂不进入前三，原因是它存在**效果时长取错来源、重复获得规则冲突、即时与持续治疗混在一起**等逻辑问题，与当前填了什么数值无关。

### 判定方法

| 问题 | 认定标准 |
| --- | --- |
| 程序能不能表示这个参数？ | 检查含义、单位、可选与必填关系，不能只找同名字段 |
| 参数是否进入实际处理？ | 显示、保存、校验、效果执行分别追到使用处；有导出记录不算已执行 |
| 规则是否相同？ | 检查触发、查找顺序、叠加或刷新、取消、结束、失败处理 |
| 调整应落在哪里？ | 含义相同则接字段；含义不同则改规则；缺少业务则补业务 |
| 是否需要改策划表？ | 先使用已有字段；确实无法表达或类型编码含义不明时，指出应补什么 |

“不考虑值”不等于忽略字段类型、时间单位、空字段含义和关联关系；这些是正确承接参数的条件。

## 二、全部表的调整判断

以下覆盖当前六个工作簿的全部工作表，包含新增 Operations 的现状，不直接沿用早期报告中“尚无系统”的结论。此处按工作簿列出，**只有上一节三张表作优先顺序排名**。答题保留范围记录，不纳入实施建议。

### 对局与任务

| 表 | 参数和逻辑判断 | 对接调整方案 |
| --- | --- | --- |
| MatchRule 对局规则 | 人数、时长、补员、预算和计分关联已有规则承接；免费配给已由新配给逻辑读取，充电尚无完整消费者 | 保留 MatchFlow 管对局阶段，配给管免费物资；补充充电执行和一致的配置来源，不把所有字段塞进计时器 |
| RingPlan 缩圈计划 | 顺序、时刻、首领开放已有表示；实际圈域改变和首领出现仍需场景处理 | 保留时间调度，接地图与首领动作；检查等间隔、开放次数等校验是否来自策划规则，而非当前填法 |
| ScoreEvent 得分事件 | 固定事件计分与去重有基础；事件身份仍有固定映射，任务奖励不属于固定 points | 明确事件身份对应；任务分值来自任务结果，不能将缺省 points 当作固定奖励；接真实击杀、占点等事实 |
| Contract 任务 | 新增生命周期、队伍归属和领取等规则；部分行为按任务编号分派，未由 finishType/conflictType/difficultyType 决定 | 让完成方式、争夺方式和难度类型真正控制行为，再接地图目标和事实来源；保存字段不等于执行字段 |

证据：[MatchRules](../../Assets/Code/MatchFlow/Runtime/MatchRules.cs)、[MatchSession](../../Assets/Code/MatchFlow/Runtime/MatchSession.cs)、[ScoreLedger](../../Assets/Code/MatchFlow/Runtime/ScoreLedger.cs)、[ContractBoard](../../Assets/Code/Operations/Runtime/ContractBoard.cs)、[ReinforcementSupplies](../../Assets/Code/Operations/Runtime/ReinforcementSupplies.cs)。对应原文见 [策划案目录](../策划案) 的对局流程、战场首领、局内任务及补员文档。

### 角色与成长

| 表 | 参数和逻辑判断 | 对接调整方案 |
| --- | --- | --- |
| CharacterBase 角色基础属性 | 生命、恢复和延缓伤害有对应含义；压力是另一种累计算法；背包、选择范围及装置限制分属不同系统 | 按职责拆给现有系统。压力累计、准确度与移动影响要改规则，不能把稳定系数直接当压力值；共用背包需迁移现有库存消费者 |
| ClassRule 职业 | 职业展示、装备限制、预设容量及保存校验已读表；局外编辑与局内应用边界尚需补完整 | 首批：完成独立工作台及明确的选用结果；生成角色时再应用生命、护甲与装备 |
| ProgressSlot 成长栏位 | MatchProgress 已读起始阶段与阶段序列；工作台仍有固定阶段数组和页签 | 阶段结构统一从 stageIds 生成；局内进度不能混进局外预设；接实际装备更新 |
| GrowthStage 成长阶段 | 点数预算、启用模组数、升级成本已有读取；阶段 kind 的处理仍依赖固定栏位分支 | 明确阶段类别与栏位关系，拒绝不支持的组合；将升级结果应用到装备，覆盖降容、死亡保留与对局结束清除 |

证据：[LoadoutPreset / PresetBook / MatchProgress](../../Assets/Code/Operations/Runtime/LoadoutPreset.cs)、[PresetWorkshop](../../Assets/Code/Operations/Unity/PresetWorkshop.cs)、[CombatMath](../../Assets/Code/Combat/Runtime/CombatMath.cs)、[HealthSettings](../../Assets/Code/Health/Runtime/HealthSettings.cs)。

### 武器与技能

| 表 | 参数和逻辑判断 | 对接调整方案 |
| --- | --- | --- |
| Firearm 常规武器 | 伤害、穿深、弹匣、射速等有对应参数；accuracy/bloom/recovery 与现有角度散布含义不同；ammoId 涉及共享库存 | 可对应项做明确转换。按当前策划执行则调整命中与恢复算法；若保留现有散布模型，需另形成策划修订，不能在导入时近似换算后宣称一致 |
| Attachment 武器配件 | 局外枪种、位置、点数与互斥校验已有；实际倍率继承武器模型冲突 | 复用预设校验；实际装枪使用一致的位置与互斥规则，属性修正跟随 Firearm 的模型决定 |
| HeavyWeapon 重武器 | 有对应资源及飞行方式；standard/enhanced 是名称，不能独自表达两种装备的行为和资产 | 建立普通/强化型资产对应；补切换、保留弹种与余弹；弩的发射时判定与现有飞行投射物需要规则调整 |
| HeavyRound 重武器弹种 | 预设已限制所属武器；实际效果仍来自独立投射物资产 | 按 heavyId/projectileId/statusId/applyId 组合发射与效果；空关联按用途处理；缺少的直接伤害等效果参数应明确权威来源 |
| SkillBody 技能本体 | 部署、跟随、收回有基础；耐久可选性、左右操作、投掷部署、加速度及延迟等不能由旧定义完整表达 | 分开本体、部署和模组效果；补模式转换与移动规则；装置耐久保留一个真实所有者 |
| SkillModule 技能模组 | 新增装配限制和计费调度；未完成实际目标选择、异常、治疗、增益与拦截 | 在计费入口后接实际效果；借用医疗效果不等于消耗背包物品；持续效果应能按来源停止和移除 |

证据：[武器散布](../../Assets/Code/WeaponGameplay/WeaponSpreadMath.cs)、[后坐处理](../../Assets/Code/WeaponGameplay/WeaponRecoilMath.cs)、[配件处理](../../Assets/Code/WeaponGameplay/WeaponAttachmentResolver.cs)、[技能角色处理](../../Assets/Code/Skills/Characters/SkillActor.cs)、[模组计费](../../Assets/Code/Operations/Runtime/ModuleBilling.cs)。

### 命中与效果

| 表 | 参数和逻辑判断 | 对接调整方案 |
| --- | --- | --- |
| HitZone 受击区域 | 角色分区已有；owner/priority 未成为统一选择规则，装置借用角色分区 | 分开角色与装置区域，按优先级判定；与 Firearm 命中规则一起调整，不能只更新半径字段 |
| Projectile 投射规则 | 引信、碰撞、制导有基础；落地部署、法向/切向分别反弹、速度含义不等价 | 明确 eventType 的业务动作；拆分反弹处理；实际飞行、预览和部署使用同一规则，不直接强转两侧枚举 |
| StatusEffect 异常效果 | 角色异常存在；上限、目标类型、可净化和免疫按类型固定；装置 EMP 未与正式技能装置完全统一 | 将异常规则传给现有状态所有者；分别处理目标、衰减、倍率和免疫；装置接口接现有耐久，不另建血量 |
| StatusApply 异常施加 | 有命中和区域入口，但一次、按时间、按破片的计量未统一服从 event | 分开触发种类与增加量；区分初次触发和持续累计，防止进入区域时重复计量 |
| BurnPenetration 燃烧穿深 | 分档、跨档与伤害处理都有，区间由固定公式隐含表达 | 首批：lower/upper/pen 作为配置输入，共用于档位查找及跨档计算 |

证据：[StatusState](../../Assets/Code/Health/Runtime/StatusState.cs)、[DamageableTarget](../../Assets/Code/Combat/Runtime/DamageableTarget.cs)、[投射物实例](../../Assets/Code/Projectiles/Runtime/ProjectileInstance.cs)、[投射物效果](../../Assets/Code/Projectiles/Combat/ProjectileEffectWorld.cs)、[技能装置](../../Assets/Code/Skills/Characters/SkillActor.cs)。

### 物资与配给

| 表 | 参数和逻辑判断 | 对接调整方案 |
| --- | --- | --- |
| Resource 物资规格 | 新 ResourceBag 支持占格、堆叠、容量和精度；现有武器、消耗品与技能仍各自维护资源 | 迁移消费者到统一库存；分开具体物品身份和资源规格，不能把同规格的不同道具合并 |
| SupplyOffer 配给商品 | 新逻辑已有比例/定量购买、物品定价回退、退款与截止；真实发放尚未完成 | 保留购买账目；接补员界面、真实入包及落地交付；区分“取物品价格”和“免费” |
| Throwable 投掷物 | 取出、投出扣除及实际效果已有；group/priority、提示及跨表关联未成为统一输入 | 显式排序并接提示；组合资源规格、投射规则和异常施加，避免旧 Profile 掩盖表中关联 |
| MedicalItem 医疗物品 | 各类效果已有；来源分散，取得、重复获得及持续生效规则有冲突 | 后续修规则：明确实际参数使用处，拆开即时与持续治疗，修增益刷新、免疫来源与效果复用 |
| MedicalPriority 医疗选择 | 选择过程已有，表内条件、序列及缺货处理没有完整控制过程 | 首批：将可配置部分接表，保留状态、库存及可用性判断 |
| AirSupport 空中支援 | 有阶段许可和付费库存扣除规则；发射、补给、诱饵依靠外部动作，尚无完整世界执行 | actionType 接真实动作、目标检查及成功后的扣除；回调返回成功不能代替支援真实发生 |

证据：[ResourceBag](../../Assets/Code/Operations/Runtime/ResourceBag.cs)、[ReinforcementSupplies](../../Assets/Code/Operations/Runtime/ReinforcementSupplies.cs)、[ConsumableSelection](../../Assets/Code/Consumables/Runtime/ConsumableSelection.cs)、[MedicalEffects](../../Assets/Code/Consumables/Characters/MedicalEffects.cs)。

### 互动与提示

| 表 | 参数和逻辑判断 | 对接调整方案 |
| --- | --- | --- |
| Interaction 互动类型 | 新逻辑有读条、直接受伤打断、完成时重查；modeId/retain 未完整驱动行为 | 明确互动方式，接真实距离、遮挡与完成动作；已完成答题段的保留随答题系统处理，普通读条不能代替答题 |
| QuizFlow 答题流程 | 当前明确返回 QuizRequired，未执行答题 | 保留未完成状态，遵守此前答题系统不在实施范围内的要求 |
| HudFeedback 状态反馈 | 编号到文字易于承接，但业务分支并非全部接好 | 首批顺带接已有反馈事件；未实现业务的提示只能算文案就绪，不能算对应规则完成 |

证据：[WorldInteraction](../../Assets/Code/Operations/Runtime/WorldInteraction.cs)、[现有医疗提示](../../Assets/Code/Consumables/Samples/ConsumablePlayerInput.cs)、[业务系统实施边界](operations-implementation-status.md)。

## 三、第一优先：职业表 ClassRule

来源：[角色与成长工作簿](../数据表/02_角色与成长_数据表.xlsx)、[《职业与出战预设》](../策划案/09_职业与出战预设_策划案.docx)。归属：局外编辑与保存；开局前、局内补员选用；实际角色应用属于局内生成流程。

### 双方现存内容

策划“职业限制”明确写道：

> 选择职业，显示职业说明及可选的武器和技能。
>
> 主武器及技能按各自的配置顺序排列。

“保存预设”要求：

> 主武器、副武器、重武器及技能符合职业限制。
>
> 各模组位已填满，所选模组均属于当前技能且互不重复。
>
> 各阶段的配件符合枪种、安装位置及互斥限制，点数不超过该阶段上限。

现有 [LoadoutPreset.cs](../../Assets/Code/Operations/Runtime/LoadoutPreset.cs) 的 `Validate` 已读取职业行，检查武器、弹种所属重武器、技能、模组及各阶段配件。`PresetBook.Save` 先校验，再检查预设位，最后保存副本。

[PresetWorkshop.cs](../../Assets/Code/Operations/Unity/PresetWorkshop.cs) 从 `PlanningCatalog.Create()` 取得数据，职业按钮、主武器选项、技能选项和预设位来自表；不是仅显示硬编码选项的空界面。[PresetCodec.cs](../../Assets/Code/Operations/Runtime/PresetCodec.cs) 保存表中身份与各阶段配置，读取后重新校验。

### 全部参数的承接与调整

| 字段 | 现有承接 | 调整判断 |
| --- | --- | --- |
| sn | ClassId、职业页签及分职业保存 | 保留稳定身份；默认职业不依赖写死编号，应取有效配置或上次选择 |
| name、role | 显示名称与分工 | 沿用已有读表，无需重做 |
| baseId | 保存校验经它读取 CharacterBase 的模组容量 | 默认预设、更换技能也应使用同一关联；真实角色生成时再将所需基础规则交给对应系统 |
| armorMax、armorGrade | 工作台显示；实际角色有 MaximumArmor/ArmorGrade 承接位置 | 保留展示；生成或补员时应用到现有生命配置，不能在编辑时改存活角色 |
| primaryIds | 界面按列表顺序显示，保存校验白名单 | 保留；加载旧选择后仍应校验，不合法时明确提示 |
| secondaryId | 显示副武器并验证对应关系 | 保留；切职业后不能沿用前职业副武器 |
| heavyId | 筛选 HeavyRound，验证弹种所属武器 | 保留；普通/强化型的实际应用交给重武器和成长系统 |
| skillIds | 按表顺序显示，保存校验归属 | 保留；更换技能后重建并校验模组选择 |
| presetCap | 界面、加载保存及 Save 越界检查 | 保留；容量变化后明确处理不可用旧预设，不让界面与保存规则各用一套数量 |

### 具体调整方案

**保留已有配置、校验与保存流程，不重建预设系统。** 主要修改默认内容的组装，以及向后续系统交付选择结果的部分。

默认预设、更换主武器后的配件数组、阶段页签和默认模组数，在工作台及预设类中仍有固定长度；保存校验却已从 `stageIds`、`baseId` 对应的 `moduleCap` 读取要求。应统一由这些关联参数生成结构。**问题不是固定长度此刻是否正确，而是界面创建的内容与保存校验可能采用不同规则。**

形成明确的“选用预设结果”：职业身份、关联基础配置、护甲配置、装备及模组选择；不保存生命、库存和局内成长。临时场景可展示结果并验证限制，正式接入时再由角色生成流程应用。[DamageableTarget](../../Assets/Code/Combat/Runtime/DamageableTarget.cs) 的生命状态从 HealthConfiguration 初始化或重置，不能只改显示就宣称当前生命已改变。

最后，区分编辑与选用。策划原文：

> 角色存活期间不能更换职业、武器及技能。
>
> 对局内只能查看及选用预设。

独立工作台保持局外编辑；未来局内入口只取得保存结果，根据阶段与角色状态决定能否选用。不能直接把编辑界面当成补员界面，而遗漏这条限制。

**策划表是否要改：目前不需要加字段。** 已有关联表达了职业限制、阶段结构与模组容量，程序应先消除固定假设。非法旧存档如何展示属于界面处理建议，不是本报告新增的策划规则。

### 不依赖具体值的验收

| 检查情形 | 应满足的规则 |
| --- | --- |
| 改变职业的主武器或技能列表顺序 | 界面跟随顺序，保存按同一名单校验 |
| 放入不属于该职业的武器、弹种或技能 | 拒绝保存，指出需要修改的位置 |
| 改变关联阶段结构或模组容量 | 默认内容、编辑界面和保存校验一致，不能创建永远无法保存的预设 |
| 保存、切职业、重新打开工作台 | 各职业和预设位独立，保存结果不被编辑中的对象反向修改 |
| 存在冲突配件或重复模组 | 拒绝保存，证明不是只验证字段存在 |
| 在临时场景选用预设 | 能检查选用结果，明确未改动现有局内角色 |

临时场景入口：[PresetWorkshopScene.cs](../../Assets/Code/Operations/Editor/PresetWorkshopScene.cs)，菜单 `Tools > KOCP > Loadouts > Open Temporary Preset Workshop`。现有 [OperationsTests.cs](../../Assets/Code/Operations/Tests/Editor/OperationsTests.cs) 有保存读取、错误配置和职业预设校验测试；本轮未重新执行或做视觉验收。

## 四、第二优先：燃烧穿深表 BurnPenetration

来源：[命中与效果工作簿](../数据表/04_命中与效果_数据表.xlsx)、[《压力与异常状态》](../策划案/08_压力与异常状态_策划案.docx)。归属：局内燃烧伤害。

### 双方现存内容

策划原文：

> 穿深按当前燃烧值分档。各档等宽，当前燃烧值除以每档宽度，向上取整。
>
> 每档不含下限，包含上限，pen 为该档穿深。
>
> 角色按穿深和护甲防护等级分摊伤害。技能装置直接扣除耐久。

[StatusState.cs](../../Assets/Code/Health/Runtime/StatusState.cs) 已分别处理“当前属于哪档”和“本次推进何时跨过下一条边界”；[HealthState.cs](../../Assets/Code/Health/Runtime/HealthState.cs) 用算出的穿深执行燃烧伤害。规则骨架符合这些职责，差距是区间由固定公式给出，没有承接表的区间定义。

### 全部参数的承接与调整

| 字段 | 所需含义 | 现有状态与方案 |
| --- | --- | --- |
| sn | 记录身份 | 用于关联和报错，不当作穿深 |
| lower | 不包含的下界 | 作为档位范围及衰减跨档的边界输入 |
| upper | 包含的上界 | 用于档位查找及完整区间检查，不能忽略它继续按固定档宽推算 |
| pen | 本档穿深 | 找到档位后读取，再交给原有伤害分摊 |

### 具体调整方案

在配置装配处将表转换为 Health 可用的区间列表，校验后交给现有计算。Health 继续保持不依赖 Unity、场景或表格读取工具，不在每次伤害时查询通用数据目录。

档位查找和 `LimitStep` 跨档计算必须用同一份区间。只改当前穿深计算，却保留旧跨档公式，会在燃烧衰减时使用错误的计算边界。保留“异常由状态系统维护、伤害回到 HealthState 处理”的结构。

校验覆盖连续区间、无重叠、边界方向、策划要求的等宽，以及对燃烧上限的覆盖。穿深合法范围服从伤害系统；**字段可以填写，不代表可以使用违反策划规则的任意组合。** 不为“通用读表”顺便放开非等宽等未经要求的玩法。

**策划表是否要改：不需要。** 区间与穿深已足以表达本表职责。上限、衰减、基础伤害属于 StatusEffect，角色与装置区别属于伤害规则，本表不重复增加这些参数。

验收应证明：下界排除、上界包含；无燃烧时不产生该伤害；跨档结算正确；同一段时间拆成不同长度推进，结果一致；合法测试配置控制相应档位，非法区间被拒绝。现有 [HealthStateTests.cs](../../Assets/Code/Health/Tests/Editor/HealthStateTests.cs) 可复用分档与推进一致性测试，但应覆盖配置输入，而非只检验固定公式。

## 五、第三优先：医疗选择表 MedicalPriority

来源：[物资与配给工作簿](../数据表/05_物资与配给_数据表.xlsx)、[《消耗品》](../策划案/12_消耗品_策划案.docx)。归属：局内医疗快捷键和快捷栏。

### 双方现存内容

策划原文：

> 玩家流血或中毒，背包内有净化针剂时，取出净化针剂。
>
> 计算时不扣除待扣伤害，不计入额外镀层。
>
> 两项均有损失且比例相等时，先查找回复生命的物品。
>
> 按填写顺序查找，取出第一件可用物品。

[ConsumableSelection.cs](../../Assets/Code/Consumables/Runtime/ConsumableSelection.cs) 已有上述状态判断与比例比较，其注释明确当前排序来源：

> Catalog order is the explicit, stable tie/fallback order.

即查找顺序来自资产清单，而非医疗选择表。问题不在于两侧顺序此刻是否相同，而在于**表是否真正控制选择**。

### 全部参数的承接与调整

| 字段 | 所需含义 | 现有状态与方案 |
| --- | --- | --- |
| sn | 选择规则身份 | 保留稳定标识，不等同于类别或数组位置 |
| branch | 什么情况使用本条规则 | 当前条件写在 Medical 方法；增加明确的判断类型对应，保留状态判断 |
| itemIds | 本类物品查找顺序，关联 MedicalItem | 按物品身份找到原有资产，再依序检查库存与可用性，不依赖清单排列 |
| nextType | 本类无可用物品时怎样继续 | 当前固定尝试另一类；应明确解释缺货处理、转查与停止条件 |

### 具体调整方案

保留“先看异常，再比较损失比例”的过程。选定类别后用本条 `itemIds` 查找；没有可用物品时按 `nextType` 继续，并遵守“只查有损失类别、每类一次”。显式记录本轮已查类别，防止配置引起循环。

选择只返回候选物品，不扣库存、不执行治疗。实际使用仍由 [ConsumableController.cs](../../Assets/Code/Consumables/Characters/ConsumableController.cs) 在完成时检查并扣除，不能把按下快捷键与使用成功混成一个动作。

保留 `CanUse` 的统一判断入口，界面与按键使用同一判断。但其内容也要符合医疗效果规则：肾上腺素目前受额外冷却限制，策划要求重复获得刷新；不能在选择器绕过冷却、效果执行又拒绝使用，应一起调整两处规则。

[ConsumablePlayerInput.cs](../../Assets/Code/Consumables/Samples/ConsumablePlayerInput.cs) 已重新计算快捷栏并优先保留取出物品，继续保留此行为。无候选结果交给提示入口；是否保留灰色图标属于显示约定，不应改变选择结果。

**策划表是否要改：字段暂不增加，但需补类型编码说明。** 当前表头对 branch、nextType 分别写“判断类型”“缺货处理”，正文虽明确行为，仍缺可机械转换的编码含义说明。补清每种编码对应的条件和后续行为，不能把 nextType 猜成下一条记录编号。身份映射、入口整理和现有行为测试可以先做；最终转换须采用明确约定。

### 不依赖具体值的验收

| 检查情形 | 应满足的规则 |
| --- | --- |
| 需要净化且有物品 | 优先净化，不先按生命损失选急救物品 |
| 比较生命与基础护甲比例 | 不计额外镀层和待扣伤害；相等时优先生命类 |
| 改变 itemIds 合法顺序 | 同样库存和状态下，选择结果跟随顺序 |
| 首选类别缺货 | 按配置转查；不查询无损失类别，不循环 |
| 有库存但不可用 | 跳过；选用与效果执行的可用性判断一致 |
| 状态变化时已有取出物品 | 不自动替换手中物品 |
| 只选择、未使用 | 库存与生命不变 |

现有 [ConsumableTests.cs](../../Assets/Code/Consumables/Tests/Editor/ConsumableTests.cs) 已覆盖净化优先、比例及待扣伤害等行为。新增重点是表中顺序和缺货处理确实被执行，不必为每组调参数值复制测试。

## 六、医疗物品为什么改到后续，以及仍需怎样调整

本轮不再列使用时间、价格或治疗量的差值。`name/price/useSec` 等有对应位置，属于接配置；真正影响方案的是以下参数与执行规则。

| 参数或规则 | 双边现存证据 | 调整方案 |
| --- | --- | --- |
| healNow 与 hpPerSec | 策划分开“使用完成时回复”与“每秒回复”；[ProjectileEffectWorld](../../Assets/Code/Projectiles/Combat/ProjectileEffectWorld.cs) 在区域创建时先 Apply，之后持续 Apply | 明确一次性治疗与持续累计各受哪个参数控制，不让持续速率自动变成额外一次治疗。先修医疗区域，审查其他投射物用途后再决定共用改动 |
| durationSec | [MedicalEffects](../../Assets/Code/Consumables/Characters/MedicalEffects.cs) 对回复、镀层读物品时长，喷雾用另一效果配置，肾上腺素调用无参数方法 | 每类效果指定唯一配置来源，传到实际执行处。喷雾创建本次效果时使用参数快照，不在使用期间随意改共享资产 |
| 肾上腺素重复获得 | [策划案07](../策划案/07_生命、护甲与伤害_策划案.docx)要求“重复获得肾上腺素时刷新增益持续时间”；[HealthState](../../Assets/Code/Health/Runtime/HealthState.cs)会因接收者冷却拒绝 | 修改 Health 的取得与刷新，连同 DamageableTarget 转交方法和 CanUse 调整；保留既有待扣伤害进度 |
| 增益时长与 deferTime | 策划把增益时长放在 MedicalItem，伤害分摊时间放在 CharacterBase；[DeferredDamageQueue](../../Assets/Code/Health/Runtime/DeferredDamageQueue.cs)已逐笔记录 | 保留不同含义，不合成一个 duration；刷新增益不重算所有待扣伤害 |
| 净化与 immuneSec | [策划案08](../策划案/08_压力与异常状态_策划案.docx)要求按对应异常分别取免疫；当前给两项免疫传同一参数 | 分别取异常规则，保留“剩余时长与本次时长取较长者” |
| armor 与 healNow | 策划明确护甲包“使用时不回复生命”；当前 Amount 按种类表示护甲或治疗 | 按效果种类映射并校验，不把所有字段套到每种物品，也不把护甲量与治疗量混成一个含义 |
| tip | 策划要求悬停显示；[ConsumableDefinition](../../Assets/Code/Consumables/Runtime/ConsumableDefinition.cs)没有说明字段 | 增加承接并显示现有文字，无需策划重写 |
| sn / resourceId 与效果类别 | 表有物品身份及资源规格，没有独立效果类别列；资产已有 Kind | 明确表身份到既有资产/效果类别的对应，不从名称或行号推断。若未来要求只加行就能创造新效果，再讨论扩表 |

实际链路为：[ConsumableController](../../Assets/Code/Consumables/Characters/ConsumableController.cs) 完成使用 → [MedicalEffects](../../Assets/Code/Consumables/Characters/MedicalEffects.cs) 分派 → [DamageableTarget](../../Assets/Code/Combat/Runtime/DamageableTarget.cs) 转交 → [HealthState](../../Assets/Code/Health/Runtime/HealthState.cs) 改生命；喷雾另经区域处理。调整应追到实际使用处，而非只增加导出字段。

保留完成才扣除、取消不扣除、未完成使用物品参与死亡掉落等流程。未来 `SkillModule.itemId` 借用医疗效果时，只复用效果执行，不能经过消耗背包物品的入口。

现有 [HealthStateTests.cs](../../Assets/Code/Health/Tests/Editor/HealthStateTests.cs) 有测试 `RepeatedDeferralCannotRefreshOrBypassRecipientCooldown`，即“重复获得不能刷新或绕过接收者冷却”。它与策划刷新要求直接相反，**属于应修改的规则与验收预期，不能靠调整数值解决**。

## 七、推荐的落地方式与交付标准

### 共同做法

沿用既有表格导出，不建立平行数据目录。生成目录作为配置来源，由装配代码转换各系统需要的字段，再交给原系统；Health 等核心规则不直接依赖 Unity 场景或 Excel 解析。

同一字段保留一个权威来源。Unity 资产继续保存模型、图标、动作和音效，表身份与资产身份建立明确对应；不要因读表删除重建资产或丢失 `.meta`。

空字段按用途解释：不适用、无持续效果、价格来自物品、奖励来自任务，含义不同。[Catalog.cs](../../Assets/Code/Operations/Runtime/Catalog.cs) 的 `Has` 能区分缺省，但 `Int/Number` 默认返回并不会自动保证业务解释正确。

以上遵守 [资产维护标准](../standards/asset-maintenance.md)：

> Each mutable gameplay state and lifecycle has one owner.
>
> Core assemblies cannot depend on scene composition, samples, editor code or tests.
>
> Preserve Unity `.meta` files with their assets.

### 建议交付顺序

| 批次 | 内容 | 完成标准 |
| --- | --- | --- |
| 首批：职业表 | 修工作台固定结构，统一关联配置与保存检查，提供选用结果 | 临时场景独立验收限制、编辑、保存与读取；真实角色应用明确列为后续接入 |
| 首批：燃烧穿深 | 同一份区间控制当前档位和跨档计算 | 配置控制计算，边界与推进一致，不新增伤害系统 |
| 首批：医疗选择 | 身份映射、表内序列、判断类型与缺货处理 | 表控制选择，库存与可用性规则一致；类型编码说明明确 |
| 紧随首批：医疗物品 | 修效果来源、治疗触发、重复获得及免疫，配套改可用性 | 策划行为真实发生；不能把选择器接表当作完整医疗验收 |
| 后续按依赖推进 | 武器/压力模型、统一资源、成长装备应用、模组及世界业务 | 分别证明参数驱动实际业务；局外展示、独立规则与局内可玩流程分开记录 |

排名不要求强制串行。燃烧可独立落地，医疗身份映射也可先做。职业工作台不等待总线；医疗选择也不必等待全部医疗参数整理完成才开始，但共享入口的规则冲突必须在整体验收前统一。

## 八、核查范围与限制

本轮重新读取全部工作表的字段列表，复查新增 Operations 的预设、成长、配给、任务、互动及计费代码，并核对三个优先表与医疗关联链路。重点原文来自《职业与出战预设》《压力与异常状态》《消耗品》《生命、护甲与伤害》。其他表背景可追查[原全表调研](planning-table-alignment-report.md)，其中数值对照不作为本报告排序依据。

“已有”指检查到的源代码与配置使用关系；“建议”指尚未实施的方案。本轮未启动 Unity、未运行新的玩法或联机验收，也未把此前规则测试通过当作正式玩法交付。最终验收重点是**参数能控制相应规则、无关规则保持原意、失败与结束条件正确**，而非比对某组默认数值。
