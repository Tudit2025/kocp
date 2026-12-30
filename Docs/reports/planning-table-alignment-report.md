# 策划数据表与程序实现对齐调研报告

调研日期：2026-12-29。范围：当前工作区 `Docs/数据表/01–06` 的 **6 个工作簿、28 张工作表、174 条数据、235 个字段列**，以及对应的当前策划案、运行时代码、配置资产和主场景序列化值。

后续核对补充：策划案10已明确现场组件在场景升级点使用、不进入背包，因而无需补Resource规格；下文原调研中的“组件库存归属待明确”已由此解决。后续新增实现及仍未完成的接入见[局外预设与局内业务基础](../guides/operations-runtime.md)，本报告的原检查结论不代表这些系统已经交付完整。

## 结论与开工建议

**现在可以开始对齐，但不能把这批表当成已有程序配置的直接替换文件。** 医疗、基础生命、部分异常和现有投射物内容有明确承接点；武器命中、压力、投射物物理和技能模组存在规则差异；职业成长、任务、配给、空中支援、答题需要补业务系统。

本报告区分四种证据，避免把“有同名字段”记成“完成”：

- **值相同**：当前资产、代码常量或场景值与表一致，但未必来自表。
- **有承接点**：运行时有对应能力，需要导入、转换或重新接线。
- **有差距**：数值、算法、状态归属或实际调用路径不同。
- **未发现实现**：在此次检查的运行时代码及配置中未找到业务承接；不代表今后不能开始设计。

“可开工”分 A/B/C：A 为可以先做配置映射和局部接线；B 为可以开始，但必须同时修规则或扩数据模型；C 为当前主要是新系统开发。**没有一张表在本次检查中获得“从 Excel 到运行时、场景、联机全部验收”的结论。** 以下分类按整张表的主要阻塞点判断；B 表中的明确字段也能先做。

| 工作簿 | A：配置/局部接线可先做 | B：先对规则或扩模型 | C：需新增业务系统 |
|---|---|---|---|
| 01 对局与任务 | MatchRule、RingPlan、ScoreEvent（仅新模块规则层） | — | Contract |
| 02 角色与成长 | — | CharacterBase、ClassRule | ProgressSlot、GrowthStage |
| 03 武器与技能 | — | Firearm、Attachment、HeavyWeapon、HeavyRound、SkillBody | SkillModule |
| 04 命中与效果 | BurnPenetration | HitZone、Projectile、StatusEffect、StatusApply | — |
| 05 物资与配给 | MedicalItem、MedicalPriority | Resource、Throwable | SupplyOffer、AirSupport |
| 06 互动与提示 | HudFeedback（仅文案与反馈码映射） | — | Interaction、QuizFlow |

合计 A 7 张、B 13 张、C 8 张。A 不表示无缺陷：例如 MedicalItem 的肾上腺素持续时间仍需修调用路径，MatchRule 还缺配给比例及充电接线。

建议首批交付组合：**MedicalItem + MedicalPriority + Resource 的消耗品规格子集 + CharacterBase 的生命字段 + StatusEffect 的角色异常子集 + BurnPenetration**。第二批解决 Firearm/HitZone/压力的统一规则，再接投射物与技能；对局模块的三张规则表可作为独立工作线推进。

## 调研边界和数据完整性

本报告依据工作区现存文件，不以 Git HEAD 代替用户刚放入的表。当前 6 个新工作簿及多份策划案为未跟踪文件，旧分模块交付目录处于删除状态；已有文档修改也保留原样。

检查期间 `Assets/Code/MatchFlow` 持续出现新的运行时、Unity 适配及导出代码，故不能沿用 `game-flow-proposal.md` 中“尚无对局系统”的旧观察。这里把它记为**工作区在建实现**：已检查规则、账本、JSON DTO，并在交付前补查导出器、规则模拟窗口、死亡/输入和HUD时钟适配。执行 `python Tools/MatchFlow/export_rules.py --check` 通过，确认现有 `Assets/Game/MatchFlow/Rules.json` 与当前工作簿的导出结果一致。不据此推断已编译、已挂入主场景或通过联机验收；后续变化应重新核对。

完整表头、字段类型、作用端、Excel 行号、所有记录及每个工作簿 SHA-256 见 [数据证据附录](planning-table-audit.md)。已静态检查各表主键唯一性、250 个非空外键元素及 QuizFlow 分段数组长度，均通过。空值的业务含义、枚举语义和运行时消费不在这项通过结论内。表头规范为第 1 行端标记、第 2 行类型、第 3 行字段名、第 4 行说明、第 5 行开始数据。

本次只产出调研文档，未改玩法、资产或策划原表，未运行 Unity 或联机测试。下文资产值是静态证据；运行期热调参、构建器重生成仍需单独验证。

## 01 对局与任务：逐表核对

### 1. 对局规则 MatchRule（1 条，A，限定规则层）

对应系统：MatchFlow、补员配给、据点充电、HUD。

- **有承接点**：`teamMin/teamMax/teamSize` → `MinimumSquads/MaximumSquads/SquadSize`；`duration/respawnSec` → `DurationMilliseconds/PreparationMilliseconds`，秒转毫秒；`scoreDigits` → `ScoreDigits`；`base/perPoint/bonusCap` → `BaseBudget/BudgetPerPoint/BonusCap`。当前表值为 4/6/4、900 秒、25 秒、1 位、60/0.25/60。
- **已对齐到导出层**：交付前新出现的 `export_rules.py` 已把上述字段导出到 Rules.json，`--check` 通过；`MatchRuleDocument` 可读此格式，规则模拟窗口明确加载这份JSON。仍未验收真实对局场景中的消费。
- **差距**：`freeShare=0.5`、`chargeRate=2` 未出现在上述导出器/规则 DTO/规则类；`bossScoreId=4`、`holdScoreId=6` 已由导出器解析 ScoreEvent 外键，运行时持有对应分值。预算算法已有基础预算及追分补偿，但预算不是购物/退款/物资入包事务。
- **遗漏/补充**：把免费弹药与充电参数归入配给/据点消费者，不能只添加到 DTO 就算接入。需明确表版本、模式 ID、局开始时的配置快照，以及场景 HUD 的实际时钟来源。

