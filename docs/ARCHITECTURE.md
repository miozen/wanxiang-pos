# ARCHITECTURE.md — 万象收银系统（Wanxiang POS）正式技术架构

> 状态：P0.4 正式架构规格（待 P0.4 审核通过后随 P1 实施落地）
> 依据：`docs/DECISIONS.md`（D-001 ~ D-014）、`docs/MIGRATION_REVIEW.md`、`docs/TECHNICAL_VALIDATION.md`
> 技术基线：Windows 原生桌面应用 · **.NET 10** · **WPF** · **MVVM** · **EF Core 10** · **SQLite** · **EF Core Migrations**

---

## 1. 架构定位与核心设计原则

1. **统一产品命名（D-013）**：系统正式名称为**万象收银系统 / Wanxiang POS**。解决方案、工程、命名空间、程序集、数据库文件名、日志与新版备份文件统一采用 `WanxiangPOS` 或 `wanxiang`（仅旧版备份兼容识别、历史迁移记录与既有云同步协议保留旧标识）。
2. **业务架构继承、技术架构原生化（D-013）**：
   - 以旧版 MoneyPOS 已验证成熟的业务领域划分、统一计价引擎、事务编排、退款状态机、会员权益账本及 Outbox 云同步架构为基础，不脱离旧版业务重新设计；
   - 保留语义清晰且行之有效的 `Orchestrator`、`Engine`、`Facade`、`Guard` 设计，不为追求新架构形式而强制重构；
   - 重点替换 Java/Spring Boot/MyBatis-Plus/Embedded MariaDB/Vue+Electron+WebSocket 技术栈，落地为 .NET 10 + WPF + SQLite 原生单机单店桌面应用；
   - 拒绝机械逐类翻译 Java，不引入微服务、本地 ASP.NET Core Web 服务、本地 HTTP API、CQRS、Mediator、通用事件总线或大量细碎类库。
3. **彻底单店去租户（D-013）**：移除多租户管理、租户切换、租户上下文（`TenantContextHolder`）及所有业务表的 `tenant_id` 过滤与隔离；保留门店基础信息（单店配置）、员工账号、角色菜单权限、收银员归属及交接班能力；云端同步继续保留 `storeId`（默认 `store-01`）及协议兼容。

---

## 2. 解决方案与四核心工程组织

### 2.1 工程拓扑与依赖方向

```
WanxiangPOS.Desktop  (WPF + MVVM + DI组合根 + 单实例 + 定时调度 + 副屏/外设)
    ├──▶ WanxiangPOS.Application  (用例事务编排 + 查询模型 + 跨设施边界接口)
    ├──▶ WanxiangPOS.Infrastructure  (EF Core 10 / SQLite / 热备 / 迁移 / 打印 / 云发布 / 文件)
    └──▶ WanxiangPOS.Domain  (领域实体 + 计价引擎 + 定点舍入 + 状态守卫 + 业务不变量)

依赖铁律：
  Domain         ──▶ 无外部持久化/UI框架依赖（纯 .NET 10）
  Application    ──▶ 仅依赖 Domain
  Infrastructure ──▶ 依赖 Application, Domain
  Desktop        ──▶ 依赖 Application, Infrastructure, Domain
```

测试工程隔离置于 `tests/`（正式工程测试）与 `poc/`（已冻结的历史 PoC，不混入正式发布）：
- `WanxiangPOS.Domain.Tests`：纯内存领域逻辑、计价引擎、`HALF_UP` 舍入与业务不变量单元测试；
- `WanxiangPOS.IntegrationTests`：基于真实临时 SQLite + EF Core Migrations 的事务、并发、幂等、新旧业务等价性测试；
- `WanxiangPOS.Desktop.Tests`：ViewModel 状态流转、扫码防抖、显示状态机及打印指令测试（真实旧版备份大文件测试通过 Trait/环境变量与常规 CI 隔离）。

### 2.2 工程内部按业务领域组织

| 工程 | 内部模块组织（按业务领域） | 关键职责与约束 |
| --- | --- | --- |
| `WanxiangPOS.Domain` | `Shared/`（`PosMath` 定点与 `AwayFromZero`、业务异常、状态枚举）<br>`Trade/`（计价引擎 `PosCalculationEngine`、支付归一化、订单/退款实体与 `RefundStateGuard`）<br>`Goods/`（商品、品牌、分类、套餐、库存规则）<br>`Member/`（会员、双等级、券、`Quantity/Amount/Target` 账本模型）<br>`System/`（门店、用户角色权限、打印/策略/云同步配置模型） | 承载纯业务规则与业务不变量；计价与舍入只使用 `decimal`；不引用 EF Core、SQLite 或 WPF。 |
| `WanxiangPOS.Application` | `Abstractions/`（仅在跨设施边界必需时定义：轻量持久化会话与写事务契约如 `IPersistenceSessionFactory`/`IWriteCoordinator`、打印端口、云发布端口、文件存储）<br>`Trade/`（`CheckoutOrchestrator`、`OrderRefundService`、提货与目标贡献用例、订单查询）<br>`Goods/`（商品/价格/库存用例与盘点）<br>`Member/`（会员档案、充值/红冲、合并、三类权益服务与 `MemberBrandBenefitLedgerService`）<br>`Finance/`（看板、瀑布流、交接班、利润/风险/周转分析查询）<br>`Backup/`（备份、恢复与旧版兼容导入协调）<br>`CloudSync/`（Outbox 管理、回填/修复调度逻辑、快照组装）<br>`Auth/`（登录认证、菜单权限） | 按完整业务用例组织显式事务边界；**不直接依赖 `Infrastructure` 中的 `WanxiangDbContext`**，仅通过必需的轻量持久化与事务契约编排领域实体与原子更新，避免过度 Repository 与 1:1 空 Service 接口抽象。 |
| `WanxiangPOS.Infrastructure` | `Persistence/`（`WanxiangDbContext`、`Migrations/` 14位规范迁移、`SqlitePragmaInterceptor`、`SqliteWriteCoordinator`、按字段精度 `ValueConverter`）<br>`Backup/`（SQLite `BackupDatabase` 在线热备、ZIP 安全解压、防中断分阶段恢复与 `PreRestore` 回退、旧版 `mysqldump` 状态机直解析器、对账引擎）<br>`Storage/`（本地 `assets/` 图片资源管理）<br>`Printing/`（Windows 打印队列 `winspool.Drv` RAW ESC/POS 与钱箱指令）<br>`CloudSync/`（`HttpClient` HTTPS + HMAC-SHA256 发布客户端）<br>`Security/`（密码哈希、本地会话状态） | 集中全部 I/O 与外部依赖；对关键并发扣减提供显式原子 SQL / `ExecuteUpdateAsync` 封装；严格执行无 MariaDB 运行依赖。 |
| `WanxiangPOS.Desktop` | `Shell/`（登录、动态菜单导航、主工作台、单实例 Mutex、退出保护）<br>`Pos/`（收银主界面、`CheckoutModal`、挂单本地持久化、键盘模拟扫码、`PosDisplayState` 进程内同步、客显第二窗口）<br>`Views/`（按 `Goods/Orders/Members/Benefits/Finance/Settings/Backup/CloudSync` 组织 View 与 ViewModel）<br>`Scheduling/`（进程内后台定时任务：Outbox 分发、自动备份、快照刷新） | 保留旧版收银快捷键与操作习惯；通过 DI 容器注入 `Application` 用例与所需服务；无本地 HTTP 服务或 WebSocket。 |

---

## 3. 旧版业务架构映射：继承、适配、简化与移除清单

基于对旧版 `feature/*`、`service/`、`platform/`、`task/`、`websocket/` 与 `omnia-cloud/` 的定向核实，确定精确映射关系如下：