证据：[MatchRules](../../Assets/Code/MatchFlow/Runtime/MatchRules.cs)、[MatchRuleDocument](../../Assets/Code/MatchFlow/Unity/MatchRuleDocument.cs)、[MatchSession](../../Assets/Code/MatchFlow/Runtime/MatchSession.cs)、[导出器](../../Tools/MatchFlow/export_rules.py)、[导出结果](../../Assets/Game/MatchFlow/Rules.json)。新 [CombatFlowParticipant](../../Assets/Code/MatchFlow/Integration/CombatFlowParticipant.cs) 已提供死亡/输入适配但不推断击杀者、不结算物资；[ParkMatchHudBinding](../../Assets/Code/MatchFlow/Scenes/ParkMatchHudBinding.cs) 已提供HUD时钟端口，是否实际挂载另验。

### 2. 缩圈计划 RingPlan（7 条，A，限定规则层）

对应系统：MatchFlow 时序、WorldMap 安全区、首领开放。

- `order/atSec/openBoss` 已经导出为 `RingStep.Order/AtMilliseconds/OpensBoss` 对应格式。表为 120、240、360、480、600、720、840 秒，第五次开放首领；导出值核对通过，规则层按时间推进并发出缩圈/首领事件，具备承接能力。
- **差距**：定时发事件不等于地图已缩圈；安全区形状、环形地图上的圈域判定、圈外惩罚、地图表现、首领实体生成仍要集成。当前 `MatchRules` 还要求缩圈间隔相等且恰好一次开放首领；未来策划填不等间隔时会被拒绝。
- **可能缺表**：每阶段圈域尺寸/位置或地图锚点、圈外伤害/提示参数。现有 `zone-boss-occupancy-design.md` 的建议不能当成已确定的策划数值。

### 3. 得分事件 ScoreEvent（6 条，A，限定规则层）

对应系统：ScoreLedger、死亡归属、任务奖励、占点计时。

- 表值：玩家 10、普通敌军 1、精英 5、首领 80、人数占点 0.2；`sn=5` 任务完成的 `points` 为空。新规则层有对应击杀分值、占点每秒收入和任务奖励入口，账本有去重及排名。
- **已对齐到导出层/剩余差距**：导出器以固定SN1/2/3及MatchRule的首领/占点外键取得分值，导出核对通过；`name` 尚非统一展示来源，新增得分类型仍需显式映射。不能直接把表 SN 强转为从零开始的程序枚举。占点 `0.2` 按策划规则是人秒收入，不能每帧加 0.2。
- **空值正确处理**：任务积分由 `Contract.minScore/maxScore` 和任务实例奖励决定，不能把空值统一补成 0 或要求所有事件分值必填。只有 `ReportContractCompleted` 不代表任务已实现。击杀归属仍需真实战斗事实接线。

证据：[ScoreLedger](../../Assets/Code/MatchFlow/Runtime/ScoreLedger.cs)、[FlowContracts](../../Assets/Code/MatchFlow/Runtime/FlowContracts.cs)。

### 4. 任务 Contract（8 条，C）

对应系统：任务生命周期、地图目标、交互确认、队伍争夺、成长和物资奖励。

- 表覆盖交付、清剿、精英、解码、勘察、运输、悬赏、护送。当前只找到任务计分入口，未找到读取这 8 类定义的任务执行器。
- `name/goal` 无任务展示绑定；`finishType/conflictType/difficultyType` 无相应规则调度；`publicMarker` 无任务公开标记消费者；`surveyQuiz` 无调查答题接线；`minScore/maxScore/scoreId` 有分账落点但缺奖励生成和冻结；`resourceId/quantity/slotId` 缺物资及升级奖励事务；`claimSec=60` 缺领取倒计时与归属状态。
- **策划已考虑而程序未承接**：争夺完成先后、公开运输目标、奖励领取时限、调查读条/答题切换。
- **建议补充配置**：目标数量、生成位置、难度参数、任务刷新/数量限制、货物和护送实体映射。奖励区间如何选值、任务实例何时公布并冻结应从任务规则明确，不能导表时自行随机。

## 02 角色与成长：逐表核对

### 5. 角色基础属性 CharacterBase（1 条，B）

对应系统：Health、Combat 压力、CharacterMotion、Consumables 背包、Skills。

| 字段 | 策划值 | 当前实现/值 | 判断 |
|---|---:|---|---|
| hp | 100 | HealthSettings.MaximumHealth=100，主场景同值 | 值相同 |
| regenDelay | 3 秒 | RegenerationDelay=3，主场景同值 | 值相同 |
| regenRate | 10/秒 | RegenerationPerSecond=15，主场景也为 15 | 数值需改 |
| deferTime | 5 秒 | DeferralWindow=5 | 值相同；勿与增益持续时间混淆 |
| pressureCap / pressureDecay | 100 / 20每秒 | 使用 0.3–1 的 Suppression 稳定系数，恢复率 .2 | 状态与算法不同，不能认定等价 |
| accuracyLoss | .7 | 稳定系数最低 .3，但用于散布角插值 | 数字相似，语义不同 |
| moveGain | .3 | MovementMultiplier 只返回异常倍率 | 未接压力移速收益 |
| bagColumns / bagRows | 6 / 5 | ConsumableInventory 默认 6×5 | 消耗品背包值相同，尚非所有资源共用背包 |
| selectRadius | .8米 | SkillActor.Pointed 搜索阈值 1.5米 | 数值、边界及平局选择规则需改 |
| moduleCap | 3 | 无模组装配模型 | 未承接 |
| bodyCap | 1 | 每个 SkillActor 只有一个 Device | 行为上有单装置约束，未配置化 |
| hold / cooldown | 1秒 / 2秒 | SkillPlayerInput 长按阈值 1，SkillSession 收回冷却 2 | 值相同但硬编码 |