| 旧版组件 / 模块 | 旧版路径线索 | 处理策略 | 新版落地与调整说明 |
| --- | --- | --- | --- |
| **交易核心编排与计价** | `feature/trade/application/checkout/CheckoutOrchestrator`、`PosCalculationEngine`、`CheckoutPricingService`、`OrderRefundServiceImpl`、`RefundStateGuard` | **继承 + 局部修 defect** | 完整保留统一计价 5 步顺序、结算编排、退款状态机与防重守卫；修复 D-01（支付找零不再被覆盖）与 D-02（满减超会员额手工优惠上限）；D-03 严格保留旧版部分/升级全退规则。 |
| **跨模块边界 Facade / Query** | `feature/trade/application/boundary/facade/*`（`GoodsStockFacade`、`MemberAssetFacade`、`PosPricingFacade`、`BrandCouponPolicyQuery`） | **继承并精简** | 保留清晰边界防止模块循环依赖；合并 `/gms/goods/pos-search` 与 `/pos/goods` 两套入口，使展示与计价统一遵循 `sys_brand_config.coupon_enabled`（修复 D-04）。 |
| **日序列单号生成** | `BusinessDocumentNoGenerator`（`trade_business_document_sequence`） | **继承 + 去租户** | 保留 `REQ`/`QDP`/`XS-`/`TH`/`RC` 等单号规则与每日序列，移除 `tenant_id` 维度键。 |
| **商品与库存指挥** | `feature/gms`（`GmsGoodsService`、`GmsGoodsPriceService`、`GmsGoodsComboService`、`GmsStockCommandService`、`GmsTurnoverSnapshot*`） | **继承** | 保留套餐配额+子品实物同步原子扣减与返库、`decimal(10,3)` 精确库存与流水、每日营业额周转快照。 |
| **会员档案、充值与三类权益** | `feature/ums`（`MemberBrandBenefitLedgerService`、`DeferredQuantityPickupService`、`MemberAmountBenefitService`、`AutomaticTargetContributionService`、`UmsMemberRechargeService`、`MemberMergeCommandService`） | **继承 + 修 D-05** | 完整继承三类权益账本幂等与并发模型（`AMOUNT` 仅整单退、`TARGET` 只升不降）、重复会员合并审计；为 `pos_member_coupon` 增加 `source_order_no` 修复发券充值红冲盲删（D-05）。 |
| **财务看板与首页快照** | `feature/fin`、`feature/home`（`FinanceWaterfallOrderQueryService`、`HomeDailySummaryWriter`、`DecisionEngineService`） | **继承 + 清理废弃表** | 保留瀑布流、交接班、毛利/风险分析与 `oms_daily_summary` 刷新；不迁移零调用历史废弃表 `rpt_asset_daily_summary` / `rpt_member_asset_source` / `gms_promotion*`。 |
| **云端会员同步发布端** | `feature/ums/application/cloudsync/*`（`Outbox`、`Bootstrap`、`Dispatcher`、`RequestFactory`、`HttpsPublisher`） | **继承（协议 100% 兼容）** | 迁入 `Application.CloudSync` + `Infrastructure.CloudSync`，保持 HTTPS + HMAC-SHA256、防明文手机号、`storeId` 分区及指数退避重试；云端 `omnia-cloud`（Worker/D1/Web/Telegram）原样保留。 |
| **系统备份与恢复** | `service/SysBackupService`、`task/SysBackupTask` | **技术原生化** | 移除 MariaDB `mysqldump` + 影子库 `RENAME TABLE` + SSE 票据机制；改用 SQLite `BackupDatabase` 热备 + 格式版本号 + SHA-256 + `IProgress<T>`；内置旧版 `mysqldump` 状态机直解析器用于兼容导入。 |
| **定时任务** | `task/*`、`@Scheduled`、`xxl-job-admin` | **适配 + 移除废弃** | 移除 `@Scheduled` 与废弃的 `xxl-job-admin`；改用 `Desktop/Scheduling` 进程内 `PeriodicTimer` 后台调度（Outbox、每日备份、快照刷新）。 |
| **打印与钱箱** | `service/printer/PosPrinterService`、`EscPosUtil` | **技术原生化** | 移除 `javax.print`；在 `Infrastructure.Printing` 通过 `winspool.Drv` RAW 打印队列发送 GBK 编码 ESC/POS 与 `ESC p` 开钱箱指令，支持选择打印队列。 |
| **前端壳、通信与认证** | Vue 3 + Vite + Electron + WebSocket（`ws/pos-sync`）+ JWT/Redis + HTTP Controller | **移除 / 原生化替代** | 彻底移除 Vue/Electron/Java/Embedded MariaDB/WebSocket/Redis/七牛 OSS/多租户（`SysTenant`、`TenantContextHolder`）；改为 WPF + MVVM、进程内 `PosDisplayState` 第二窗口、本地账号角色认证与权限过滤。 |

---