**压力是规则冲突，不是比例换算遗漏。** 策划为 `P += 100 × suppression × Q` 后封顶，并线性衰减；程序 `CombatMath.Suppress` 是 `current × (1-efficiency×threat)` 后夹在 .3–1。多次受压、衰减时间和满压力响应均不同。需同时核对射击与移动消费者。

证据：[HealthSettings](../../Assets/Code/Health/Runtime/HealthSettings.cs)、[主场景](../../Assets/Scenes/RandomLoopMap.unity)、[CombatMath](../../Assets/Code/Combat/Runtime/CombatMath.cs)、[DamageableTarget](../../Assets/Code/Combat/Runtime/DamageableTarget.cs)、[ConsumableInventory](../../Assets/Code/Consumables/Runtime/ConsumableInventory.cs)、[SkillActor](../../Assets/Code/Skills/Characters/SkillActor.cs)。

### 6. 职业 ClassRule（3 条，B）

对应系统：职业选择、出战预设、Health、武器和技能装配。

| 职业 | 表 armorMax / armorGrade | HealthSettings.ForArmor 当前值 |
|---|---|---|
| 重甲 | 120 / 3 | 130 / 4 |
| 中甲 | 100 / 2 | 90 / 3 |
| 轻甲 | 80 / 2 | 50 / 2 |

`armorMax/armorGrade` 可以立即做职业配置映射；仅轻甲防护等级与表相同，不能把这一项推广为职业已对齐。主场景检查到的角色配置为 90/3，不能只改 `ForArmor` 默认值而不更新已有序列化配置。

`name/role/baseId/primaryIds/secondaryId/heavyId/skillIds/presetCap=3` 缺完整职业预设承接。现有武器栏位、技能选择不执行这张表的职业白名单；三职业各三预设、跨补员保留的选择及成长需建立玩家级状态。表 SN 与武器字符串资产 ID 的对应也尚需定义。

### 7. 成长栏位 ProgressSlot（4 条，C）

对应系统：局内成长、出战装备应用。

`name/start/stageIds` 定义主武器、副武器、重武器、技能四栏，初始阶段均为 1。现有 WeaponSlot 只有主/副/重武器，不能代替包含技能的成长栏。未找到按 stageIds 推进、死亡保留、重新开局重置的成长消费者。必须区分 `start=1` 是栏位阶段序号，不能强行当成 GrowthStage.sn；重武器引用的是 4、5。

### 8. 成长阶段 GrowthStage（5 条，C）

对应系统：配件点数预算、技能模组激活、重武器强化、组件消耗。

`kind/pointCap/moduleCount/cost` 无完整成长执行器。普通三阶段上限为 6/10/14 点、激活 1/2/3 模组；升级二、三阶成本 1/2 份现场组件。重武器的普通/强化类型为独立行。空 `cost`、显式 `cost=0` 与不能升级三者不可混为一谈。

**跨表缺口**：Resource 的 9 行没有“现场组件”资源项；如果组件走独立计数，需明确所有者与获取/扣除接口；如果占包，需补资源规格。不要把组件等同于技能电池。

## 03 武器与技能：逐表核对

### 9. 常规武器 Firearm（9 条，B，重要规则阻塞）

对应系统：WeaponGameplay、Combat 命中、共享弹药库存、瞄准反馈。

| 字段组 | 程序承接 | 结论 |
|---|---|---|
| sn/name | WeaponDefinition.id/displayName | 表是枪种 SN，资产是具体枪模字符串 ID；需正式映射，不能按数组位置 |
| ammoId | 当前每把 WeaponState 自有备弹 | 缺按弹种共享库存和资源表引用 |
| aimId | 当前射击由 delivery 等路径分派 | 有相近能力，无表枚举转换 |
| pellets/spacing/damage/pen/rangeM/magSize | pellets/pelletSpacingDegrees/damage/penetration/range/capacity | 单位可映射，数值大量不同 |
| rate | secondsPerShot | 用 1/rate 转换，并检查手动循环/连发约束 |
| accuracy/bloom/recovery | 散布半角、每发角度增量、指数恢复率 | 非同量纲、非同算法，不能直接赋值 |
| suppression | suppressionEfficiency | 单发效率有字段；最终压力算法仍冲突 |
| recoil/recoilReturn | recoilPerShot/recoilRecovery | 恢复参数有落点；实际后坐位移算法并不等同策划 |

策划文档 05/06 明确以准确度乘部位权重，损失按每秒固定量恢复；当前 `WeaponSpreadMath` 先采样角度，`GunplayResolver` 再按几何/距离判定。`baseAccuracy` 等旧字段只在 `UNITY_EDITOR` 下用于历史转换。射手步枪 `accuracy=1.08` 是合法的策划输入，不能简单截到 1。

下表是**同类候选资产对照**，用于证明调参差异，不宣称已确定正式 SN→资产映射。比较值顺序为“伤害 / 射程米 / 弹匣容量”。

| 表 SN / 枪种 | 策划值 | 候选资产 | 当前资产值 | 可确认相同项示例 |
|---|---|---|---|---|
| 1 霰弹枪 | 10 / 12 / 6 | WD_m500 | 33 / 12 / 6 | 7丸、3度间距、穿深1、射程12、容量6、压制.2 |
| 2 轻机枪 | 17 / 24 / 60 | WD_rambo | 19 / 80 / 60 | 穿深2、容量60 |
| 3 冲锋手枪 | 10 / 10 / 20 | WD_glock18 | 20 / 45 / 33 | 穿深1 |
| 4 冲锋枪 | 13 / 15 / 30 | WD_hks | 19 / 80 / 30 | 穿深1、容量30 |
| 5 突击步枪 | 19 / 26 / 30 | WD_hka | 19 / 80 / 30 | 伤害19、穿深2、容量30 |
| 6 手枪 | 22 / 15 / 15 | WD_m9a3 | 20 / 45 / 17 | 穿深1 |
| 7 卡宾枪 | 17 / 24 / 24 | WD_300ss | 19 / 80 / 30 | 穿深2 |
| 8 射手步枪 | 42 / 38 / 10 | WD_sr25sr93j1 | 46 / 80 / 10 | 穿深3、容量10 |
| 9 左轮手枪 | 38 / 19 / 6 | WD_sw686 | 40 / 45 / 6 | 容量6；穿深当前1，表为3 |

例如 m500 的射击间隔 .65 秒，表 rate=2 应为 .5 秒；M60 为 .12 秒，表 rate=10 应为 .1 秒。`recoil=.2米` 在策划指准星沿瞄准方向的外推；`WeaponRecoilMath.AimKickDistance` 会乘 .15、根据准确度改变幅度并截顶 .06米，另有屏幕像素限制。即使把 .2 写到 recoilPerShot，效果仍不对。

**开始方式**：先确定采用当前角度散布模型还是策划概率模型，再确定参数转换/改表方案；ID 映射、伤害、弹匣和射速等明确项可先整理。若保留程序模型，建议策划表增加瞄准/非瞄准/最大半角、角度扩散、指数恢复、转向惩罚字段；若按当前策划执行，需改算法，不能靠导入器“近似换算”宣称完成。

证据：[WeaponDefinition](../../Assets/Code/WeaponGameplay/WeaponDefinition.cs)、[WeaponSpreadMath](../../Assets/Code/WeaponGameplay/WeaponSpreadMath.cs)、[GunplayResolver](../../Assets/Code/WeaponGameplay/GunplayResolver.cs)、[WeaponRecoilMath](../../Assets/Code/WeaponGameplay/WeaponRecoilMath.cs)、[现有武器资产](../../Assets/Game/Weapons/Definitions)。

### 10. 武器配件 Attachment（6 条，B）

对应系统：WeaponAttachmentDefinition/Resolver、职业预设、成长点数。

- `name`、部分倍率有现成展示和 Modifier 承接；`recoilMul/rangeMul` 可映射乘法，`magPlus` 可映射容量加法。
- `accuracyMul/bloomMul/recoveryMul` 继承 Firearm 的模型冲突。尤其“准确度×1.05”不能转成“散布角×1.05”，方向都可能相反。
- `gunIds/part/points/exclusive` 需补枪种白名单、六类安装位、点数预算、跨位置互斥。当前类型为 Optic/Muzzle/Magazine/Grip/Internal，并非表中的六位置；现有槽位和标签机制只能作为基础。
- `sn=2` 制退器和 `sn=6` 加长枪管都在互斥组1，不能只做同槽位互斥；成长降级/切预设后的合法性检查也需覆盖。现有美术配件不证明这6条策划配件效果已经逐条相同。

证据：[WeaponAttachmentDefinition](../../Assets/Code/WeaponGameplay/WeaponAttachmentDefinition.cs)、[WeaponAttachmentResolver](../../Assets/Code/WeaponGameplay/WeaponAttachmentResolver.cs)。

### 11. 重武器 HeavyWeapon（3 条，B）

对应系统：武器型号切换、Projectile 制导、成长与弹药。

程序有 M72/NLAW、China Lake/M32A1、R10/Repeater 等资源和 Rocket/GuidedRocket/Grenade/Bolt 路径，`standard/enhanced` 名称及 `guidedRule` 有可复用对象。`sn/aimId` 仍需映射；没有由这张表控制的强化状态及切换事务。

差距包括：弩当前走飞行投射物，而策划为辅助瞄准、发射时判定；强化保留弹种和余弹、共用重武器弹药、首领死亡后开放强化需系统联动。表只有名称，没有普通/强化型射速、容量、换弹时间、资产绑定，不能仅靠 enhanced 名称产生强化效果。

### 12. 重武器弹种 HeavyRound（14 条，B）

对应系统：ProjectileProfile/Payload、重武器弹种选择、异常。

14 种均有同类投射物内容资产可复用：`rocket_he/cluster/incendiary/emp`，`round_he/frag/smoke/concussion/healing`，`bolt_ap/explosive/recon/gas/thermite`。这说明效果资源有基础，不表示数值和规则一致。

`name/heavyId/projectileId/statusId/applyId` 要通过 SN 映射组合，当前是预制 Profile/Payload 引用。弩的 projectileId 空值是有语义的，不应补成通用手雷规则；强化火箭只替换 guidedRule 轨迹，仍保留所选弹种效果。异常值和装置目标筛选问题见 StatusEffect/StatusApply。

**表外欠缺**：各弹种直接伤害、爆炸半径、穿深、区域持续时间、破片数量/速度/伤害、子母弹层级参数。目前存在资产值，缺策划权威值及统一来源。

### 13. 技能本体 SkillBody（6 条，B）

对应系统：SkillActor/Session、部署、装置 Health、输入提示。

| 本体 | 策划耐久/预付 | 当前 SD 资产耐久/预付 | 核对 |
|---|---|---|---|
| 护盾 | 300 / 40 | 250 / 50 | 均不同 |
| 破门锤 | durable=0，耐久/预付空 | 100 / 20 | 当前 Strike 不创建装置，但定义仍要求这些值为正；不能统一空值填0后 Validate |
| 平台 | 120 / 25 | 120 / 20 | 耐久相同，预付不同 |
| 炮塔 | 150 / 30 | 100 / 20 | 均不同 |
| 无人机 | 80 / 20 | 80 / 20 | 这两项相同 |
| 蜂巢 | 100 / 20 | 100 / 20 | 这两项相同 |

`leftMode/rightMode` 与当前 Attach/Ground/Follow/Station/Strike/HandService 有行为对应，但两侧策划枚举不是可直接强转的同一枚举。`left/right` 为中文提示，当前多处仍是英文硬编码。`durable/autoRecall` 缺数据驱动策略；当前效果扣费失败会 Recall，空闲无目标不会仅因缺电收回，不能视为已按 autoRecall 配置执行。

`deployId` 表示按投射规则投掷部署，当前 Ground 模式直接创建到目标位置。无人机 `speed=8/acceleration=16/delay=.2/offset=2/leash=12` 未接入：当前 MoveTowards 固定5米/秒，跟随偏移是侧向1.2米及高度1.8米，缺加速度、反应延迟和最大偏离约束。