## 4. 核心业务事务边界与数据一致性设计

### 4.1 显式事务编排边界（Application 层）

每个写用例均由独立短生命周期的持久化会话（在 `Infrastructure` 中由 `IDbContextFactory<WanxiangDbContext>` 创建，并通过 `Application` 轻量持久化与写事务契约调用）开启显式事务，遵循“**事务内仅做 DB 读写，严禁网络/打印 I/O 阻塞事务**”：

| 业务用例 | 事务内原子操作序列 | 幂等策略 | 异常与回滚保证 |
| --- | --- | --- | --- |
| **普通/延迟提货结算** (`CheckoutOrchestrator`) | ① 幂等查重回放 → ② 校验与 `PosCalculationEngine` 计价 → ③ 单步支付归一化（含找零分摊）→ ④ 建单与明细 → ⑤ 原子扣库存（或授 `QuantityRight`）→ ⑥ 会员消费/扣券/扣余额 + 写 `CloudSyncOutbox` → ⑦ 落支付行与审计日志 → ⑧ 自动 `TargetPlan` 贡献 | `Order.RequestNo` 唯一索引；冲突时**原样回放**已落库结算快照 | 任一步（库存不足、余额不足、券并发被抢）抛异常触发整笔事务回滚；打印小票与开钱箱在事务 `Commit` 成功后触发。 |
| **订单整单 / 部分退款** (`OrderRefundService`) | ① 写入 `(ReqId, BizType)` 幂等键 → ② 状态守卫校验（仅 `PAID/PARTIAL_REFUNDED`）→ ③ 订单状态/金额更新（全退清零或部分退按成交价扣减，保留 D-03 口径）→ ④ 对称回补库存（含套餐子品）与会员资产/满减券/余额 → ⑤ 标记 `Target` 退款复核审计 + 写 `CloudSyncOutbox` | `(ReqId, BizType)` 复合主键；重复请求**防重拒绝**（抛出 `POS_REFUND_REPEAT`） | 失败回滚，幂等占位记录同步回滚允许修复后新请求或重试安全边界（注：因同步回滚，实际重复点击由已完成状态或同一请求并发锁拦截）。 |
| **会员充值与红冲** (`MemberRechargeService`) | 充值：写充值单 → 原子增余额/券额/逐张生成带 `SourceOrderNo` 的 `PosMemberCoupon` → 写日志与 `Outbox`。<br>红冲：校验状态非 `VOID` → 原子扣回余额/券额（或按 `SourceOrderNo`+`RuleId` 校验整批未用后作废）→ 置 `VOID` 与 `Outbox` | 充值/红冲业务请求号唯一键防重，红冲单据状态 CAS 防重复撤销 | 余额/券额/券张数不足立即回滚，绝不产生负余额或跨单误删券。 |
| **三类权益购买 / 提货 / 取消** (`MemberBrandBenefitLedgerService` 等) | 单据落库 + 账本 `SELECT/UPDATE` 原子变更（`remaining >= qty/amt`）+ 流水表 `(TargetId, RequestNo)` 唯一键 + 触发库存扣返 + 写 `Outbox` | 购买与提货按业务 `RequestNo` **幂等回放**；账本流水按 `RequestNo` 幂等跳过；`AMOUNT` 提货退款在单据非 `COMPLETED` 时**防重拒绝** | 保持 `AMOUNT` 仅整单退、`TARGET` 只升不降；全失败整笔回滚。 |

### 4.2 SQLite 并发、精度与生命周期规范（已通过 PoC-1 验证）

1. **连接与 PRAGMA**：每次物理连接打开通过 `SqlitePragmaInterceptor` 执行 `PRAGMA journal_mode = WAL; PRAGMA synchronous = FULL; PRAGMA busy_timeout = 5000; PRAGMA foreign_keys = ON;`，默认优先保障营业数据持久性；`WAL` 与 `synchronous = FULL` 在数据库初始化阶段显式设置并核验（确认 `journal_mode=wal`、`synchronous=2`）。
2. **写协调与原子更新**：
   - 使用全局注入的 `SqliteWriteCoordinator`（`SemaphoreSlim(1, 1)`）串行化应用层写事务，避免 SQLite `BEGIN DEFERRED` 读写锁升级触发 `SQLITE_BUSY`；
   - `WAL` 与 `busy_timeout` 仅作为底层并发辅助，**所有库存、余额、券状态及权益余量扣减均必须在事务内执行带条件的原子更新**（`ExecuteUpdateAsync` 或 `ExecuteSqlInterpolatedAsync` 校验 `affectedRows == 1`）；
   - `Infrastructure` 内部统一使用 `IDbContextFactory<WanxiangDbContext>` 创建短生命周期 `DbContext`，禁止跨界面长持有 `DbContext` 导致变更追踪器脏状态累积；`Application` 层通过轻量会话/事务契约调用，不直接引用 `WanxiangDbContext`。