证据：[SkillDefinition](../../Assets/Code/Skills/Characters/SkillDefinition.cs)、[SkillActor](../../Assets/Code/Skills/Characters/SkillActor.cs)、[SkillSession](../../Assets/Code/Skills/Runtime/SkillSession.cs)、[技能资产](../../Assets/Game/Skills/Definitions)。

### 14. 技能模组 SkillModule（24 条，C）

对应系统：技能组合、计费、异常/治疗/投射效果、反导、成长激活。

现有 SkillDefinition 是“一本体一个 Effect + Cost/Amount/Interval/Range”，没有独立 SkillModule 定义、选配与同时激活多模组执行器。当前平台一次治疗按实际回复比例扣费，与 `billing=3` 有基础对应；但不能据此把所有模组记作完成。

| 字段/内容 | 当前差距 |
|---|---|
| sn/name/skillId | 需要模组身份、所属本体和装配列表 |
| billing/cost/perAmount | 需区分无消耗、按次、按秒、按回复量；单次 Cost 不足以表达全部方式 |
| interval/rangeM/rightRangeM | 当前本体只有一个 Interval/Range，不能按模组和左右模式分别生效 |
| statusId/applyId | 当前技能主要直接伤害/治疗，不执行这些模组异常组合 |
| hitMul=.65 | 幻影隐身来源及与暴露相乘的增益管理未承接 |
| blastRadius=3/safeFactor=1.2 | 榴弹炮塔须执行3.6米安全距离约束，不能仅生成爆炸特效 |
| itemId | 救护锤引用治疗喷雾、肾上腺素平台引用医疗效果；需区分“借效果”与“消耗背包道具” |
| interceptTypes=1,2,3 | 缺 ADS 的类别映射、拦截选取、每次15电/0.5秒间隔及取消后续引爆机制接线 |

已提供而程序未覆盖的模组包括烈焰/闪光/反击护盾、救护/打桩/震撼锤、维修/肾上腺素/净化平台、多类型炮塔、幻影/轰炸/侦察/维修无人机、诱饵/陷阱/ADS蜂巢。`Projectiles` 中有 skill_* 资产只证明部分效果素材存在。

**建议补表**：高爆锤、枪炮塔、攻击无人机等的伤害、穿深、射击形态/投射物引用，护盾范围/形状，净化/维修目标筛选，以及多模组同时触发时的耗电优先级。不能把目前本体 Amount 复制成24个模组的策划值。

## 04 命中与效果：逐表核对

### 15. 受击区域 HitZone（5 条，B）

对应系统：DamageableTarget、GunplayResolver、装置受击。

| SN / 对象 | 表 sizeMin / sizeMax | DamageableTarget 默认半径 | pelletScale 对照 |
|---|---|---|---|
| 1 头部 | -.08 / .22 | .025 / .28 | 2，同默认 DamageMultiplier |
| 2 上胸 | .08 / .38 | .04 / .42 | 1，相同 |
| 3 躯干 | .05 / .35 | .035 / .4025 | 1，相同 |
| 4 下身 | 0 / .30 | .04 / .4375 | 1，相同 |
| 5 装置 | .08 / .35 | SkillActor 按包围盒创建四区 | 单装置判定圆缺失 |

`priority` 1–4 与现有角色区数组顺序一致，但目前没有读取 priority 排序；`owner` 需要区分角色四区和装置一区。负内半径已经可通过现有校验，不能加一个统一的非负限制把头部行拒绝。

**更深差距**：实际命中权重仍受 Firearm 模型差异影响；`GunplayResolver` 的角色路径按四区运行，`SkillActor.CreateDevice` 注释也明确为兼容现有 Combat 而生成四区，需扩展目标模型。上表是类默认值，导入时还要更新场景/预制体覆写，不能只改类初始化器。

### 16. 投射规则 Projectile（7 条，B）

对应系统：Projectiles、Throwables、落点预览、技能部署。

- `track` 有 Guided 模式；`eventType` 的定时/碰撞有 ProjectileLaunchSettings 承接，落地部署仍需新增部署事件。程序 ProjectileTrigger 是位标志 Timer=1、Contact=2，**表 eventType=3 不能直接强转**，否则会被误解为 Timer|Contact。
- `fuseSec` 有承接；表手雷为3秒或2秒、破片榴弹1.5秒，需要逐发射源更新，不能只改 Profile，因为引信存在 LaunchSettings/投掷预制体配置中。
- `speed` 表为手雷16、破片榴弹25、火箭36、装置14等；当前手雷公共 ThrowSettings 为水平速度10、向上4，飞行规则及落点反算需共同核对。表 speed 用于距离/速度算飞行时间，不一定等于弹道初速度模长。
- `bounce/normalFactor/tangentFactor/stopSpeed` 无完整等价模型。当前扫掠投射物用 `Reflect(v,n)*Bounce` 同比缩放全速度，地面低速停止阈值是速度平方 .16（即 .4米/秒）；表要求法向/切向分别缩放并以 .5米/秒停止。Rigidbody 手雷又通过碰撞材质反弹，预览必须与实际飞行统一。
- 制导目前有角速度转向基础；策划要求飞行中随指针更新落点，不能只把 Motion 改成 Guided 就判定符合。

证据：[ProjectileProfile](../../Assets/Code/Projectiles/Runtime/ProjectileProfile.cs)、[ProjectileLaunchSettings](../../Assets/Code/Projectiles/Runtime/ProjectileLaunchSettings.cs)、[ProjectileSimulation](../../Assets/Code/Projectiles/Runtime/ProjectileSimulation.cs)、[ThrowSettings](../../Assets/Game/Consumables/Definitions/ThrowSettings.asset)。

### 17. 异常效果 StatusEffect（6 条，B）

对应系统：Health.StatusState、装置异常、命中/移动倍率、净化。

| 异常 | 策划值 | 当前代码值 | 结论 |
|---|---|---|---|
| 震撼 | 衰减25；准确度×.4；移速×.5 | 衰减25；准确度×.65；移速×.6 | 衰减相同，倍率不同 |
| 燃烧 | DPS12；衰减20；移动×1.5即30 | DPS12；衰减25；移动50 | DPS相同，衰减不同 |
| 中毒 | DPS8；衰减15；准确度×.75；免疫3 | DPS3；衰减20；准确度×.85；免疫3 | 免疫相同，其余不同 |
| 流血 | DPS10；衰减15；移动×.5即7.5；免疫3 | DPS6；衰减25；移动15；免疫3 | 免疫相同，其余不同 |
| 暴露 | 衰减15；被命中×1.5 | 衰减25；被命中×1.25 | 不同 |
| EMP | 装置DPS30；衰减20 | ProjectileDeviceTarget DPS20；衰减20 | 衰减相同、伤害不同，技能装置还缺接线 |

`cap=100` 与角色及独立装置实现相同但硬编码；`movingFactor` 需要转换为当前绝对衰减值。`accuracyMul/moveMul` 应转换为 Loss（例如1-.4），`hitMul` 转为 Bonus（1.5-1），不能直接填给同义不同表达的字段。

`targetMask/cleanse/immuneSec` 当前多为按类型硬编码：角色只有5种异常，EMP独立处理；净化固定清流血/中毒，且共用 CleansingImmunity。当前两者均3秒所以值相同，将来分别配置会失效。

**隐藏集成缺口**：SkillActor 创建的是 DamageableTarget，并未注册 IProjectileDevice；EMP 路径只遍历 ProjectileDevices。当前正式技能创建路径不能因为“项目里有 EMP 类”就认定可受 EMP。应把接口适配到同一份装置耐久，避免再挂一个独立血池。

证据：[StatusState](../../Assets/Code/Health/Runtime/StatusState.cs)、[HealthSettings](../../Assets/Code/Health/Runtime/HealthSettings.cs)、[ProjectileDeviceTarget](../../Assets/Code/Projectiles/Combat/ProjectileDeviceTarget.cs)、[ProjectileEffectWorld](../../Assets/Code/Projectiles/Combat/ProjectileEffectWorld.cs)。

### 18. 异常施加 StatusApply（4 条，B）

对应系统：投射物及技能效果触发。

表为单次90、单次30、持续区域30/秒、破片10/枚。当前数据散在 ProjectilePayload.Intensity 和效果分支中，没有按 `sn/event/amount` 的统一施加规则。

具体差异：震撼/EMP/扫描手雷 Intensity=75，表关联应为90；燃烧手雷45、毒气手雷20，表持续施加应为30/秒；fragment=24，表破片应为10/枚。当前 `Resolved` 先以 scale=1 执行一次 Apply，再建立持续区域，因此“进入持续区域瞬间的一次施加”与按实际停留秒数计量还需核对。

应把一次命中、区域按秒、每破片命中分开接线，同时明确距离衰减是否作用于异常增加量。不能只批量替换 Intensity 数值。

### 19. 燃烧穿深 BurnPenetration（5 条，A）

对应系统：Health.StatusState 的燃烧伤害分段。

当前 `ceil(燃烧值/20)` 及跨档积分边界与表 `(0,20]→1 … (80,100]→5` 一致；这是已核实的行为/数值对应。`lower/upper/pen` 仍未读表，若改变档宽、穿深或 cap，现有硬编码不会同步。

可选择导出通用查表算法，或验证表必须为当前等宽五档并生成参数。需在20/40/60/80/100边界及异常衰减跨档时验收；不能把 lower 当成包含下界。

## 05 物资与配给：逐表核对

### 20. 物资规格 Resource（9 条，B）

对应系统：背包、武器共享备弹、技能电池、配给/掉落。

- `width/height/stack`：资源7投掷物、8小医疗均1×1、堆叠2；资源9大医疗1×2、堆叠1，与现有消耗品资产相同。资源7–9的 name 空白是规格行，具体展示名由 Throwable/MedicalItem 提供，不应直接作为“缺商品名”错误。
- `cap/digits`：普通弹药上限48/180/240/120，重弹100，电池100且2位小数。当前 ConsumableInventory 的 Count 为整数，且主要管理消耗品；WeaponState 的备弹、SkillSession 的电池并不占这一个资源背包。
- 电池容量100与 SkillSession.Capacity 相同，但无25单位堆叠、占格、精度/舍入和掉落交易。消耗品 `cap` 空不能被默认成不可携带。
- `sn/name` 需要资源身份；当前资源规格不能与具体物品身份混用，否则所有投掷物都会因 resourceId=7 合成同一堆。

**遗漏**：现场组件规格或独立钱包协议；弹匣内弹药是否占携带上限及补员免费弹药的容量口径需落到明确计算。需建立单一资源账本，再接武器换弹和电池消费，避免三套库存互相补偿。

### 21. 配给商品 SupplyOffer（5 条，C）

对应系统：补员商店、预算、资源入包。

`resourceIds/ratio/count/price` 的规则是：普通弹药每份携带容量25%、4点；重弹25发/10点；电池25点/8点；投掷物和医疗单件价由具体物品表读取。后两类 `price` 空不代表免费，`ratio` 空也不代表0份。

当前 ConsumableDefinition.BudgetCost 只提供单件价；MatchFlow 的预算也不实现购买、退款、背包空间校验及准备截止。不能把“有价格字段”视为已有商店。

需明确容量百分比取整、同弹种主副武器合并、免费配给与购买的先后顺序、包满时是否部分成交、截止时请求原子性。退款/死亡/落地需操作同一资源账本。

### 22. 投掷物 Throwable（8 条，B）

对应系统：Consumables、Throwables、Projectiles、快捷键。

八种手雷均有现有物品及效果资产。`name/resourceId/price` 有明确映射，价格6/6/8/8/8/8/5/8均与对应现有物品一致，规格均1×1堆叠2。毒气和扫描资产仍标为 ProvisionalPrice，既然新表已给值应在接入时解除临时定价标记。

`tip` 没有对应 ConsumableDefinition 提示字段；`group/priority` 当前由 Catalog 顺序隐式承担，没有显式排序。应按 `(group,priority)` 排序，结果为高爆、破片、燃烧、震撼、毒气、EMP、扫描、烟雾，**不能按 SN 或 Excel 行顺序**（当前表把EMP写在第三条）。