3. **精度与舍入**：
   - C# 领域与计算全流程使用 `decimal`，核心舍入工具 `PosMath.RoundHalfUp` 显式调用 `Math.Round(value, decimals, MidpointRounding.AwayFromZero)`，对齐 Java `RoundingMode.HALF_UP`；
   - SQLite 持久化通过 EF Core `ValueConverter<decimal, long>` **按字段精度映射为 `INTEGER`**：金额类 `scale=2`（`× 100` 存分），数量/库存类 `scale=3`（`× 1000` 存千分之一），严禁使用 `REAL/DOUBLE` 或机械统一乘 100。
4. **数据库升级与热备恢复**：
   - 严格使用 EF Core 10 标准迁移工具与 14 位时间戳命名（`yyyyMMddHHmmss_Name`），启动时在单实例锁保护下对既有库先建立热备快照再执行 `MigrateAsync()`，随后设置并核验 `WAL` + `synchronous=FULL`；迁移失败时中止启动并保持安全失败，绝不以损坏库继续运行；
   - 运行期备份使用 `SqliteConnection.BackupDatabase`（`Pooling=False` 独立连接），校验 `PRAGMA integrity_check == "ok"` 后与 `assets/` 一起打包并生成清单与逐文件 SHA-256；数据库与 `assets/` 恢复不假定多文件替换天然原子，必须先校验清单与完整性、生成 `PreRestore` 回退点、记录恢复状态标记并在异常中断识别或替换失败时执行安全回退。

---

## 5. 桌面运行、界面与硬件集成架构

1. **单实例与资源生命周期**：
   - `Desktop` 启动时申请系统级具名 `Mutex`（如 `Local\WanxiangPOS.SingleInstance`），阻止双开争抢 SQLite 与串口/打印资源；已运行实例存在时激活主窗口并退出新进程；
   - 后台定时任务（Outbox 同步循环 `60s`、定时自动备份、首页/周转快照刷新）由进程内 `PeriodicTimer` 调度器统一托管；应用退出时取消 `CancellationTokenSource`、等待正在进行的短写/备份步安全收尾、`Dispose` 监听事件（如 `DisplaySettingsChanged`）并执行 `SqliteConnection.ClearAllPools()`。
2. **WPF 主副屏与进程内状态同步**：
   - 主窗口 `MainWindow` 与客显第二窗口 `CustomerDisplayWindow` 共享同一个进程内 `PosDisplayState`（MVVM `ObservableObject`）；
   - 通过 Win32 `EnumDisplayMonitors` 与 `PresentationSource.TransformFromDevice` 精确换算 DPI 并全屏定位至副屏；监听 `SystemEvents.DisplaySettingsChanged` 支持热插拔；单屏时自动安全降级，不阻塞收银主流程。
3. **扫码枪、打印与钱箱**：
   - **扫码枪**：优先兼容现有键盘模拟输入方式，保留常驻扫码框焦点管理、`Esc` 关窗回焦、快捷键（`↑/↓`、`+/-`、`空格`）及 50ms 按键间隔防抖缓冲区（空缓冲回车触发结算）；
   - **小票打印与钱箱**：通过 `winspool.Drv`（`OpenPrinter` / `StartDocPrinter("RAW")` / `WritePrinter`）向选定 Windows 打印队列发送 GBK 编码 58mm ESC/POS 字节流与 `ESC p` 开钱箱脉冲；保留“交易成功自动打印并按现金语义开钱箱，重打小票不弹钱箱”的安全约束；后续如遇直连串口/网口设备，仅需扩展 `IReceiptPrinterTransport` 实现，不耦合业务层。