`projectileId/statusId/applyId` 要把规格、飞行和效果三层拼接，现有 Profile 不能替代这三个外键。引信、反弹、异常值差异见上；空中投出同种手雷复用同一规则，当前缺空中支援业务接线。

### 23. 医疗物品 MedicalItem（7 条，A，最适合首批）

对应系统：Consumables 医疗动作、Health、治疗区域。

7种效果均存在，全部价格和资源尺寸/堆叠与表一致。逐条数值如下。

| 物品 | 表 useSec | 当前 UseSeconds | 已一致项 | 仍有差距 |
|---|---:|---:|---|---|
| 护甲维修包 | 3 | 3 | 价格4、护甲50、即时治疗0 | 配置来源及tip未接 |
| 护甲镀层包 | 3 | 2.4 | 价格10、镀层60、持续8秒 | 使用时间 |
| 急救包 | 2.5 | 1.6 | 价格6、治疗60 | 使用时间 |
| 回复针剂 | 1 | 1.2 | 价格5、持续8秒、每秒8 | 使用时间 |
| 治疗喷雾 | 1.5 | 1.4 | 价格12、区域8秒/半径3 | 实际区域Payload治疗8/秒，表为10/秒；使用时间 |
| 净化针剂 | 1 | 1.1 | 价格5、即时治疗10、净化两异常 | 使用时间；每种异常独立免疫配置未接 |
| 肾上腺素 | 1 | 1.1 | 价格8、即时治疗10；资产Duration写8 | 实际增益走HealthSettings.DeferralDuration=3秒，不消费物品Duration |

字段映射：`name→Label`，`price→BudgetCost`，`useSec→UseSeconds`；`resourceId` 展开规格。`healNow/armor` 当前按 Kind 复用 Amount；`durationSec/hpPerSec` 对回复针剂接 Duration/Rate，对治疗喷雾必须接 `HealingAreaPayload.Duration/Damage`；`radiusM` 接同一 Payload.Radius。不能把所有医疗字段平铺到同一 Amount/Rate 就认为生效。

治疗喷雾和肾上腺素是优先检查项：前者实际执行的是独立区域 Payload；后者 `MedicalEffects.Apply` 调 `TryActivateDeferral()`，持续和冷却取 HealthSettings（当前3秒/10秒）。需将物品的8秒传到真实效果所有者，并明确策划未配出的额外冷却是否保留。代码对区域还有触发时即时 Apply，需要与“每秒治疗”的计量口径一起验收。

证据：[ConsumableDefinition](../../Assets/Code/Consumables/Runtime/ConsumableDefinition.cs)、[MedicalEffects](../../Assets/Code/Consumables/Characters/MedicalEffects.cs)、[HealthState](../../Assets/Code/Health/Runtime/HealthState.cs)、[HealingAreaPayload](../../Assets/Game/Consumables/Definitions/HealingAreaPayload.asset)、[医疗资产](../../Assets/Game/Consumables/Definitions)。

### 24. 医疗选择 MedicalPriority（3 条，A）

对应系统：快捷医疗选择及图标。

`branch` 的主要行为已存在：流血/中毒优先净化；比较生命/基础护甲比例；相等时优先生命；某类缺货查另一类；只查有损失类别。这里不把待扣伤害或临时镀层计入比例，与当前策划一致。

`itemIds/nextType` 当前由 Catalog 排序及两次遍历实现，未读表。应显式接入生命序列3,4,5,6,7，护甲序列1,2，以及净化6；并保留 CanUse 的可用性检查。已实现的是当前选择骨架，不代表将来换一个 nextType 会自动改变行为。

证据：[ConsumableSelection](../../Assets/Code/Consumables/Runtime/ConsumableSelection.cs)。

### 25. 空中支援 AirSupport（3 条，C）

对应系统：补员准备、空中投掷/补给/诱饵、预算及电池。

表 SN 为1、2、4，非连续，合法；`name/actionType/throwableIds/batteryCost` 暂无完整动作消费者。MatchSession 的 AirSupport capability 只是阶段许可，不是支援实现。现有地面投掷可复用，但还缺平台发射原点、弹道预览、已购物品选择和扣除、补给投放、诱饵信标10电事务。

建议补充/明确投放目标约束、传送/落地延迟、补给内容来源、信标寿命及显示对象。不能因 batteryCost 为空把空中投掷解释成不消耗背包手雷。

## 06 互动与提示：逐表核对

### 26. 互动类型 Interaction（6 条，C）

对应系统：互动目标、终端/箱子/调查/任务确认/强化、任务事实。

现有 ProceduralAnimation.InteractionModel 是动作过程，WorldMap.MapInteraction 是空间效果去重/转发；均不是本表业务状态机。`name/modeId/quizId/retain/readSec/breakHit` 需要新增消费者。

可复用医疗动作中断的部分事件基础，但必须区分直接受伤与异常/待扣伤害周期扣除。表指定调查2秒、确认2秒、强化3秒，终端保留完成段；不能直接复用所有 Damage 事件一律打断。强化完成时还需重新检查资格，任务完成事实必须唯一。

建议补互动距离、目标绑定/权限、完成事件映射；多个玩家/队伍同时互动时的归属由业务规则处理。

### 27. 答题流程 QuizFlow（2 条，C）

对应系统：题库、答题会话、分段计时、互动进度。

`segments/seconds/answers` 数组长度已检查：开箱1段4秒/1题；终端2段各4秒/1题。未找到题库或答题会话执行器。`wrongType/stopMask` 需建立显式枚举/位定义，不能只把15当成任意中断组合。

策划规则是“本段读条完成且答对数达标”才前进，答错换题但不清已答对数和读条；终端的已完成段由 Interaction.retain 保留。仅做一个倒计时答题窗口不够。

**缺少配表内容**：题目ID、题干/选项、正确答案、题目池/抽取策略及本地化。规则表完整不等于题目内容已经交付。

### 28. 状态反馈 HudFeedback（7 条，A，限定文案接入）

对应系统：技能/物资/投掷/强化反馈、HUD。

`sn/text` 可先做反馈码及文本查找。已有技能非法部署/缺电、无医疗、投掷阻挡等运行时提示落点，但多为硬编码；没有统一使用本表的映射。缺失 SN4 不是错误，不能把数组下标作为反馈码。

反馈1/2可接 SkillActor 的部署失败/预付不足；3需护盾额外模组缺电分支；5需电池入包/容量事务；6接无医疗；7接投掷受阻；8需重武器强化系统。**3/5/8的文案可导入，但对应业务不能提前标记完成。** 建议保留稳定错误码，追加本地化键、显示位置/优先级/去重时长时再扩表，不以文本内容驱动逻辑。

## 策划可能需要、当前表或实现没有完整考虑的参数

以下是调研建议，不是擅自新增的策划定案；已存在于别的策划文档中的规则应先建立配置归属，再决定是否加字段。

| 优先级 | 参数/契约缺口 | 影响 | 建议归属 |
|---|---|---|---|
| P0 | 概率准确度还是角度散布；线性还是指数恢复；后坐真实位移模型 | 武器、配件、压力、异常无法用同一数值体系验收 | Firearm及射击规则共同确定 |
| P0 | 数字SN→运行时枚举/字符串ID/Unity资源映射 | 同类资产不等于同一策划记录，直接强转可能错误 | 导出schema+资源绑定表 |
| P0 | 空值、默认倍率1、禁用、继承、不适用的差异 | 可能把商品变免费、倍率变0、无装置锤判非法 | 按字段/记录类型的空值规范 |
| P0 | 弹药/电池/组件的唯一库存归属与精度、上限口径 | 换弹、购买、死亡掉落和预付返还可能重复或丢失 | Resource及交易协议 |
| P0 | 技能装置一份耐久、角色/装置目标类型和EMP接线 | EMP不作用或出现两个血池；四区代替一区 | Combat装置接口 |
| P1 | 重武器/技能/手雷效果伤害、穿深、半径、持续、子弹药参数 | 只有效果名称与异常不足以调整玩法 | 独立效果表或Payload映射 |
| P1 | 普通/强化重武器射速、容量、装填、模型绑定 | 强化名称不能表达强化收益 | HeavyWeapon变体配置 |
| P1 | 多模组同时触发的扣费顺序、目标排序、增益叠加及返还 | 电量不足时效果可能受遍历顺序影响 | SkillModule执行规则 |
| P1 | 安全区几何/圈外伤害、Boss血量攻击/锚点、据点充电范围 | RingPlan和MatchRule只覆盖时间与速率 | 地图玩法/Boss配置 |
| P1 | 任务生成、数量、难度、目标与奖励实例绑定 | Contract表无法单独生成可玩的任务 | 任务生成配置 |
| P1 | 互动距离、题库、目标锁定/抢占及失效规则 | 读条可运行但无法完成正确业务 | Interaction/题库/任务接口 |
| P1 | 医疗冷却、使用中移动/直接伤害中断、重复治疗叠加 | 当前存在程序默认规则却没有同等策划字段 | 医疗规则/效果配置 |
| P2 | 文本本地化、反馈码展示优先级与合并时长 | 高频失败刷提示、逻辑与文案耦合 | HudFeedback及表现配置 |
| P2 | 联机配置版本/hash、局开始冻结、服务器权威及重连恢复 | 同表不同版本导致客户端显示与结算不同 | 内容构建与网络协议 |

## 实施顺序与验收口径

1. **先确定数据契约**：维护全部28表的schema和跨表引用；保留不连续SN；按列解析数组和位标志；为每个空字段确定语义。将“策划内容”与“美术资产绑定”分离，保留Unity资源GUID。
2. **先交付可验证的小闭环**：导出医疗/消耗品规格、基础生命、角色异常；修复实际读取点；从表修改一次值后，验证现有场景和重新生成场景都得到同一结果。建立表值→生成配置→运行时消费的证据，不只检查字段相等。
3. **解决战斗规则分歧**：由策划和程序确认准确度、压力、后坐、装置判定、弩命中、投射物反弹。按确认结果改模型或改表，并更新靶场调参通道，防止两份配置互相覆盖。
4. **补系统闭环**：统一资源账本后接配给、共享弹药、技能电池；补职业预设和成长，再接24模组；任务/互动/答题形成唯一完成与奖励事务。MatchFlow三张规则表与安全区/Boss/补员实际接线分别验收。
5. **最后做网络与集成验收**：服务端持有权威规则和交易，客户端展示同版本快照；验证死亡、补员、断线、地图周期副本不会重复伤害、计分或奖励。

建议验收样例：医疗使用时间逐项一致；喷雾按10/秒治疗且离区停止；肾上腺素8秒有效、每笔伤害延后5秒；流血移动衰减7.5/秒；燃烧20点边界不跳错档；ADS成功拦截后不再引爆；配件互斥跨位置生效；同弹种主副枪共用备弹；25秒补员截止不再购物；120–840秒7次缩圈且第5次开放Boss；答题4秒已满但题数不足时不完成。此处为**后续验收清单，本次未执行**。

## 需要先定下来的少数问题

这些问题不阻塞医疗及明确数值的首批映射工作，但会阻塞相应整表完成：

- 以本次策划概率命中体系为准改程序，还是保留现有角度散布并调整表？需要同时决定后坐与压力算法。
- 9种常规枪与现有多把具体武器资产如何绑定：每类指定一把、同类共参数，还是允许同类差异？
- 现场组件是独立成长计数还是占包物资？重武器/模组尚缺的效果数值以何处为权威？
- 当前代码独有的肾上腺素冷却、自动回复之外的恢复参数、多效果并存规则是否保留？不能仅因程序已有默认值就视为策划认可。

本报告的交付物是逐表差异清单与数据快照，供排期和字段归属决策；“已经相同”的项仍需接入统一配置来源，“有功能基础”的项仍需完成实际消费与场景验收。
